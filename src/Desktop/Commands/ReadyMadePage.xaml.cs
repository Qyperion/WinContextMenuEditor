using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Domain;

using WinRT;

namespace WinContextMenuEditor.Desktop.Commands;

/// <summary>A ready-made command as a line of the catalog.</summary>
/// <param name="added">The command the user has made of it already; null when there is none.</param>
/// <param name="menus">The menus it goes to.</param>
internal sealed partial class ReadyMadeRow(ReadyMade item, OwnCommand? added, bool isAvailable, CommandMenus menus) : ObservableObject
{
    public ReadyMade Item => item;

    public OwnCommand? AddedCommand => added;

    public CommandMenus Menus => menus;

    public bool IsAvailable => isAvailable && (added is not null || menus is not CommandMenus.None);

    public string Name => MenuText.Shown(UiText.ReadyMade(item.Id));

    public string Hint => UiText.ReadyMadeHint(item.Id);

    public string Note => !isAvailable ? UiText.NotInThisWindows
        : added is null && menus is CommandMenus.None ? (item.FitsClassicMenu ? UiText.OnlyInClassicMenu : UiText.OnlyInModernMenu)
        : item.Command.Settings.Line.AsAdministrator ? UiText.ShownForAsAdministrator(Places)
        : UiText.ShownFor(Places);

    public string Action => item == ReadyMade.TerminalProfile ? UiText.ChooseProfiles : added is null ? UiText.Add : UiText.Edit;

    public string ActionName => added is null ? UiText.AddItem(Name) : UiText.EditTitle(Name);

    public ImageSource? Icon
    {
        get;
        set
        {
            Set(ref field, value);
            HasNoIcon = value is null;
        }
    }

    public bool HasNoIcon
    {
        get;
        private set => Set(ref field, value);
    } = true;

    private string Places => Wording.PlacesOf(FileFilter.Narrowed(item.Places, item.Command.Settings.Files.Extensions), isWhole: true);
}

internal sealed partial class ReadyMadeRows(string title, List<ReadyMadeRow> rows)
{
    public string Title => title;

    public List<ReadyMadeRow> Rows => rows;
}

/// <summary>The commands that need no form: one press adds them, to the menu or to a submenu.</summary>
internal sealed partial class ReadyMadePage
{
    private const int IconSize = 24;

    /// <summary>What the user chooses from, in the order of the lists that offer it.</summary>
    public static readonly CommandMenus[] Choices = [CommandMenus.Both, CommandMenus.Modern, CommandMenus.Classic];

    private CommandTools? _tools;
    private ICommandPages? _pages;
    private SubmenuPlace? _submenu;
    private CommandMenus? _menus;
    private string? _pressed;

    public ReadyMadePage() => InitializeComponent();

    public event EventHandler? Closed;

    public void Initialize(CommandTools tools, ICommandPages pages) => (_tools, _pages) = (tools, pages);

    /// <param name="submenu">Where the command goes; null for the menu itself.</param>
    public async Task ShowAsync(SubmenuPlace? submenu = null)
    {
        (_submenu, _pressed) = (submenu, null);
        (TitleText.Text, HintText.Text) = submenu is null
            ? (UiText.ReadyMadeCommands, UiText.ReadyMadeCommandsHint)
            : (UiText.AddReadyMadeCommand, UiText.AddReadyMadeCommandHint);
        MorePanel.Visibility = MenusBox.Visibility = submenu is null ? Visibility.Visible : Visibility.Collapsed;
        MenusBox.SelectedIndex = Array.IndexOf(Choices, _menus ?? _tools?.Package.UsualMenus ?? CommandMenus.Classic);
        await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        if (_tools is not { } tools)
            return;

        // What is made for files has nothing to do in a submenu for the background, what only Windows can run nothing in one of the modern menu, and what needs that menu
        // nothing in one that is in the other too.
        var submenu = _submenu;
        var (shown, available) = await Task.Run(() =>
        {
            var places = submenu is null ? null : tools.Reader.PlacesOf(submenu.Keys);
            var fitting = ReadyMade.Listed.Where(item => submenu is null || (item.Places.Intersect(places!).Any() && (item.FitsModernMenu || submenu.Keys.Any(key => !key.IsModern)) && (item.FitsClassicMenu || submenu.Keys.All(key => key.IsModern)))).ToList();
            return (fitting, fitting.Where(item => item == ReadyMade.TerminalProfile ? tools.Terminals.AreThere : item.IsAvailable(tools.Files, tools.Registry)).ToHashSet());
        });
        var own = _submenu is null ? tools.Changes.Catalog?.OwnCommands ?? [] : [];

        var focused = FocusedItem();
        List<ReadyMadeRows> groups =
        [
            .. shown.Select(item => new ReadyMadeRow(item, own.FirstOrDefault(command => IsOf(command, item)), available.Contains(item), MenusFor(item)))
                .GroupBy(row => row.Item.Group)
                .Select(group => new ReadyMadeRows(CommandWording.Of(group.Key), [.. group])),
        ];
        Groups.ItemsSource = groups;
        LoadIcons();
        ReturnFocus(focused);

        static bool IsOf(OwnCommand command, ReadyMade item) => string.Equals(command.Key.Name, item.KeyName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>What only Windows itself can run stays in the classic menu, and what needs all that is selected at once in the modern one.</summary>
    private CommandMenus MenusFor(ReadyMade item)
    {
        if (_submenu is { } submenu)
            return CommandKey.MenusOf(submenu.Keys);

        var chosen = Choices.ElementAtOrDefault(MenusBox.SelectedIndex);
        return chosen & (item.FitsModernMenu ? CommandMenus.Both : CommandMenus.Classic) & (item.FitsClassicMenu ? CommandMenus.Both : CommandMenus.Modern);
    }

    private async void OnMenusChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_tools is null || Choices.ElementAtOrDefault(MenusBox.SelectedIndex) is not (not CommandMenus.None and var chosen) || chosen == _menus)
            return;

        _menus = chosen;
        await RefreshAsync();
    }

