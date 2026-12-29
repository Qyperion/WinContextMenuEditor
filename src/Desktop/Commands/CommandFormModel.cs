using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;

namespace WinContextMenuEditor.Desktop.Commands;

/// <summary>What the form is opened for.</summary>
/// <param name="Details">The command to change; null for a new one.</param>
/// <param name="Submenu">Where a new one goes; null for the menu itself.</param>
/// <param name="Place">What a new one is shown for at first.</param>
/// <param name="IsInSubmenu">True for an entry of a submenu, new or not.</param>
/// <param name="Menus">The menus a new one is for at first.</param>
/// <param name="Taken">The command of another app a new one is made from; null for one of its own.</param>
/// <param name="Item">The item whose settings they are; null for a new one and for an entry of a submenu.</param>
internal sealed record CommandTask(
    CommandDetails? Details, bool IsSubmenu, bool IsInSubmenu, SubmenuPlace? Submenu = null, MenuPlace? Place = null, CommandMenus Menus = CommandMenus.Classic, TakenCommand? Taken = null, MenuItem? Item = null)
{
    public bool IsNew => Details is null;

    /// <summary>The menus it is in before the user has changed anything.</summary>
    public CommandMenus StartMenus => Details?.Menus ?? (Submenu is { } submenu ? CommandKey.MenusOf(submenu.Keys) : Menus);

    public bool StartsInModern => !IsNew && StartMenus.HasFlag(CommandMenus.Modern) || Submenu is not null;

    /// <summary>True for a command of the user, and for what is in a submenu of the user.</summary>
    public bool IsOwn => Details is null || Details.Keys[0].Location.Path.Contains($@"\{OwnCommand.KeyPrefix}", StringComparison.OrdinalIgnoreCase);

    /// <summary>True when the user decides what it is shown for, and in which menus. A command of another app has its keys where the app put them.</summary>
    public bool HasPlaces => !IsInSubmenu && IsOwn;
}

/// <summary>A place as a box to check.</summary>
internal sealed partial class PlaceChoice(MenuPlace place, string name, bool isChosen, Action changed) : ObservableObject
{
    public MenuPlace Place => place;

    public string Name => name;

    public bool IsChosen
    {
        get;
        set
        {
            Set(ref field, value);
            changed();
        }
    } = isChosen;
}

/// <summary>What is in the form, and what is wrong with it.</summary>
internal sealed partial class CommandFormModel : ObservableObject
{
    // Files and folders together, and all that Explorer calls a folder, are left out: the user chooses each of them on its own.
    private static readonly MenuPlace[] Choices =
    [
        MenuPlace.AllFiles, MenuPlace.Directory, MenuPlace.DirectoryBackground, MenuPlace.DesktopBackground, MenuPlace.Drive,
        MenuPlace.ThisPC, MenuPlace.RecycleBin, MenuPlace.LibraryFolder,
    ];

    private static readonly CommandSettings NewCommand = new() { Line = new CommandLine("", "\"%V\""), IsNeverDefault = true };

    /// <summary>How long the user has stopped typing before what is there is checked.</summary>
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(250);

    private readonly CommandRules _rules;
    private readonly CommandSettings _start;
    private readonly List<MenuPlace> _startPlaces;
    private readonly bool _canBeInModern;
    private readonly HashSet<CommandField> _touched = [];
    private readonly TypedProgram _program;
    private readonly ChosenStart _chosen = new();
    private readonly bool _isReady;

    private string? _suggestedIcon;
    private string _suggestedIconOnDark = "";
    private string _suggestedIconInClassic = "";
    private string _suggestedFor = "";
    private bool _showsAll;
    private int _checks;

