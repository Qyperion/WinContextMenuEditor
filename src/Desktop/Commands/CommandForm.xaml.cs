using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.Windows.Storage.Pickers;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Desktop.Looks;
using WinContextMenuEditor.Domain;

using WinRT;

namespace WinContextMenuEditor.Desktop.Commands;

/// <summary>The form of a command or a submenu, new or not. What it asks for does not depend on the menu the command is for.</summary>
internal sealed partial class CommandForm
{
    /// <summary>The room at the bottom that the buttons take.</summary>
    public const double ButtonsHeight = 64;

    private const int IconSize = 24;

    /// <summary>How long to wait for the end of a program that is tried: most of those that only do something are done by then.</summary>
    private static readonly TimeSpan TimeToEnd = TimeSpan.FromSeconds(3);

    private CommandTools? _tools;
    private bool _isSaving;
    private bool _isTrying;
    private ISampleThing? _sample;
    private bool _hasCursor;

    public CommandForm() => InitializeComponent();

    /// <summary>The user is done, with or without a change.</summary>
    public event EventHandler<FormClosedEventArgs>? Closed;

    public CommandFormModel? Model { get; private set; }

    public bool HasChanges => Model?.IsChanged is true;

    public void Initialize(CommandTools tools) => _tools = tools;

    public void Show(CommandTask task)
    {
        if (_tools is null)
            return;

        if (Model is { } last)
            last.PropertyChanged -= OnModelChanged;

        Model = new CommandFormModel(task, _tools.Rules, Wording.Of, _tools.Package.StateText, _tools.Package.CanBeRegistered);
        Bindings.Update();
        // Behind the bindings, so that what it looks at shows the change already.
        Model.PropertyChanged += OnModelChanged;
        TitleText.Text = task switch
        {
            { Item: { } item } => UiText.EditTitle(item.Name),
            { Details: { } details } => UiText.EditTitle(MenuText.Shown(details.Settings.Name)),
            { Taken: not null } => UiText.TakenTitle,
            { IsSubmenu: true } => UiText.NewSubmenu,
            _ => UiText.NewCommand,
        };
        (MoreExpander.IsExpanded, _hasCursor) = (false, false);
        Scroller.ChangeView(horizontalOffset: null, verticalOffset: 0, zoomFactor: null, disableAnimation: true);
        _ = ShowIconAsync();
    }

    public void FocusFirst()
    {
        UpdateLayout();
        (Model?.HasName is true ? NameBox : IconBox).Focus(FocusState.Programmatic);

        // They stand above what has the keyboard, so a screen reader would pass them over.
        if (Model?.TakenNotes is { Length: > 0 } notes)
            FrameworkElementAutomationPeer.CreatePeerForElement(TakenNotesBar)?.RaiseNotificationEvent(AutomationNotificationKind.Other, AutomationNotificationProcessing.All, notes, nameof(TakenNotesBar));
    }

    /// <summary>Asks before what the user entered is lost. While it is being saved the form stays: it closes by itself, or tells what is wrong.</summary>
    public async Task<bool> MayCloseAsync() => !_isSaving && (!HasChanges || _tools is null || await _tools.Changes.AskAsync(
        new ChangeDialog(UiText.DiscardTitle, UiText.DiscardHint, UiText.Discard, new List<StepLine>())));

    private static Visibility IsShown(string text) => text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    private static bool? Checked(bool isChecked) => isChecked;

    private void SetAsAdministrator(bool? isChecked) => Model?.AsAdministrator = isChecked is true;

    private void SetNeedsShift(bool? isChecked) => Model?.NeedsShift = isChecked is true;

    private void SetIsOnlyInExplorer(bool? isChecked) => Model?.IsOnlyInExplorer = isChecked is true;

    private void SetKeepsWorkingFolder(bool? isChecked) => Model?.KeepsWorkingFolder = isChecked is true;

    private void SetIsNeverDefault(bool? isChecked) => Model?.IsNeverDefault = isChecked is true;

    private void SetIsInModern(bool? isChecked) => Model?.IsInModern = isChecked is true;

    private void SetIsInClassic(bool? isChecked) => Model?.IsInClassic = isChecked is true;