    /// <summary>Shows the button that leads back to where the catalog was opened from.</summary>
    public void LeadBack() => BackButton.Visibility = Visibility.Visible;

    public void FocusFirst()
    {
        UpdateLayout();
        BackButton.Focus(FocusState.Programmatic);
    }

    /// <summary>Puts the keyboard back on the command whose button was pressed last.</summary>
    /// <returns>False when there is none.</returns>
    public bool FocusPressed()
    {
        UpdateLayout();
        return _pressed is { } id && FindButton(Groups, id)?.Focus(FocusState.Programmatic) is true;
    }

    private void LoadIcons()
    {
        foreach (var row in (Groups.ItemsSource as List<ReadyMadeRows> ?? []).SelectMany(group => group.Rows))
            _ = LoadIconAsync(row);
    }

    private async Task LoadIconAsync(ReadyMadeRow row)
    {
        if (_tools is not { } tools)
            return;

        var store = row.Item.Command.StoreName;
        var source = await Task.Run(() => store is null ? tools.Reader.FindIcon(row.Item.Command.Settings.Icon) : tools.Reader.FindStoreIcon(store));
        if (source is not null)
            row.Icon = await tools.Icons.LoadAsync(source, (int)Math.Round(IconSize * (XamlRoot?.RasterizationScale ?? 1)), ActualTheme is ElementTheme.Light);
    }

    [DynamicWindowsRuntimeCast(typeof(Button))]
    private string? FocusedItem() => XamlRoot is not null && FocusManager.GetFocusedElement(XamlRoot) is Button { Tag: ReadyMadeRow row } ? row.Item.Id : null;

    /// <summary>The button is gone with the old list: its place is taken by that of the same command in the new one.</summary>
    private void ReturnFocus(string? id)
    {
        if (id is null)
            return;

        Groups.UpdateLayout();
        FindButton(Groups, id)?.Focus(FocusState.Programmatic);
    }

    [DynamicWindowsRuntimeCast(typeof(Button))]
    private static Button? FindButton(DependencyObject element, string id) =>
        element is Button { Tag: ReadyMadeRow row } button && row.Item.Id == id
            ? button
            : Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(element))
                .Select(index => FindButton(VisualTreeHelper.GetChild(element, index), id)).FirstOrDefault(found => found is not null);

    [DynamicWindowsRuntimeCast(typeof(Button))]
    private async void OnActionClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ReadyMadeRow row } || _tools is not { } tools || _pages is not { } pages)
            return;

        _pressed = row.Item.Id;
        if (row.AddedCommand is { } added)
        {
            if (added.OpensSubmenu)
                pages.OpenSubmenu(CommandKey.Of(added.Parts), added.Name);
            else
                await pages.OpenSettingsAsync(CommandKey.Of(added.Parts), isInSubmenu: false);
            return;
        }

        var isChosen = row.Item == ReadyMade.TerminalProfile;
        if ((isChosen ? await ChooseProfilesAsync(tools) : row.Item.ToDraft(UiText.ReadyMade)) is not { } draft)
            return;

        if (_submenu is { } submenu)
        {
            if (await tools.Changes.MakeAsync(planner => planner.Commands.AddEntry(submenu.Keys, draft, submenu.Index)))
                Closed?.Invoke(this, EventArgs.Empty);
        }
        else if (!row.Menus.HasFlag(CommandMenus.Modern) || await tools.Package.EnsureAsync())
        {
            await tools.Changes.MakeAsync(planner => planner.Commands.Add(draft, row.Item.Places, Hive.CurrentUser, isChosen ? CommandPlanner.NewKeyName(draft) : row.Item.KeyName, row.Menus));
        }
    }

    /// <returns>Null when the user has chosen none.</returns>
    private static async Task<MenuDraft?> ChooseProfilesAsync(CommandTools tools)
    {
        IReadOnlyList<OwnCommand> own = tools.Changes.Catalog?.OwnCommands ?? [];
        var (editions, isAdded) = await Task.Run(() => (tools.Terminals.Read(), TerminalProfiles.AddedIn(tools.Registry, own)));
        var dialog = new TerminalProfilesDialog(editions, isAdded, tools.Reader, tools.Icons);
        if (!await tools.Changes.AskAsync(dialog) || dialog.Chosen is not { Count: > 0 } chosen)
            return null;

        var (asAdministrator, submenu) = (dialog.AsAdministrator, UiText.ReadyMade(ReadyMade.TerminalProfile.Id));
        return await Task.Run(() => TerminalProfiles.ToDraft(chosen, asAdministrator, submenu, UiText.OpenHereWith, tools.AppIcons));
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args) => LoadIcons();

    private void OnMoreClick(object sender, RoutedEventArgs e)
    {
        if (_tools is not { } tools)
            return;

        try
        {
            tools.Shell.OpenLink(OwnRepository.Commands);
        }
        catch (IOException exception)
        {
            tools.Changes.Tell(UiText.ActionFailed, ErrorWording.Of(exception));
        }
    }

    private void OnBackClick(object sender, RoutedEventArgs e) => Closed?.Invoke(this, EventArgs.Empty);
}