    /// <param name="modernHint">What the user should know of the modern menu on this computer.</param>
    /// <param name="canBeInModern">False when Windows would not show the command there.</param>
    public CommandFormModel(CommandTask task, CommandRules rules, Func<MenuPlace, string> nameOf, string modernHint, bool canBeInModern)
    {
        (ModernHint, _canBeInModern) = (modernHint, canBeInModern);
        (Task, _rules) = (task, rules);
        _start = task.Details?.Settings ?? task.Taken?.Settings ?? (task.IsSubmenu ? new CommandSettings() : NewCommand);
        _program = new TypedProgram(rules, _start.Line.Program);
        _startPlaces = [.. task.Details?.Places ?? task.Taken?.Places ?? (task.Place is { } first ? new[] { first } : [])];
        _suggestedIcon = task.Taken is not null && _start.Icon == _start.Line.Program ? _start.Icon : null;

        (Name, Program, Arguments, AsAdministrator, Icon) = (_start.Name, _start.Line.Program, _start.Line.Arguments, _start.Line.AsAdministrator, _start.Icon);
        (Position, SelectionLimit, NeedsShift, HasShield) = ((int)_start.Position, (int)_start.SelectionLimit, _start.NeedsShift, _start.HasShield);
        (IsOnlyInExplorer, KeepsWorkingFolder) = (_start.IsOnlyInExplorer, _start.KeepsWorkingFolder);
        (IsNeverDefault, IsGrayWhenUnavailable) = (_start.IsNeverDefault, _start.IsGrayWhenUnavailable);
        (IsInModern, IsInClassic) = (task.StartMenus.HasFlag(CommandMenus.Modern), task.StartMenus.HasFlag(CommandMenus.Classic));
        (FilesKind, FilesText) = ((int)_start.Files.Kind, _start.Files.Text);
        (IconOnDark, WorkingFolder, Window) = (_start.Modern.IconOnDark, _start.Modern.WorkingFolder, (int)_start.Line.Window);
        (ArgumentsForSeveral, Separator) = (_start.Modern.ArgumentsForSeveral, _start.Modern.Separator);
        Places = [.. Choices.Union(_startPlaces).Select(place => new PlaceChoice(place, nameOf(place), _startPlaces.Contains(place), OnPlacesChanged))];

        _isReady = true;
        Check();
    }

    public CommandTask Task { get; }

    public bool IsTaken => Task.Taken is not null;

    public string TakenHint => Task.IsSubmenu ? UiText.TakenSubmenuHint : UiText.TakenHint;

    /// <summary>What is not the same as in the classic menu, one in a line.</summary>
    public string TakenNotes => string.Join(Environment.NewLine, (Task.Taken?.Notes ?? []).Select(CommandWording.Of));

    public bool HasName => Task.Details?.IsNamedByCode is not true;

    public bool HasProgram => !Task.IsSubmenu && Task.Details?.IsRunByCode is not true;

    public bool IsRunByCode => Task.Details?.IsRunByCode is true;

    /// <summary>Windows does it for this name of a key, whatever the command is.</summary>
    public bool IsAdministratorsByName => Task.Details is { } details && EqualsIgnoreCase(details.Keys[0].Location.Name, "runas");

    public bool CanAskForAdministrator => HasProgram && !IsAdministratorsByName;

    public bool HasShownFor => !Task.IsNew && !Task.IsInSubmenu && !Task.HasPlaces && ShownFor.Length > 0;

    /// <summary>False only for a command that is there already in spite of it.</summary>
    public bool CanBeInModern => _canBeInModern || Task.StartMenus.HasFlag(CommandMenus.Modern);

    public string ModernHint { get; }

    public CommandMenus Menus => (IsInModern ? CommandMenus.Modern : CommandMenus.None) | (IsInClassic ? CommandMenus.Classic : CommandMenus.None);

    /// <summary>As the lists and the details tell it: the keys alone know no name of a class, and no condition.</summary>
    public string ShownFor => Task.Item is { } item ? Wording.PlacesOf(item, isWhole: true) : "";

    /// <summary>Within a submenu Windows heeds neither the position nor Shift.</summary>
    public bool HasClassicOptions => !Task.IsInSubmenu && IsInClassic;

    /// <summary>What is shown in neither menu for a single entry of a submenu.</summary>
    public bool CanBeOnlyInExplorer => !Task.IsInSubmenu && Task.Details?.IsModernMenuItself is not true;

    /// <summary>In a submenu of the classic menu it is the submenu that decides how much may be selected.</summary>
    public bool HasSelectionOptions => (!Task.IsInSubmenu || IsInModern) && Task.Details?.IsModernMenuItself is not true;

    /// <summary>What only the library of this app can do for a program.</summary>
    public bool HasModernOptions => HasProgram && IsInModern;