    private void SetHasShield(bool? isChecked) => Model?.HasShield = isChecked is true;

    private void SetIsGrayWhenUnavailable(bool? isChecked) => Model?.IsGrayWhenUnavailable = isChecked is true;

    private async Task SaveAsync()
    {
        if (Model is not { } model || _tools is not { } tools || _isSaving)
            return;

        if (model.CheckAll() is { } wrong)
        {
            Focus(wrong);
            return;
        }

        if (model.Task.Details is not null && !model.IsChanged)
        {
            Closed?.Invoke(this, new FormClosedEventArgs(null));
            return;
        }

        _isSaving = true;
        try
        {
            // Without the package a command in the modern menu would be a promise nobody keeps.
            if (model.IsInModern && !model.Task.StartsInModern && !await tools.Package.EnsureAsync())
                return;

            var (plan, made) = PlanOf(model);
            if (await tools.Changes.MakeAsync(planner => plan(planner.Commands)))
                Closed?.Invoke(this, new FormClosedEventArgs(made));
        }
        finally
        {
            _isSaving = false;
        }
    }

    private async void OnTryClick(object sender, RoutedEventArgs e)
    {
        if (Model is not { TrialSubject.Sample: { } sample } || _tools is not { } tools)
            return;

        await TryAsync(async () =>
        {
            _sample = await Task.Run(() => tools.Samples.MakeToSpare(sample));
            return _sample is null ? null : (new[] { _sample.Path }, LookWording.SubjectOf(sample));
        });
    }

    private async void OnTryOwnClick(object sender, RoutedEventArgs e)
    {
        if (Model is not { TrialSubject: { } subject } model || _tools is not { } tools)
            return;

        await TryAsync(async () =>
        {
            IReadOnlyList<string> paths =
                subject.TakesFolder ? await new FolderPicker(tools.Window).PickSingleFolderAsync() is { Path: var folder } ? new[] { folder } : []
                : model.Settings.SelectionLimit is SelectionLimit.Together ? (await new FileOpenPicker(tools.Window).PickMultipleFilesAsync()).Select(file => file.Path).ToList()
                : await new FileOpenPicker(tools.Window).PickSingleFileAsync() is { Path: var file } ? new[] { file } : [];
            return paths.Count == 0 ? null : (paths, UiText.Listed(paths.Select(path => Path.GetFileName(path) is { Length: > 0 } name ? name : path)));
        });
    }

    /// <summary>Starts the command as it stands in the form. Nothing of it is saved.</summary>
    /// <param name="choose">Gives what it is tried on, and what the user calls that; null when there is nothing.</param>
    private async Task TryAsync(Func<Task<(IReadOnlyList<string> Paths, string Name)?>> choose)
    {
        if (Model is not { } model || _tools is not { } tools || _isTrying)
            return;

        TrialText.Visibility = Visibility.Collapsed;
        if (model.CheckStart() is { } wrong)
        {
            Focus(wrong);
            return;
        }

        _isTrying = true;
        try
        {
            await EndTrialAsync();
            if (await choose() is not var (paths, name) || Model != model || model.TrialSubject is not { } subject)
                return;

            var launches = Trial.Of(model.Settings, subject.Place, model.Menus, paths);
            var outcome = await tools.Starter.StartAsync(launches, Win32Interop.GetWindowFromWindowId(tools.Window), TimeToEnd);
            TellTrial(outcome switch
            {
                { IsRefused: true } => UiText.TrialRefused,
                { ExitCode: { } code } => $"{UiText.Tried(name)}{Environment.NewLine}{UiText.TrialEnded(code)}",
                _ => UiText.Tried(name),
            });
        }
        catch (IOException exception)
        {
            TellTrial(UiText.TrialFailed(ErrorWording.Of(exception)));
        }
        finally
        {
            _isTrying = false;
        }

        // The user may have closed the form meanwhile, or opened another one.
        void TellTrial(string text)
        {
            if (Model != model || Visibility is Visibility.Collapsed)
                return;

            (TrialText.Text, TrialText.Visibility) = (text, Visibility.Visible);
            Announce(TrialText);
        }
    }

