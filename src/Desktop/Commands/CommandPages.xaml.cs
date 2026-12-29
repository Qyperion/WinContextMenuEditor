using Microsoft.UI.Xaml;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Commands;

internal sealed class FileChosenEventArgs(string path) : EventArgs
{
    public string Path => path;
}

/// <summary>The pages where commands are made and changed, one over another: a form lies over the submenu it was opened from, and
/// that over the page of the window.</summary>
internal sealed partial class CommandPages : ICommandPages
{
    private readonly List<UIElement> _opened = [];

    private CommandTools? _tools;

    public CommandPages() => InitializeComponent();

    /// <summary>Another of the pages is shown now, or none.</summary>
    public event EventHandler? PageChanged;

    /// <summary>The user has chosen a file with commands.</summary>
    public event EventHandler<FileChosenEventArgs>? FileChosen;

    public bool IsOpen => _opened.Count > 0;

    public bool IsFormOpen => object.Equals(_opened.LastOrDefault(), Form);

    /// <summary>The keys of the command the user has made since the pages were opened; empty when there is none.</summary>
    public IReadOnlyList<CommandKey> Made { get; private set; } = new List<CommandKey>();

    /// <summary>True when closing the pages would lose what the user entered.</summary>
    public bool HasUnsaved => IsFormOpen && Form.HasChanges;

    public void Initialize(CommandTools tools)
    {
        _tools = tools;
        Form.Initialize(tools);
        Submenu.Initialize(tools, this);
        ReadyMade.Initialize(tools, this);
        ReadyMade.LeadBack();
    }

    /// <summary>Asks before what the user entered is lost.</summary>
    public async Task<bool> MayCloseAsync() => !IsFormOpen || await Form.MayCloseAsync();

    public void CloseAll()
    {
        _opened.Clear();
        ShowLast();
    }

    /// <summary>Shows what a change has made of what is open. A submenu may have been deleted, by undoing the change that made it.</summary>
    public async Task RefreshAsync()
    {
        while (_opened.Contains(Submenu) && !await Submenu.RefreshAsync())
            await LeaveSubmenuAsync();
        if (_opened.Contains(ReadyMade))
            await ReadyMade.RefreshAsync();
    }

    public void OpenNew(bool isSubmenu, SubmenuPlace? submenu = null, MenuPlace? place = null) =>
        OpenForm(new CommandTask(Details: null, isSubmenu, IsInSubmenu: submenu is not null, submenu, place,
            // The modern menu knows a type of files only as a condition.
            place is { IsFileType: true } ? CommandMenus.Classic : _tools?.Package.UsualMenus ?? CommandMenus.Classic));

    public async Task OpenSettingsAsync(IReadOnlyList<CommandKey> keys, bool isInSubmenu, MenuItem? item = null)
    {
        if (_tools is not { } tools)
            return;

        try
        {
            if (await Task.Run(() => tools.Reader.Read(keys)) is { } details)
                OpenForm(new CommandTask(details, details.IsSubmenu, isInSubmenu, Item: item));
            else
                tools.Changes.TellGone();
        }
        catch (UnauthorizedAccessException)
        {
            tools.Changes.TellAccessDenied();
        }
    }

    public async void OpenSubmenu(IReadOnlyList<CommandKey> keys, string name)
    {
        List<SubmenuStep> path = [.. _opened.Contains(Submenu) ? Submenu.Path : [], new SubmenuStep(keys, name)];
        if (await Submenu.ShowAsync(path))
        {
            Open(Submenu);
            Submenu.FocusChosen();
        }
        else
        {
            _tools?.Changes.TellGone();
        }
    }

    public void OpenModernMenu() => OpenSubmenu(new[] { new CommandKey(Place: null, RegistryLocation.ModernMenu) }, UiText.ModernMenu);

    public async void OpenReadyMade(SubmenuPlace? submenu = null)
    {
        await ReadyMade.ShowAsync(submenu);
        Open(ReadyMade);
        ReadyMade.FocusFirst();
    }