    /// <summary>One program gets all paths, so there is something to say about them.</summary>
    public bool HasOptionsForSeveral => HasModernOptions && (SelectionLimit)SelectionLimit is Application.Commands.SelectionLimit.Together;

    /// <summary>With more than a hundred items the classic menu starts a command for one of them, and says nothing.</summary>
    public bool StartsForOneOfMany => HasProgram && HasSelectionOptions && IsInClassic && (SelectionLimit)SelectionLimit is Application.Commands.SelectionLimit.None or Application.Commands.SelectionLimit.Together;

    /// <summary>The modern menu is each user's own, and what runs programs is changed for no other user.</summary>
    public bool HasScope => Task is { IsNew: true, IsInSubmenu: false } && !IsInModern && ChosenPlaces.All(MenuKeys.HoldsCommandsOf);

    public bool HasFiles => Task.HasPlaces && ChosenPlaces.Contains(MenuPlace.AllFiles);

    /// <summary>The user chose something the modern menu has no commands of apps for.</summary>
    public bool HasPlacesOnlyInClassic => Task.HasPlaces && IsInModern && ChosenPlaces.Except(OwnPackage.Places).Any();

    public bool HasExtensions => (FileFilterKind)FilesKind is FileFilterKind.Extensions;

    public bool HasNamePattern => (FileFilterKind)FilesKind is FileFilterKind.NamePattern;

    /// <summary>The classic menu has no such expressions, so there the command is shown for all files.</summary>
    public bool HasPatternOnlyInModern => HasNamePattern && IsInClassic;

    public bool CanKeepWorkingFolder => HasProgram && WorkingFolder.Trim().Length == 0;

    /// <summary>Only a condition can be unmet.</summary>
    public bool HasCondition => Condition.Length > 0;

    public string Condition => Task.Details?.Condition ?? "";

    public bool HasMore => HasClassicOptions || HasSelectionOptions || !Task.IsSubmenu || HasCondition;

    public string Name
    {
        get;
        set => Change(ref field, value, CommandField.Name);
    } = "";

    public string Program
    {
        get;
        set => Change(ref field, value, CommandField.Program);
    } = "";

    public string Arguments
    {
        get;
        set => Change(ref field, value, CommandField.Arguments);
    } = "";

    public string Icon
    {
        get;
        set
        {
            Change(ref field, value, CommandField.Icon);

            // That of the app for the dark theme goes with its other one: nobody has chosen it.
            if (value != _suggestedIcon && IconOnDark == _suggestedIconOnDark)
                IconOnDark = _suggestedIconOnDark = "";
        }
    } = "";

    public bool IsInModern
    {
        get;
        set
        {
            Set(ref field, value);
            OnMenusChanged();
        }
    }

    public bool IsInClassic
    {
        get;
        set
        {
            Set(ref field, value);

            // The modern menu knows no double-click, so a command made for it alone says nothing of that.
            if (_isReady && value && !Task.StartMenus.HasFlag(CommandMenus.Classic))
                IsNeverDefault = true;
            OnMenusChanged();
        }
    }

    /// <summary>In the order of <see cref="FileFilterKind"/>.</summary>
    public int FilesKind
    {
        get;
        set
        {
            Set(ref field, value);
            _touched.Remove(CommandField.Files);
            NotifyAll(nameof(HasExtensions), nameof(HasNamePattern), nameof(HasPatternOnlyInModern));
            _ = CheckSoonAsync();
        }
    }

    public string FilesText
    {
        get;
        set => Change(ref field, value, CommandField.Files);
    } = "";

    public string IconOnDark
    {
        get;
        set => Change(ref field, value, CommandField.IconOnDark);
    } = "";

    public string WorkingFolder
    {
        get;
        set
        {
            Set(ref field, value);
            Notify(nameof(CanKeepWorkingFolder));
        }
    } = "";

    public string ArgumentsForSeveral
    {
        get;
        set => Change(ref field, value, CommandField.ArgumentsForSeveral);
    } = "";

    public string Separator
    {
        get;
        set
        {
            Set(ref field, value);
            _ = CheckSoonAsync();
        }
    } = "";

    public int Window
    {
        get;
        set
        {
            Set(ref field, value);
            _ = CheckSoonAsync();
        }
    }