    /// <summary>A program may read what it was started with for as long as it runs, so that goes only with the form or with the next trial.</summary>
    public async Task EndTrialAsync()
    {
        TrialText.Visibility = Visibility.Collapsed;
        if (_sample is not { } sample)
            return;

        _sample = null;
        await Task.Run(sample.Dispose);
    }

    private static (Func<CommandPlanner, Application.Changes.ChangePlan> Plan, MadeCommand? Made) PlanOf(CommandFormModel model)
    {
        var (task, settings, places) = (model.Task, model.Settings, model.ChosenPlaces);
        if (task.Details is { } details)
            return (planner => planner.Edit(details.Keys, details.Settings, settings, task.HasPlaces ? places : null, task.HasPlaces ? model.Menus : null, task.Item), null);

        MenuDraft draft = task.IsSubmenu ? new SubmenuDraft(settings, task.Taken?.Entries ?? new List<MenuDraft>()) : new CommandDraft(settings);
        if (task.Submenu is { } submenu)
            return (planner => planner.AddEntry(submenu.Keys, draft, submenu.Index), null);

        var (menus, hive, name) = (model.Menus, model.HasScope ? (Hive)model.Scope : Hive.CurrentUser, CommandPlanner.NewKeyName(draft));
        return (planner => planner.Add(draft, places, hive, name, menus), new MadeCommand(CommandPlanner.KeysIn(menus, places, hive, name), draft.Subject, task.IsSubmenu));
    }

    private void Focus(CommandField field)
    {
        Control control = field switch
        {
            CommandField.Name => NameBox,
            CommandField.Program => ProgramBox,
            CommandField.Arguments => ArgumentsBox,
            CommandField.ArgumentsForSeveral => ArgumentsForSeveralBox,
            CommandField.Administrator => AdministratorBox,
            CommandField.Icon => IconBox,
            CommandField.IconOnDark => IconOnDarkBox,
            CommandField.Menus => ModernBox,
            CommandField.Files => (FileFilterKind)(Model?.FilesKind ?? 0) is FileFilterKind.Extensions ? ExtensionsBox : PatternBox,
            _ => (Control?)FirstPlace() ?? IconBox,
        };
        if (field is CommandField.ArgumentsForSeveral)
            MoreExpander.IsExpanded = true;
        control.StartBringIntoView();
        control.Focus(FocusState.Programmatic);
    }

    [DynamicWindowsRuntimeCast(typeof(CheckBox))]
    private CheckBox? FirstPlace() => PlaceList.TryGetElement(0) as CheckBox;

    /// <summary>Puts a path where the cursor is. Until the user has put it somewhere, that is behind what is there.</summary>
    private void Insert(string placeholder)
    {
        var text = ArgumentsBox.Text;
        (ArgumentsBox.Text, var cursor) = _hasCursor
            ? ArgumentsText.Insert(text, ArgumentsBox.SelectionStart, ArgumentsBox.SelectionLength, placeholder)
            : ArgumentsText.Insert(text, text.Length, 0, placeholder);
        ArgumentsBox.SelectionStart = cursor;
        ArgumentsBox.Focus(FocusState.Programmatic);
    }

    private void OnArgumentsGotFocus(object sender, RoutedEventArgs e) => _hasCursor = true;

    private async Task ShowIconAsync()
    {
        if (Model is not { } model || _tools is not { } tools)
            return;

        var (icon, onDark) = (model.Icon, model.IconOnDark);
        var source = icon.Length == 0 ? null : await Task.Run(() => tools.Reader.FindIcon(icon, onDark));
        var size = (int)Math.Round(IconSize * (XamlRoot?.RasterizationScale ?? 1));
        var image = source is null ? null : await tools.Icons.LoadAsync(source, size, ActualTheme is ElementTheme.Light);

        // The user may have typed on meanwhile.
        if (Model == model && (model.Icon, model.IconOnDark) == (icon, onDark))
            IconImage.Source = image;
    }