    public async Task OpenFileAsync()
    {
        if (_tools is not null && await _tools.Copies.PickAsync() is { } path)
            FileChosen?.Invoke(this, new FileChosenEventArgs(path));
    }

    public async Task OpenClassicAsync()
    {
        if (_tools is not { Changes.Catalog: { } catalog } tools || !await tools.Package.CanShowAsync())
            return;

        var commands = await Task.Run(() => tools.Classic.All(catalog));
        if (commands.Count == 0)
        {
            tools.Changes.Tell(UiText.NothingToTake, UiText.NothingToTakeHint);
            return;
        }

        // The same words stand for commands of several apps, and for several of one. Those of Windows are seldom what is looked for.
        var choices = commands.OrderBy(found => found.Command.Owner.IsWindows).ThenBy(found => MenuText.Shown(found.Taken.Settings.Name), StringComparer.CurrentCultureIgnoreCase)
            .Select(found => new Choice(found.Taken, MenuText.Shown(found.Taken.Settings.Name), $"{Wording.AppOf(found.Command)} · {CommandWording.PlacesOf(found.Taken)}", found.Command.Icon));
        var hint = catalog.ItemsOfTypes.Count == 0 ? UiText.Sentences(UiText.ChooseClassicCommandHint, UiText.CommandsOfTypesHint) : UiText.ChooseClassicCommandHint;
        var dialog = new ChoiceDialog(new ChoiceTexts(UiText.ChooseClassicCommand, hint, UiText.FilterCommands, UiText.CommandsOfClassicMenu, UiText.Choose), choices, tools.Icons);
        if (await tools.Changes.AskAsync(dialog) && dialog.Chosen is TakenCommand taken)
            OpenTaken(taken);
    }

    public string? WhyNotModern(MenuItem item) =>
        item is ShellVerb { IsOwn: false, Owner.IsWindows: false } verb && _tools?.Classic.WhyNot(verb) is { } reason ? CommandWording.Of(reason) : null;

    public IEnumerable<ItemAction> For(MenuItem item) => ForSettings(item).Concat(item is ShellVerb { IsOwn: false } verb && _tools is { } tools ? ForModernMenu(tools, verb) : []);

    /// <summary>A command that was taken is there to be changed. Nobody needs it twice.</summary>
    private IEnumerable<ItemAction> ForModernMenu(CommandTools tools, ShellVerb command)
    {
        if (tools.Changes.Catalog?.TakenFrom(command) is { } taken)
            yield return new ItemAction(UiText.EditInModernMenu, "\uE70F", () => OpenOwnAsync(taken));
        else if (tools.Classic.WhyNot(command) is null)
            yield return new ItemAction(UiText.AddToModernMenu, "\uE710", () => TakeAsync(tools, command));
    }

    private async Task OpenOwnAsync(OwnCommand command)
    {
        var keys = CommandKey.Of(command.Parts);
        if (command.OpensSubmenu)
            OpenSubmenu(keys, command.Name);
        else
            await OpenSettingsAsync(keys, isInSubmenu: false, command);
    }

    private async Task TakeAsync(CommandTools tools, ShellVerb command)
    {
        if (tools.Changes.Catalog is not { } catalog || !await tools.Package.CanShowAsync())
            return;

        var (taken, reason) = await Task.Run(() => tools.Classic.Take(catalog, command));
        if (taken is not null)
            OpenTaken(taken);
        else if (reason is { } because)
            tools.Changes.Tell(command.Name, CommandWording.Of(because));
    }

    /// <summary>The user may have opened something else while the menus were looked through.</summary>
    private void OpenTaken(TakenCommand taken)
    {
        if (!IsOpen)
            OpenForm(new CommandTask(Details: null, taken.IsSubmenu, IsInSubmenu: false, Menus: CommandMenus.Modern, Taken: taken));
    }

    public async Task<bool> SaveAsync(IReadOnlyList<MenuItem> commands) =>
        _tools is { } tools && commands.OfType<OwnCommand>().ToList() is [_, ..] own && await tools.Copies.SaveAsync(own);