    public bool AsAdministrator
    {
        get;
        set
        {
            Set(ref field, value);
            if (_isReady)
                HasShield = value;
            _ = CheckSoonAsync();
        }
    }

    public int Position { get; set => Set(ref field, value); }

    public int SelectionLimit
    {
        get;
        set
        {
            Set(ref field, value);
            NotifyAll(nameof(HasOptionsForSeveral), nameof(StartsForOneOfMany));
            _ = CheckSoonAsync();
        }
    }

    public bool NeedsShift { get; set => Set(ref field, value); }

    public bool HasShield { get; set => Set(ref field, value); }

    public bool IsOnlyInExplorer { get; set => Set(ref field, value); }

    public bool KeepsWorkingFolder { get; set => Set(ref field, value); }

    public bool IsNeverDefault { get; set => Set(ref field, value); }

    public bool IsGrayWhenUnavailable { get; set => Set(ref field, value); }

    /// <summary>The hive a new command goes to, in the order of the list.</summary>
    public int Scope
    {
        get;
        set
        {
            Set(ref field, value);
            RenewSuggestedIcon();
        }
    }

    private bool IsForAllUsers => HasScope ? (Hive)Scope is Hive.LocalMachine : (Task.Details?.Keys ?? Task.Submenu?.Keys)?.Any(key => key.Location.Hive is Hive.LocalMachine) is true;

    private bool HasIconForUserAlone => _chosen.IconFor(_suggestedFor, isForAllUsers: true) != _chosen.IconFor(_suggestedFor, isForAllUsers: false);

    public List<PlaceChoice> Places { get; }

    public string NameError { get; private set => Set(ref field, value); } = "";

    public string ProgramError { get; private set => Set(ref field, value); } = "";

    /// <summary>What the user should know of what the program does with the file.</summary>
    public string ProgramHint { get; private set => Set(ref field, value); } = "";

    /// <summary>Why there is no icon though the app has one.</summary>
    public string IconHint { get; private set => Set(ref field, value); } = "";

    public string ArgumentsError { get; private set => Set(ref field, value); } = "";

    /// <summary>What may be wrong with the arguments, but does not have to be.</summary>
    public string ArgumentsWarning { get; private set => Set(ref field, value); } = "";

    public string ArgumentsForSeveralError { get; private set => Set(ref field, value); } = "";

    public string ArgumentsForSeveralWarning { get; private set => Set(ref field, value); } = "";

    /// <summary>What is wrong with the arguments only when several files come at once: the choice for that may be out of sight of them.</summary>
    public string SelectionWarning { get; private set => Set(ref field, value); } = "";

    public string AdministratorError { get; private set => Set(ref field, value); } = "";

    /// <summary>What the user should know of how the classic menu starts it.</summary>
    public string StartHint { get; private set => Set(ref field, value); } = "";

    /// <summary>What the arguments below are for.</summary>
    public string PreviewFor { get; private set => Set(ref field, value); } = "";

    /// <summary>The arguments as the program gets them, one in a line.</summary>
    public string Preview { get; private set => Set(ref field, value); } = "";

    /// <summary>The same for the classic menu, when they are not the same there.</summary>
    public string ClassicPreview { get; private set => Set(ref field, value); } = "";

    /// <summary>What the command can be tried on as it stands; null when there is nothing, or no program yet.</summary>
    public TrialSubject? TrialSubject { get; private set; }

    public bool CanBeTried { get; private set => Set(ref field, value); }

    /// <summary>False for a drive: there is no harmless one to be made.</summary>
    public bool HasTrialSample { get; private set => Set(ref field, value); }

    /// <summary>What the user is asked to choose for it.</summary>
    public string TrialChoice { get; private set => Set(ref field, value); } = "";

    public string IconError { get; private set => Set(ref field, value); } = "";

    public string MenusError { get; private set => Set(ref field, value); } = "";

    public string FilesError { get; private set => Set(ref field, value); } = "";

    public string IconOnDarkError { get; private set => Set(ref field, value); } = "";

    public string PlacesError { get; private set => Set(ref field, value); } = "";

    /// <summary>The name without the marks of the menu, when it has any.</summary>
    public string NameInMenu { get; private set => Set(ref field, value); } = "";