    private async void OnModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(CommandFormModel.Icon) or nameof(CommandFormModel.IconOnDark):
                await ShowIconAsync();
                break;
            // What came of the last trial says nothing of this command.
            case nameof(CommandFormModel.Program) or nameof(CommandFormModel.Arguments) or nameof(CommandFormModel.AsAdministrator):
                TrialText.Visibility = Visibility.Collapsed;
                break;
            case nameof(CommandFormModel.NameError):
                Announce(NameProblem);
                break;
            case nameof(CommandFormModel.ProgramError):
                Announce(ProgramProblem);
                break;
            case nameof(CommandFormModel.ArgumentsError):
                Announce(ArgumentsProblem);
                break;
            case nameof(CommandFormModel.ArgumentsWarning):
                Announce(ArgumentsWarning);
                break;
            // Where the choice is made it comes below the edge of the window as often as not. It is heard with that of the arguments.
            case nameof(CommandFormModel.SelectionWarning) when SelectionBox.FocusState is not FocusState.Unfocused && SelectionWarning.Visibility is Visibility.Visible:
                UpdateLayout();
                SelectionWarning.StartBringIntoView();
                break;
            case nameof(CommandFormModel.ArgumentsForSeveralError):
                Announce(ArgumentsForSeveralProblem);
                break;
            case nameof(CommandFormModel.ArgumentsForSeveralWarning):
                Announce(ArgumentsForSeveralWarning);
                break;
            case nameof(CommandFormModel.AdministratorError):
                Announce(AdministratorProblem);
                break;
            case nameof(CommandFormModel.IconError):
                Announce(IconProblem);
                break;
            case nameof(CommandFormModel.IconOnDarkError):
                Announce(IconOnDarkProblem);
                break;
            case nameof(CommandFormModel.MenusError):
                Announce(MenusProblem);
                break;
            case nameof(CommandFormModel.FilesError):
                Announce(FilesProblem);
                break;
            case nameof(CommandFormModel.PlacesError):
                Announce(PlacesProblem);
                break;
        }
    }

    /// <summary>A screen reader is told of a problem as it appears, wherever the keyboard is.</summary>
    private static void Announce(TextBlock problem)
    {
        if (problem.Visibility is Visibility.Visible)
            FrameworkElementAutomationPeer.FromElement(problem)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private async void OnProgramLostFocus(object sender, RoutedEventArgs e)
    {
        if (Model is not { Program.Length: > 0 } model || _tools is not { } tools)
            return;

        // Not by the problem that is shown: what was typed last may not be checked yet.
        var program = CommandRules.ProgramFrom(model.Program);
        var isScript = CommandRules.IsScript(program);
        if (!isScript)
            model.DropUnusedArguments(program);

        var (stored, isThere) = await Task.Run(() => (tools.Rules.Stored(program), tools.Files.Find(program) is not null));
        if (Model != model || CommandRules.ProgramFrom(model.Program) != program)
            return;

        if (!isScript)
            model.DropUnusedArguments(stored);
        if (isScript && isThere)
            model.UseFile(program);
        else if (isThere && CommandLine.IsProgram(program))
            model.SuggestIcon(program);
    }

    private async void OnBrowseProgramClick(object sender, RoutedEventArgs e)
    {
        if (_tools is null)
            return;

        var picker = new FileOpenPicker(_tools.Window);
        foreach (var type in new[] { ".exe", ".com", ".bat", ".cmd", ".ps1", ".vbs", ".js", ".msc" })
            picker.FileTypeFilter.Add(type);
        if (await picker.PickSingleFileAsync() is { Path: var path })
            Model?.UseFile(path);
    }

    private async void OnBrowseFileClick(object sender, RoutedEventArgs e)
    {
        if (_tools is not null && await new FileOpenPicker(_tools.Window).PickSingleFileAsync() is { Path: var path })
            Model?.UseFile(path);
    }

    private async void OnBrowseFolderClick(object sender, RoutedEventArgs e)
    {
        if (_tools is not null && await new FolderPicker(_tools.Window).PickSingleFolderAsync() is { Path: var path })
            Model?.UseFile(path.TrimEnd('\\') + '\\');
    }

    private async void OnBrowseAppClick(object sender, RoutedEventArgs e)
    {
        if (_tools is not { } tools || Model is not { } model)
            return;

        IReadOnlyList<InstalledApp> apps;
        try
        {
            apps = await Task.Run(tools.Apps.OfCurrentUser);
        }
        catch (IOException exception)
        {
            tools.Changes.Tell(UiText.ActionFailed, ErrorWording.Of(exception));
            return;
        }

        var dialog = new ChoiceDialog(
            new ChoiceTexts(UiText.ChooseApp, UiText.ChooseAppHint, UiText.FilterApps, UiText.InstalledApps, UiText.Choose),
            apps.Select(app => new Choice(app, app.Name, DescriptionOf(app), app.Icon)),
            tools.Icons);
        if (!await tools.Changes.AskAsync(dialog) || dialog.Chosen is not InstalledApp chosen)
            return;

        // Such icons are kept on each computer by itself: a command from a copy may name one that is not here.
        if (tools.AppIcons.IsMissing(model.OwnIcon))
            model.Icon = "";
        if (tools.AppIcons.IsMissing(model.IconOnDark))
            model.IconOnDark = "";

        var icon = model.OwnIcon.Length == 0 && chosen.Picture is { } picture ? await Task.Run(() => tools.AppIcons.Keep(picture)) : null;
        if (Model == model)
            model.UseApp(chosen, icon);

        static string DescriptionOf(InstalledApp app) => app.IsStoreProgram ? UiText.StoreAppWithFile : app.IsProgram ? $"{app.Program} {app.Arguments}".Trim() : UiText.AppOfTheStore;
    }

    private void OnChooseIconClick(object sender, RoutedEventArgs e)
    {
        if (_tools is { } tools && Model is { } model && tools.Shell.PickIcon(Win32Interop.GetWindowFromWindowId(tools.Window), model.Icon) is { } icon)
            model.Icon = icon;
    }

    private void OnChooseIconOnDarkClick(object sender, RoutedEventArgs e)
    {
        if (_tools is { } tools && Model is { } model && tools.Shell.PickIcon(Win32Interop.GetWindowFromWindowId(tools.Window), model.IconOnDark) is { } icon)
            model.IconOnDark = icon;
    }

    [DynamicWindowsRuntimeCast(typeof(CheckBox))]
    private void OnPlaceChecked(object sender, RoutedEventArgs e) => Choose(sender, isChosen: true);

    [DynamicWindowsRuntimeCast(typeof(CheckBox))]
    private void OnPlaceUnchecked(object sender, RoutedEventArgs e) => Choose(sender, isChosen: false);

    [DynamicWindowsRuntimeCast(typeof(CheckBox))]
    private static void Choose(object sender, bool isChosen)
    {
        if (sender is CheckBox { Tag: PlaceChoice choice } && choice.IsChosen != isChosen)
            choice.IsChosen = isChosen;
    }

    private void OnInsertPathClick(object sender, RoutedEventArgs e) => Insert("%V");

    private void OnInsertFolderClick(object sender, RoutedEventArgs e) => Insert("%W");

    private void OnInsertNameClick(object sender, RoutedEventArgs e) => Insert("%FileName%");

    private void OnInsertBaseNameClick(object sender, RoutedEventArgs e) => Insert("%BaseName%");

    private void OnInsertExtensionClick(object sender, RoutedEventArgs e) => Insert("%Extension%");

    private async void OnSaveClick(object sender, RoutedEventArgs e) => await SaveAsync();

    private async void OnSaveInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await SaveAsync();
    }

    private async void OnCancelClick(object sender, RoutedEventArgs e) => await CancelAsync();

    private async void OnCancelInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await CancelAsync();
    }

    private async Task CancelAsync()
    {
        if (await MayCloseAsync())
            Closed?.Invoke(this, new FormClosedEventArgs(null));
    }
}

/// <param name="IsSubmenu">True for a submenu, which is empty and has to be filled next.</param>
internal sealed record MadeCommand(IReadOnlyList<CommandKey> Keys, string Name, bool IsSubmenu);

/// <param name="made">What is new in a menu; null when nothing is.</param>
internal sealed class FormClosedEventArgs(MadeCommand? made) : EventArgs
{
    public MadeCommand? Made => made;
}