    private IEnumerable<ItemAction> ForSettings(MenuItem item)
    {
        if (!item.CanBeEdited)
            yield break;

        var whole = _tools?.Changes.Catalog?.WholeOf(item) ?? item;
        var keys = CommandKey.Of(whole.Parts);
        yield return new ItemAction(UiText.EditSettings, "\uE70F", () => OpenSettingsAsync(keys, isInSubmenu: false, whole));
        if (whole.OpensSubmenu)
        {
            yield return new ItemAction(UiText.EditEntries, "\uE8FD", () =>
            {
                OpenSubmenu(keys, whole.Name);
                return Task.CompletedTask;
            });
        }

        if (whole is OwnCommand own && _tools is { } tools)
        {
            yield return new ItemAction(UiText.Duplicate, "\uE8C8", () => DuplicateAsync(tools, keys));
            yield return new ItemAction(UiText.SaveCommand, "\uE74E", () => tools.Copies.SaveAsync(new List<OwnCommand> { own }));
        }
    }

    /// <summary>The copy is there to be changed, so its settings open at once.</summary>
    private async Task DuplicateAsync(CommandTools tools, IReadOnlyList<CommandKey> keys)
    {
        IReadOnlyList<CommandKey> made = new List<CommandKey>();
        var isMade = await tools.Changes.MakeAsync(planner =>
        {
            var name = MenuText.Fitting(tools.Reader.Read(keys)?.Settings.Name ?? "", UiText.CopyOfName);
            var keyName = CommandPlanner.NewKeyName(new CommandDraft(new CommandSettings { Name = name }));
            made = keys.Select(key => key with { Location = key.Location.Parent!.Child(keyName) }).ToList();
            return planner.Commands.Duplicate(keys, name, keyName);
        });
        if (!isMade)
            return;

        Made = made;
        await OpenSettingsAsync(made, isInSubmenu: false);
    }

    private void OpenForm(CommandTask task)
    {
        Form.Show(task);
        Open(Form);
        Form.FocusFirst();
    }

    private void Open(UIElement page)
    {
        _opened.Remove(page);
        _opened.Add(page);
        ShowLast();
    }

    private void Close(UIElement page)
    {
        _opened.Remove(page);
        ShowLast();
        if (object.Equals(_opened.LastOrDefault(), Submenu))
            Submenu.FocusChosen();
        else if (object.Equals(_opened.LastOrDefault(), ReadyMade) && !ReadyMade.FocusPressed())
            ReadyMade.FocusFirst();
    }

    private void ShowLast()
    {
        var last = _opened.LastOrDefault();
        foreach (var page in new UIElement[] { Submenu, ReadyMade, Form })
            page.Visibility = page == last ? Visibility.Visible : Visibility.Collapsed;

        if (!object.Equals(last, Form))
            _ = Form.EndTrialAsync();

        Visibility = IsOpen ? Visibility.Visible : Visibility.Collapsed;
        PageChanged?.Invoke(this, EventArgs.Empty);
        if (!IsOpen)
            Made = [];
    }

    private void OnFormClosed(object? sender, FormClosedEventArgs e)
    {
        Made = e.Made?.Keys ?? Made;
        Close(Form);
        if (e.Made is { IsSubmenu: true } submenu)
            OpenSubmenu(submenu.Keys, submenu.Name);
    }

    private void OnReadyMadeClosed(object? sender, EventArgs e) => Close(ReadyMade);

    private async void OnSubmenuClosed(object? sender, EventArgs e) => await LeaveSubmenuAsync();

    /// <summary>Goes up to the submenu it is in, or to the page below.</summary>
    private async Task LeaveSubmenuAsync()
    {
        var left = Submenu.Path[^1];
        if (Submenu.Path.Count > 1 && await Submenu.ShowAsync(Submenu.Path.SkipLast(1).ToList()))
        {
            Submenu.Choose(left);
            Submenu.FocusChosen();
        }
        else
        {
            Close(Submenu);
        }
    }
}