    /// <summary>What Windows is given to start, one line for each place where it is not the same.</summary>
    public string StoredLine { get; private set => Set(ref field, value); } = "";

    public IReadOnlyList<MenuPlace> ChosenPlaces => Places.Where(place => place.IsChosen).Select(place => place.Place).ToList();

    public bool IsChanged => Settings != _start || (Task.HasPlaces && (Menus != Task.StartMenus || !ChosenPlaces.ToHashSet().SetEquals(_startPlaces)));

    public CommandSettings Settings => _start with
    {
        Name = Name,
        Line = HasProgram ? new CommandLine(_program.StoredFor(Program), Arguments, AsAdministrator, (CommandWindow)Window) : _start.Line,
        Icon = Icon,
        IconInClassic = Icon == _suggestedIcon ? _suggestedIconInClassic : Icon == _start.Icon ? _start.IconInClassic : "",
        Position = (CommandPosition)Position,
        // Without the modern menu there is nobody to put all paths into one line.
        SelectionLimit = !IsInModern && (SelectionLimit)SelectionLimit is Application.Commands.SelectionLimit.Together ? Application.Commands.SelectionLimit.None : (SelectionLimit)SelectionLimit,
        NeedsShift = NeedsShift,
        HasShield = HasShield,
        IsOnlyInExplorer = IsOnlyInExplorer,
        KeepsWorkingFolder = KeepsWorkingFolder,
        IsNeverDefault = IsNeverDefault,
        IsGrayWhenUnavailable = IsGrayWhenUnavailable,
        Files = (FileFilterKind)FilesKind is FileFilterKind.All ? FileFilter.None : new FileFilter((FileFilterKind)FilesKind, FilesText),
        Modern = _start.Modern with { IconOnDark = IconOnDark, WorkingFolder = WorkingFolder, ArgumentsForSeveral = ArgumentsForSeveral, Separator = Separator },
    };

    /// <summary>The places its line is made for in the classic menu: those of the submenu for an entry of one.</summary>
    private IReadOnlyList<MenuPlace> LinePlaces =>
        Task.HasPlaces ? ChosenPlaces
        : (Task.Details?.Keys ?? Task.Submenu?.Keys)?.Select(key => key.Place).OfType<MenuPlace>().ToList() ?? new List<MenuPlace>();

    private IEnumerable<string?> StoredLines(CommandLine line) =>
        (IsInClassic ? LinePlaces.Select(place => line.For(place).Text) : new List<string?>()).Concat(IsInModern ? new[] { line.For(place: null).Text } : new List<string?>());

    public void UseFile(string file)
    {
        var line = CommandRules.LineFor(file, _chosen.OwnOf(Arguments));
        (Program, Arguments) = (line.Program, line.Arguments);
        SuggestName("");
        _chosen.Set(CommandRules.LineFor(file, "").Arguments);
        SuggestIcon(file);
    }

    /// <param name="icon">See <see cref="ChosenStart.Set(InstalledApp, KeptIcon?)"/>.</param>
    public void UseApp(InstalledApp app, KeptIcon? icon)
    {
        var (start, name) = (app.IsProgram ? app.Arguments.Replace("%", "%%", StringComparison.Ordinal) : "", app.Name.Replace("&", "&&", StringComparison.Ordinal));
        (Program, Arguments) = (app.Program, app.IsProgram ? $"{start} {_chosen.OwnOf(Arguments)}".Trim() : "");
        SuggestName(name);
        _chosen.Set(start, name);
        _chosen.Set(app, icon);
        SuggestIcon(app.Program, isAppChosen: true);
    }

    /// <summary>What a new command starts out with is for a program, and so is what the form has put before it. Anything else would get it for
    /// nothing.</summary>
    /// <param name="stored">The program as it is stored.</param>
    public void DropUnusedArguments(string stored)
    {
        if (!CommandLine.IsProgram(stored) && _chosen.OwnOf(Arguments) == NewCommand.Line.Arguments)
            Arguments = "";
    }

    /// <summary>A new command is called after the app it opens until the user calls it something else.</summary>
    private void SuggestName(string name)
    {
        if (!Task.IsNew || _chosen.OwnNameOf(Name).Length > 0)
            return;

        Name = name;
        _touched.Remove(CommandField.Name);
    }

    /// <summary>The icon the user has chosen; empty when there is none, or only that of the program.</summary>
    public string OwnIcon => Icon == _suggestedIcon ? "" : Icon;

    /// <summary>A new command has the icon of its program until the user chooses one. An older one without any gets it with an app that is chosen for it: it may have lost the one
    /// it had on another computer.</summary>
    public void SuggestIcon(string file, bool isAppChosen = false)
    {
        if (OwnIcon.Length > 0 || !(Task.IsNew || isAppChosen || _suggestedIcon is not null))
            return;

        _suggestedFor = file;
        var icon = _chosen.IconFor(file, IsForAllUsers).For(Menus, WindowsTheme.IsDark);
        if (IconOnDark == _suggestedIconOnDark)
            IconOnDark = _suggestedIconOnDark = icon.OnDark;
        _suggestedIconInClassic = icon.InClassic;
        Icon = _suggestedIcon = icon.File;
        _touched.Remove(CommandField.Icon);
        _touched.Remove(CommandField.IconOnDark);
        _ = CheckSoonAsync();
    }

    /// <summary>Which icon of an app it is depends on the menus and on who sees them. What the user has chosen, or taken away, stays.</summary>
    private void RenewSuggestedIcon()
    {
        if (HasIconForUserAlone && Icon == _suggestedIcon)
            SuggestIcon(_suggestedFor);
    }

    /// <summary>Shows what is wrong everywhere, also where the user has not been yet.</summary>
    /// <returns>The first field that keeps the command from being saved; null when nothing does.</returns>
    public CommandField? CheckAll()
    {
        _showsAll = true;
        var problems = Check();
        if (_program.StoredFor(Program) is var stored && stored != _start.Line.Program)
            DropUnusedArguments(stored);
        return problems.Where(problem => problem.IsFatal).Select(problem => (CommandField?)problem.Field).Min();
    }

    /// <summary>Shows what keeps the command from being started, and nothing of what it still lacks for a menu.</summary>
    /// <returns>As <see cref="CheckAll"/>.</returns>
    public CommandField? CheckStart()
    {
        CommandField[] fields = [CommandField.Program, CommandField.Arguments, CommandField.ArgumentsForSeveral, CommandField.Administrator];
        _touched.UnionWith(fields);
        return Check().Where(problem => problem.IsFatal && fields.Contains(problem.Field)).Select(problem => (CommandField?)problem.Field).Min();
    }

    private void OnPlacesChanged()
    {
        NotifyAll(nameof(HasFiles), nameof(HasPlacesOnlyInClassic), nameof(HasScope));
        RenewSuggestedIcon();
        Touch(CommandField.Places);
    }

    private void OnMenusChanged()
    {
        if (!_isReady)
            return;

        NotifyAll(
            nameof(HasClassicOptions), nameof(HasSelectionOptions), nameof(HasModernOptions), nameof(HasOptionsForSeveral), nameof(StartsForOneOfMany), nameof(HasScope), nameof(HasMore), nameof(HasPatternOnlyInModern),
            nameof(HasPlacesOnlyInClassic));
        RenewSuggestedIcon();
        Touch(CommandField.Menus);
    }

    private void NotifyAll(params string[] properties)
    {
        foreach (var property in properties)
            Notify(property);
    }

    private static bool EqualsIgnoreCase(string one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

    private void Change(ref string field, string value, CommandField of, [System.Runtime.CompilerServices.CallerMemberName] string property = "")
    {
        if (field == value)
            return;

        field = value;
        Notify(property);
        Touch(of);
    }

    private void Touch(CommandField field)
    {
        if (!_isReady)
            return;

        _touched.Add(field);
        _ = CheckSoonAsync();
    }

    /// <summary>The program and the icon may lie on a server that is gone, and to ask for them takes seconds then: the user goes on typing.</summary>
    private async Task CheckSoonAsync()
    {
        if (!_isReady)
            return;

        ShowStored();
        var number = ++_checks;
        await System.Threading.Tasks.Task.Delay(Pause);
        if (number != _checks)
            return;

        var (problems, program, stored) = await System.Threading.Tasks.Task.Run(Checking());
        if (number == _checks)
            Show(problems, program, stored);
    }

    private IReadOnlyList<CommandProblem> Check()
    {
        _checks++;
        var (problems, program, stored) = Checking()();
        Show(problems, program, stored);
        return problems;
    }

    /// <summary>Takes what is in the form now. What it gives may be called on any thread.</summary>
    private Func<(IReadOnlyList<CommandProblem> Problems, string Program, string Stored)> Checking()
    {
        var (settings, places, menus, program) = (HasName ? Settings : Settings with { Name = _start.Name }, LinePlaces, Menus, Program);
        return () =>
        {
            var stored = HasProgram ? _program.Ask(program) : settings.Line.Program;
            return (_rules.Check(settings with { Line = settings.Line with { Program = stored } }, Task.Details?.Settings, HasProgram, places, Task.HasPlaces, menus, Task.IsOwn), program, stored);
        };
    }

    private void Show(IReadOnlyList<CommandProblem> problems, string program, string stored)
    {
        _program.Learn(program, stored);
        ShowStored();
        NameError = Of(CommandField.Name);
        ProgramError = Of(CommandField.Program);
        ArgumentsError = Of(CommandField.Arguments);
        ArgumentsForSeveralError = Of(CommandField.ArgumentsForSeveral);
        ArgumentsWarning = WarningOf(CommandField.Arguments);
        ArgumentsForSeveralWarning = WarningOf(CommandField.ArgumentsForSeveral);
        SelectionWarning = problems.Contains(new CommandProblem(CommandField.Arguments, CommandProblemKind.RoomForOnePath, IsFatal: false)) ? CommandWording.Of(CommandProblemKind.RoomForOnePath) : "";
        AdministratorError = Of(CommandField.Administrator);
        IconError = Of(CommandField.Icon);
        PlacesError = Of(CommandField.Places);
        MenusError = Of(CommandField.Menus);
        FilesError = Of(CommandField.Files);
        IconOnDarkError = Of(CommandField.IconOnDark);

        string Of(CommandField field) => problems.FirstOrDefault(problem => problem.Field == field && problem.IsFatal) is { } problem && (_showsAll || _touched.Contains(field))
            ? CommandWording.Of(problem.Kind)
            : "";

        string WarningOf(CommandField field) => string.Join(Environment.NewLine, problems.Where(problem => problem.Field == field && !problem.IsFatal).Select(problem => CommandWording.Of(problem.Kind)));
    }

    private void ShowStored()
    {
        var (shown, line) = (MenuText.Shown(MenuText.ToStore(Name)), Settings.Line);
        NameInMenu = shown.Length > 0 && shown != Name.Trim() ? UiText.NameInMenu(shown) : "";
        StoredLine = line.Program.Length == 0 ? "" : string.Join(Environment.NewLine, StoredLines(line).Distinct());
        StartHint = HasProgram && IsInClassic && line is { Program.Length: > 0, AsAdministrator: false, NeedsPowerShell: true } ? UiText.StartedByPowerShell : "";
        IconHint = Icon.Length == 0 && IsForAllUsers && HasIconForUserAlone ? UiText.IconOnlyForYou : "";
        ProgramHint = HasProgram && line.Program.StartsWith(InstalledApp.ById, StringComparison.OrdinalIgnoreCase) ? UiText.StoreAppOnlyOpens : "";
        var preview = HasProgram && CommandLine.IsProgram(line.Program) ? StartPreview.Of(Settings, LinePlaces, Menus) : null;
        PreviewFor = preview is null ? "" : UiText.PreviewFor(preview.Clicked);
        Preview = preview is null ? "" : preview.Arguments.Count == 0 ? UiText.PreviewNothing : Listed(preview.Arguments);
        ClassicPreview = preview?.InClassicMenu is { } arguments ? Listed(arguments) : "";
        TrialSubject = HasProgram && line.Program.Length > 0 ? TrialSubject.Of(LinePlaces, Settings.Files) : null;
        (CanBeTried, HasTrialSample) = (TrialSubject is not null, TrialSubject is { Sample: not null });
        TrialChoice = TrialSubject is { TakesFolder: true } ? UiText.TryOnFolder : UiText.TryOnFile;

        static string Listed(IReadOnlyList<string> arguments) => string.Join(Environment.NewLine, arguments.Select((argument, index) => $"{index + 1}.  {argument}"));
    }
}
