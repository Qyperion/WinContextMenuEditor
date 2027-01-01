using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Clicked;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Desktop.Advice;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Desktop.Commands;
using WinContextMenuEditor.Desktop.Looks;
using WinContextMenuEditor.Desktop.Special;
using WinContextMenuEditor.Domain;

using Windows.System;

using WinRT;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>A type of files to choose, or null for one extension.</summary>
internal sealed partial record TypeChoice(FileType? Type, string Name)
{
    /// <summary>What the box shows, and what a screen reader says.</summary>
    public override string ToString() => Name;
}

internal sealed class TypeRequestedEventArgs(FileType type) : EventArgs
{
    public FileType Type => type;
}

internal sealed class PageRequestedEventArgs(ShownPage page) : EventArgs
{
    public ShownPage Page => page;
}

/// <param name="isFolder">True for a folder or a drive, false for a file.</param>
internal sealed class ThingRequestedEventArgs(bool isFolder) : EventArgs
{
    public bool IsFolder => isFolder;
}

/// <summary>The list of items with the details of the chosen one. All pages with items are this one, filled differently.</summary>
internal sealed partial class ItemsPage
{
    private const double RoomForDetails = 820;
    private const double WidthWithoutLabel = 44;
    private const int DetailedIconSize = 24;
    private const int CompactIconSize = 16;
    private const int MostSuggestions = 12;

    private readonly Picking _picking;

    private IconImages? _icons;
    private ItemActions? _actions;
    private ChangeActions? _changes;
    private ICommandPages? _pages;
    private UserPreferences? _preferences;
    private SpecialMenus? _special;
    private Looker? _looker;
    private Action<Notice>? _notify;

    private ShownPage? _page;
    private MenuCatalog? _catalog;
    private MenuKind? _firstMenu;
    private Action? _emptyAction;
    private Action? _secondEmptyAction;
    private SurveyedMenus? _surveyed;

    /// <summary>What there is to ask of the menus as they are now; null until somebody wants to know what the extensions show.</summary>
    private IReadOnlyList<SurveyQuestion>? _asked;

    /// <summary>The thing in whose menu the words of the search were looked for as well; null for none.</summary>
    private ClickedThing? _searched;
    private bool _isClosed;
    private bool _isShowingDetails;
    private bool _showsOnlyOff;
    private bool _isRoomForDetails = true;
    private string _extension = ".txt";

    /// <summary>The line that had the keyboard last, or whose details were opened: there the user goes on.</summary>
    private ItemRow? _last;

    public ItemsPage()
    {
        InitializeComponent();
        _picking = new Picking(List, PickBar);
        _picking.Switched += OnPickingSwitched;
        List.GotFocus += (_, _) => _last = Focused().Row ?? _last;
    }

    /// <summary>The lines of the list.</summary>
    private IEnumerable<ItemRow> Rows => (Groups.Source as List<RowGroup> ?? []).SelectMany(group => group);

    /// <summary>True where the user looks at the menu of one type of files, and may not know that others have the same item.</summary>
    private bool AsksForTypes => _page is TypePage or ThingPage;

    /// <summary>True for a search that has not looked at single types of files yet.</summary>
    private bool CanSearchTypes => _page is SearchPage && _catalog?.ItemsOfTypes.Count == 0;

    public event EventHandler? RefreshRequested;

    public event EventHandler? ClearSearchRequested;

    /// <summary>The user wants to see the menu of another type of files.</summary>
    public event EventHandler<TypeRequestedEventArgs>? TypeRequested;

    /// <summary>The user wants to choose something to see the menu of.</summary>
    public event EventHandler<ThingRequestedEventArgs>? ThingRequested;

    /// <summary>The user wants the items of all types of files among what a search finds.</summary>
    public event EventHandler? TypesRequested;

    /// <summary>The user wants to see all of the menu of the thing that the search has looked at.</summary>
    public event EventHandler? ThingMenuRequested;

    /// <summary>The user wants another page in the place of this one.</summary>
    public event EventHandler<PageRequestedEventArgs>? PageRequested;

    /// <summary>The user wants to go back to the suggestions, one of which this page is about.</summary>
    public event EventHandler<SuggestedEventArgs>? BackRequested;

    /// <summary>The bar at the bottom comes and goes, and notices must not lie over it.</summary>
    public event EventHandler? BottomChanged;

    /// <summary>The room the page takes at its bottom for its own.</summary>
    public double BottomHeight => PickBar.RoomNeeded;

    public void Initialize(IconImages icons, ItemActions actions, ChangeActions changes, ICommandPages pages, SpecialMenus special, UserPreferences preferences)
    {
        (_icons, _actions, _changes, _pages, _special, _preferences) = (icons, actions, changes, pages, special, preferences);
        OnAgain.Initialize(changes);
        ApplyDensity();
        changes.Switched += OnSwitched;
        changes.AppMenusChanged += OnAppMenusChanged;
        (_picking.Change, _picking.Save) = (changes.ChangeSeveralAsync, pages.SaveAsync);
        preferences.Changed += (_, _) =>
        {
            ApplyDensity();
            ShowItems();
        };
    }

    /// <summary>Lets the user ask extensions and apps what they add.</summary>
    public void Watch(SurveyedMenus surveyed, Action<Notice> notify)
    {
        var looker = surveyed.Looker;
        (_surveyed, _looker, _notify) = (surveyed, looker, notify);
        Waits.Initialize(looker, notify);
        NewsWaits.Initialize(looker, notify);
    }

    /// <summary>The user wants to know everything anew.</summary>
    public void ForgetLooks()
    {
        Asks.Stop();
        Waits.Forget();
        _surveyed?.Forget();
        (_asked, _searched) = (null, null);
    }

    public void Initialize(ListActions lists) => SaveListButton.Initialize(
        lists, () => _page is not null && _catalog is not null ? new ShownList(_page, Groups.Source as List<RowGroup> ?? [], _catalog, _firstMenu) : null);

    public void Show(ShownPage page)
    {
        // A search changes its page with every letter; the details and what is picked stay for as long as their items are in the list.
        if (!page.IsLike(_page))
        {
            _picking.Leave();
            CloseDetails();
            if (page != _page)
                _last = null;
        }

        if (page is not SearchPage)
        {
            Asks.Stop();
            _searched = null;
        }

        PickBar.CanSave = page is OwnPage;
        _page = page;
        if (page is TypePage { Type: var type })
            ShowType(type);
        ShowItems();
        if (page is SearchPage && _asked is null)
            _ = RenewAskedAsync();
    }

    /// <summary>Takes the same news as they are by now. The list stays as it is, with the details that are open.</summary>
    public void Renew(NewsPage page)
    {
        _page = page;
        if (_catalog is null)
            return;

        var wasOnAgainFocused = OnAgain.IsFocused;
        ShowBars(page, _catalog);
        if (wasOnAgainFocused && !OnAgain.IsFocused)
            FocusList();
    }

    public void ShowReading()
    {
        RefreshButton.IsEnabled = false;

        // While there is a list, it stays until the new one is read.
        if (_catalog is null)
        {
            EmptyState.Visibility = Visibility.Collapsed;
            Reading.Visibility = Visibility.Visible;
        }
    }

    /// <param name="firstMenu">The menu a right-click opens; null when it cannot be told.</param>
    public void ShowCatalog(MenuCatalog catalog, MenuKind? firstMenu)
    {
        (_catalog, _firstMenu) = (catalog, firstMenu);

        // What there was to ask of the menus of before says nothing of these. A search that is shown finds it out at once, and any other as it is opened.
        if (_page is not SearchPage)
            _asked = null;
        GapList.ItemsSource = catalog.Gaps.Select(Wording.Of).ToList();
        GapBar.IsOpen = catalog.Gaps.Count > 0;
        EndReading();
        ShowItems(keepsPlace: true);
        _ = RenewAskedAsync();
    }

    /// <summary>Puts the keyboard into the list, on the line it was on last. Where there is none, it goes to a button that says what it does, or to what the page says. While the
    /// list is read it is put nowhere.</summary>
    /// <param name="made">What the user has made meanwhile: it comes first, if it has a line here.</param>
    public void FocusList(FocusState state = FocusState.Programmatic, IReadOnlyList<CommandKey>? made = null)
    {
        if (made is { Count: > 0 })
        {
            // What is new is on.
            if (_showsOnlyOff)
                Show(ShownItems.All);
            _last = Rows.FirstOrDefault(row => row.Item is OwnCommand own && CommandKey.Of(own.Parts).Intersect(made).Any()) ?? _last;
        }

        // The page may have been hidden until now.
        UpdateLayout();
        if ((_last ?? Rows.FirstOrDefault()) is { } row)
            FocusOn(row, state);
        else if (!EmptyButton.Focus(state) && !TypesLink.Focus(state))
            EmptyText.Focus(state);
    }

    public void ShowFailure(string message)
    {
        _catalog = null;
        OnAgain.Show([], new HashSet<string>());
        EndReading();
        Groups.Source = null;
        ShowEmpty("\uE783", UiText.ReadingFailed, message, UiText.TryAgain, () => RefreshRequested?.Invoke(this, EventArgs.Empty));
    }

    private void EndReading()
    {
        RefreshButton.IsEnabled = true;
        Reading.Visibility = Visibility.Collapsed;
    }

    /// <param name="keepsPlace">True when the page stays the same, so the list must not jump.</param>
    private void ShowItems(bool keepsPlace = false)
    {
        if (_page is null || _preferences is null)
            return;

        TitleText.Text = _page.Title;
        if (_catalog is null)
        {
            HintText.Text = _page.HintFor(page: null);
            return;
        }

        var (wasOnAgainFocused, wasDeleteAllFocused) = (OnAgain.IsFocused, DeleteAllButton.FocusState is not FocusState.Unfocused);
        ShowBars(_page, _catalog);
        if (AsksForTypes)
            _ = _changes?.Elsewhere?.Prepare(_catalog);
        if ((_page is TypePage { Type: var type } && _catalog.Type?.Type != type) || (_page is ThingPage { Thing: { } thing } && _catalog.Clicked?.Thing != thing))
        {
            // It is about to be read.
            HintText.Text = _page.HintFor(page: null);
            CloseDetails();
            Groups.Source = null;
            ShowHiddenButton.Visibility = AskShownButton.Visibility = SearchTypesButton.Visibility = EmptyState.Visibility = Reading.Visibility = Visibility.Collapsed;
            PlaceButtons();
            return;
        }

        _page = WithTexts(_page);
        var page = _page.Of(_catalog, Shown);
        var before = Rows.ToList();
        var (focused, isOnSwitch) = Focused();
        var groups = GroupsOf(page, _catalog);
        var rows = groups.SelectMany(group => group).ToList();

        ShowButtonsAndOptions(_page, _catalog, rows);
        HintText.Text = _page.HintFor(page);
        if (_page is SearchPage)
            FrameworkElementAutomationPeer.FromElement(HintText)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);

        var scroller = keepsPlace ? VisualTree.FindIn<ScrollViewer>(List) : null;
        var place = scroller?.VerticalOffset;
        _picking.Take(rows, () => Groups.Source = groups);
        LoadIcons(rows);
        ShowLinksUnderList(page);
        ShowEmptyStateOf(page);
        if (scroller is not null)
        {
            List.UpdateLayout();
            scroller.ChangeView(horizontalOffset: null, place, zoomFactor: null, disableAnimation: true);
        }

        TakePlaces(before, rows, focused, isOnSwitch);
        if ((wasOnAgainFocused && !OnAgain.IsFocused) || (wasDeleteAllFocused && rows.Count == 0))
            FocusList();
    }

    /// <summary>The line of the open details and the one with the keyboard are gone with the old list: new ones take their places.</summary>
    private void TakePlaces(List<ItemRow> before, List<ItemRow> rows, ItemRow? focused, bool isOnSwitch)
    {
        var chosen = _isShowingDetails ? SameAs(Details.Row) : null;
        _last = InPlaceOf(_last);
        if (!_picking.IsOn)
            Choose(chosen);
        if (isOnSwitch && SameAs(focused) is { } line)
            FocusOn(line, FocusState.Programmatic, isOnSwitch: true);
        else if (focused is not null)
            FocusList();

        ItemRow? InPlaceOf(ItemRow? row)
        {
            var at = row is null ? -1 : before.IndexOf(row);
            var index = at < 0 ? -1 : NextLine.IndexIn(rows.ConvertAll(line => line.Item.Id), before.ConvertAll(line => line.Item.Id), at, IdOf(row!.Item));
            return index < 0 ? null : rows[index];
        }

        ItemRow? SameAs(ItemRow? row) => InPlaceOf(row) is { } line && line.Item.Id == IdOf(row!.Item) ? line : null;

        // An extension has another key once it is turned off or on.
        string IdOf(MenuItem item) => (_catalog?.Find(item) ?? item).Id;
    }

    private List<RowGroup> GroupsOf(CatalogPage page, MenuCatalog catalog)
    {
        var groups = page.Groups.Select(group => RowGroup.Of(group, catalog, _firstMenu)).ToList();
        foreach (var row in groups.SelectMany(group => group))
            (row.Wanted, row.IsPicking) = (_changes?.WantedOf(row.Item), _picking.IsOn);
        ShowWaits(groups);
        NewsWaits.Show(_page is NewsPage news ? AskedOf(news, groups, catalog) : new List<(MenuItem, LookQuestion)>());
        return groups;
    }

    /// <summary>What there is to ask of what is new. No menu waits for what is off.</summary>
    private static List<(MenuItem Item, LookQuestion Question)> AskedOf(NewsPage page, List<RowGroup> groups, MenuCatalog catalog) =>
    [
        .. groups.SelectMany(group => group).Where(row => row.Item.State is not MenuItemState.Disabled).Select(row => (row.Item, Question: page.QuestionOf(row.Item, catalog)))
            .Where(asked => asked.Question is not null).Select(asked => (asked.Item, asked.Question!)),
    ];

    /// <summary>Puts beside each item how long the menu waits for it, as far as that was measured.</summary>
    private void ShowWaits(IEnumerable<RowGroup> groups)
    {
        if (_page is not (ThingPage or NewsPage) || _page is not { } page || _catalog is not { } catalog || _looker is not { } looker)
            return;

        var totals = page is ThingPage ? Waits.Totals : null;
        foreach (var row in groups.SelectMany(group => group))
            row.ShowWait(page.QuestionOf(row.Item, catalog) is { } question ? looker.Known(question) : null, totals);
    }

    private void OnLooked(object? sender, EventArgs e)
    {
        if (Groups.Source is not List<RowGroup> groups)
            return;

        ShowWaits(groups);
        foreach (var row in groups.SelectMany(group => group))
        {
            if (List.ContainerFromItem(row) is { } line)
                AutomationProperties.SetName(line, row.FullName);
        }

        if (_page is ThingPage { Thing: { } thing })
            ShowNotes(thing);
        Details.RefreshLook();
    }

    /// <summary>What was found out of these extensions was true for the settings their apps had then.</summary>
    private void OnAppMenusChanged(object? sender, AppMenusChangedEventArgs e)
    {
        Waits.Forget(e.Classes);
        OnLooked(sender, e);
    }

    private void OnItemRequested(object? sender, ItemRequestedEventArgs e)
    {
        if ((Groups.Source as List<RowGroup> ?? []).SelectMany(group => group).FirstOrDefault(row => row.Item.Id == e.Item.Id) is not { } row)
            return;

        // The details take room from the list, and the line would be out of sight again.
        Choose(_last = row);
        List.UpdateLayout();
        List.ScrollIntoView(row);
        if (!_isRoomForDetails)
            Details.FocusFirst();
    }

    /// <summary>What a page has beside its list: a menu that is no right-click has things of its own to add and to switch.</summary>
    private void ShowButtonsAndOptions(ShownPage page, MenuCatalog catalog, List<ItemRow> rows)
    {
        // Were it gone while items are picked, the buttons might find room beside the title, and jump there from under the pointer.
        DeleteAllButton.Visibility = page is LeftoversPage && rows.Exists(row => row.Item.CanBeDeleted) ? Visibility.Visible : Visibility.Collapsed;
        DeleteAllButton.IsEnabled = !_picking.IsOn;
        SelectButton.Visibility = _picking.IsOn || rows.Exists(row => row.CanBePicked) ? Visibility.Visible : Visibility.Collapsed;
        ModernMenuButton.Visibility = page is OwnPage && catalog.Items.Any(item => item is ModernVerb) ? Visibility.Visible : Visibility.Collapsed;

        var add = SpecialMenus.AddTextOf(page);
        AddButton.Label = add ?? "";
        AddButton.Visibility = add is null ? Visibility.Collapsed : Visibility.Visible;

        DefaultsButton.Visibility = SpecialMenus.HasDefaults(page) ? Visibility.Visible : Visibility.Collapsed;
        ChooseThingButton.Visibility = page is ThingPage { Thing: not null } ? Visibility.Visible : Visibility.Collapsed;
        ModernMenuButton.Visibility = page is OwnPage && catalog.Items.Any(item => item is ModernVerb) ? Visibility.Visible : Visibility.Collapsed;

        // A command of the user is clicked, not dragged.
        NewButton.Visibility = add is null && page is not (TargetPage { Target: ClickTarget.Dragging } or ThingPage { Thing: null } or NewsPage or LeftoversPage or SuggestedPage) ? Visibility.Visible : Visibility.Collapsed;

        // What is new is listed whether it is on or off, and so is what is left behind.
        ShownButton.Visibility = page is NewsPage or LeftoversPage ? Visibility.Collapsed : Visibility.Visible;
        PlaceButtons();

        ShowTypesLink(page, catalog);
        var options = _special?.OptionsOf(page, catalog).ToList() ?? [];
        OptionList.ItemsSource = options;
        OptionList.Visibility = options.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>What lies between the title of a page and its list.</summary>
    private void ShowBars(ShownPage page, MenuCatalog catalog)
    {
        TypeBar.Visibility = page is TypePage ? Visibility.Visible : Visibility.Collapsed;
        BackLink.Visibility = page is SuggestedPage ? Visibility.Visible : Visibility.Collapsed;
        ShowThing((page as ThingPage)?.Thing);
        var news = (page as NewsPage)?.News ?? [];
        OnAgain.Show(MenuNews.OnAgain(catalog, news), MenuNews.OnAgainForAll(catalog, news));
    }

    private void ShowLinksUnderList(CatalogPage page)
    {
        ShowHiddenButton.Content = _showsOnlyOff ? UiText.HiddenOnCount(page.HiddenCount) : UiText.HiddenCount(page.HiddenCount);
        ShowHiddenButton.Visibility = page.HiddenCount > 0 && page.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        AskShownButton.Content = UiText.AskShown;
        AskShownButton.Visibility = _page is SearchPage && page.Count > 0 && !IsAllAsked && !Asks.IsAsking ? Visibility.Visible : Visibility.Collapsed;
        SearchTypesButton.Content = UiText.SearchTypes;
        SearchTypesButton.IsEnabled = true;
        SearchTypesButton.Visibility = CanSearchTypes ? Visibility.Visible : Visibility.Collapsed;

        // The line is known, but its item is none of those that were read.
        if (CanSearchTypes && _page is SearchPage { Query: var query, Texts: var texts } && _catalog is { } catalog && texts.HasLineOfNone(query, catalog.AllItems))
            ReadTypes();
    }

    private void ShowEmptyStateOf(CatalogPage page)
    {
        // What is new may be in the menus of file types, which are only being read now.
        var isComing = page.Count == 0 && _page is NewsPage { News.Count: > 0 } or { HasTypes: true } && _catalog?.ItemsOfTypes.Count == 0;
        Reading.Visibility = isComing ? Visibility.Visible : Visibility.Collapsed;
        if (page.Count > 0 || isComing)
            EmptyState.Visibility = Visibility.Collapsed;
        else if (_page is ThingPage { Thing: null })
            ShowEmptyThing();
        else if (page.HiddenCount > 0 && _showsOnlyOff)
            ShowEmpty("\uE73E", UiText.NothingOff, UiText.NothingOffHint, UiText.ShowAllItems, () => Show(ShownItems.All));
        else if (page.HiddenCount > 0)
            ShowEmpty("\uED1A", UiText.AllHidden, UiText.AllHiddenHint, UiText.ShowTurnedOff, () => Show(ShownItems.All));
        else if (_page is SearchPage)
            ShowNothingFound();
        else if (_page is NewsPage)
            ShowEmpty("\uE73E", UiText.NothingNew, _preferences?.Current.IgnoresNewItems is true ? UiText.NothingNewIgnoredHint : UiText.NothingNewHint, button: null, action: null);
        else if (_page is LeftoversPage { HasTypes: var hasTypes })
            ShowEmpty("\uE73E", UiText.NoLeftovers, hasTypes ? UiText.NoLeftoversWithTypesHint : UiText.NoLeftoversHint, hasTypes ? null : UiText.ShowTypes, RequestOtherTypes);
        else if (_page is OwnPage)
            ShowEmpty("\uE77B", UiText.NothingOwn, UiText.NothingOwnHint, UiText.NewCommand, () => _pages?.OpenNew(isSubmenu: false));
        else if (_page is TargetPage { Target: ClickTarget.Dragging })
            ShowEmpty("\uE8A9", UiText.NothingHere, UiText.NothingToDragHint, button: null, action: null);
        else if (_page is TypePage)
            ShowEmpty("\uE8A9", UiText.NothingHere, UiText.NothingOfTypeHint, UiText.NewCommand, () => _pages?.OpenNew(isSubmenu: false, submenu: null, PlaceOfPage()));
        else
            ShowEmpty("\uE8A9", UiText.NothingHere, UiText.NothingHereHint, button: null, action: null);
    }

    private void ShowEmptyThing() =>
        ShowEmpty("\uE8E5", UiText.DropTitle, UiText.DropHint, UiText.ChooseFile, () => RequestThing(isFolder: false), (UiText.ChooseFolder, () => RequestThing(isFolder: true)));

    /// <summary>Says where the words may be all the same: first with the extensions, and then in the menu of the very file the user has seen them in.</summary>
    private void ShowNothingFound()
    {
        if (Asks.IsAsking)
            ShowEmpty("\uE721", UiText.NothingFoundYet, UiText.NothingFoundYetHint, button: null, action: null);
        else if (!IsAllAsked)
            ShowEmpty("\uE721", UiText.NothingFound, UiText.Sentences(UiText.NothingFoundHint, UiText.AskShownHint), UiText.AskShown, AskShown, CanSearchTypes ? (UiText.SearchTypes, RequestTypes) : (UiText.ClearSearch, ClearSearch));
        else if (_searched is { } thing)
            ShowEmpty("\uE721", UiText.NothingFound, UiText.NotInMenuOf(thing.Name), UiText.ShowItsMenu, () => ThingMenuRequested?.Invoke(this, EventArgs.Empty), (UiText.ChooseFile, () => RequestThing(isFolder: false)));
        else
            ShowEmpty("\uE721", UiText.NothingFound, SilenceText(), UiText.ChooseFile, () => RequestThing(isFolder: false), (UiText.ChooseFolder, () => RequestThing(isFolder: true)));

        void ClearSearch() => ClearSearchRequested?.Invoke(this, EventArgs.Empty);

        void AskShown() => _ = AskShownAsync();
    }

    /// <summary>What was asked, and which of the extensions may show the words without having told.</summary>
    private string SilenceText()
    {
        var silence = _asked is { } asked && _looker is { } looker && _catalog is { } catalog ? MenuSurvey.SilenceOf(asked, looker.Known, catalog) : null;
        return string.Join(Environment.NewLine, new[]
        {
            UiText.AskedAbout,
            silence is { NothingCount: > 0 and var nothing } ? UiText.AddedNothing(nothing) : "",
            silence is { WithoutText: [_, ..] drawn } ? UiText.LinesWithoutText(LookWording.NamesOf(drawn.Select(item => item.Name))) : "",
            silence is { Failed: [_, ..] failed } ? UiText.DidNotAnswer(LookWording.NamesOf(failed.Select(item => item.Name))) : "",
            silence is { OffCount: > 0 and var off } ? UiText.NotAskedSinceOff(off) : "",
            UiText.DropToSearchHint,
        }.Where(text => text.Length > 0));
    }

    private void ShowThing(ClickedThing? thing)
    {
        ThingBar.Visibility = thing is null ? Visibility.Collapsed : Visibility.Visible;
        Waits.Show(thing is not null && _catalog?.Clicked is { } menu && menu.Thing == thing ? menu : null);
        if (thing is null)
            return;

        ThingIcon.Glyph = Wording.GlyphOf(thing);
        (ThingName.Text, ThingPath.Text) = (thing.Name, thing.Path);
        ShowNotes(thing);
    }

    private void ShowNotes(ClickedThing thing) => ThingNotes.ItemsSource = Wording.NotesOf(thing, isMeasured: Waits.Totals is { } totals && totals.Gone != thing).ToList();

    private void RequestThing(bool isFolder) => ThingRequested?.Invoke(this, new ThingRequestedEventArgs(isFolder));

    private void OnChooseFileClick(object sender, RoutedEventArgs e) => RequestThing(isFolder: false);

    private void OnChooseFolderClick(object sender, RoutedEventArgs e) => RequestThing(isFolder: true);

    /// <summary>The line that has the keyboard, on itself or on its switch.</summary>
    [DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    [DynamicWindowsRuntimeCast(typeof(ToggleSwitch))]
    private (ItemRow? Row, bool IsOnSwitch) Focused() => FocusManager.GetFocusedElement(XamlRoot) switch
    {
        ToggleSwitch { Tag: ItemRow row } => (row, true),
        DependencyObject element => (List.ItemFromContainer(element) as ItemRow, false),
        _ => (null, false),
    };

    [DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    private void FocusOn(ItemRow row, FocusState state, bool isOnSwitch = false)
    {
        // Whoever has a mouse looks at something else by now, if this line is out of sight.
        if (state is not FocusState.Pointer)
            List.ScrollIntoView(row);
        List.UpdateLayout();
        if (List.ContainerFromItem(row) is not ListViewItem line)
            return;

        // While several are picked, a line that cannot be is out of use.
        if ((isOnSwitch ? VisualTree.FindIn<ToggleSwitch>(line) : (Control)line)?.Focus(state) is not true)
            List.Focus(state);
    }

    private void ShowEmpty(string glyph, string title, string hint, string? button, Action? action, (string Text, Action Act)? second = null)
    {
        SecondEmptyButton.Content = second?.Text;
        SecondEmptyButton.Visibility = second is null ? Visibility.Collapsed : Visibility.Visible;
        _secondEmptyAction = second?.Act;
        EmptyIcon.Glyph = glyph;
        EmptyTitle.Text = title;
        EmptyHint.Text = hint;
        AutomationProperties.SetName(EmptyText, title);
        AutomationProperties.SetHelpText(EmptyText, hint);
        EmptyButton.Content = button;
        EmptyButton.Visibility = button is null ? Visibility.Collapsed : Visibility.Visible;
        _emptyAction = action;
        EmptyState.Visibility = Visibility.Visible;
    }

    private void LoadIcons(IEnumerable<ItemRow> rows)
    {
        var size = (int)Math.Round((_preferences?.Current.IsCompact is true ? CompactIconSize : DetailedIconSize) * (XamlRoot?.RasterizationScale ?? 1));
        foreach (var row in rows)
            _ = LoadIconAsync(row, size, ActualTheme is ElementTheme.Light);
    }

    private async Task LoadIconAsync(ItemRow row, int size, bool isOnLight)
    {
        if (row.Item.Icon is { } source && _icons is not null)
            row.Icon = await _icons.LoadAsync(source, size, isOnLight);
    }

    [DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    private void ApplyDensity()
    {
        if (_preferences is null)
            return;

        var isCompact = _preferences.Current.IsCompact;
        List.ItemTemplate = (DataTemplate)Resources[isCompact ? "CompactRow" : "DetailedRow"];
        CompactButton.IsChecked = isCompact;
        ShowShown();
    }

    /// <summary>Which items the page lists. Only those that are off is a question for now: whoever starts the app a week later must not find its pages empty.</summary>
    private ShownItems Shown => _showsOnlyOff ? ShownItems.Off : _preferences?.Current.HidesTurnedOff is true ? ShownItems.On : ShownItems.All;

    private void Show(ShownItems shown)
    {
        var wasOnlyOff = _showsOnlyOff;
        _showsOnlyOff = shown is ShownItems.Off;
        var hidesTurnedOff = _preferences?.Current.HidesTurnedOff;

        // The preferences are not touched by a look at what is off. Once they change, the page is shown anew by itself.
        if (!_showsOnlyOff && hidesTurnedOff != (shown is ShownItems.On))
        {
            _preferences?.Change(settings => settings with { HidesTurnedOff = shown is ShownItems.On });
            return;
        }

        ShowShown();
        if (wasOnlyOff != _showsOnlyOff)
            ShowItems();
    }

    /// <summary>Has the button say which items there are: a list without some of them must not be taken for the whole.</summary>
    private void ShowShown()
    {
        var shown = Shown;
        foreach (var (choice, of) in new[] { (AllChoice, ShownItems.All), (OnChoice, ShownItems.On), (OffChoice, ShownItems.Off) })
            (choice.Text, choice.Tag, choice.IsChecked) = (TextOf(of), of, of == shown);
        ShownButton.Label = TextOf(shown);
        AutomationProperties.SetName(ShownButton, UiText.ShownItems(TextOf(shown)));
        ShownIcon.Style = shown is ShownItems.All ? null : MarkedIcon;

        static string TextOf(ShownItems items) => items switch
        {
            ShownItems.On => UiText.ShownOn,
            ShownItems.Off => UiText.ShownOff,
            _ => UiText.ShownAll,
        };
    }

    private void Choose(ItemRow? row)
    {
        if (row is null)
        {
            CloseDetails();
            return;
        }

        List.SelectedItem = row;
        List.ScrollIntoView(row);
        ShowDetails(row);
    }

    private void ShowDetails(ItemRow row)
    {
        if (_actions is null || _changes is null || _pages is null || _special is null)
            return;

        if (Details.Row != row)
        {
            Details.Show(row, _actions, _changes, _pages, _special, AsksForTypes);
            if (_looker is not null && _notify is not null && _page is not null && _catalog is not null)
                Details.ShowLook(_page.QuestionOf(row.Item, _catalog), _looker, _notify);
        }

        _isShowingDetails = true;
        PlaceDetails();
    }

    private void CloseDetails()
    {
        // The keyboard would be left inside what is no longer there.
        if (_isShowingDetails && Details.HasFocus)
            FocusList();

        // The choice marks whose details are shown.
        List.SelectedItem = null;
        _isShowingDetails = false;
        PlaceDetails();
    }

    private void PlaceDetails()
    {
        Details.Visibility = _isShowingDetails ? Visibility.Visible : Visibility.Collapsed;
        Cover.Visibility = _isShowingDetails && !_isRoomForDetails ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumn(Details, _isRoomForDetails ? 1 : 0);
        Grid.SetColumnSpan(Details, _isRoomForDetails ? 1 : 2);
    }


    private void OnItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not ItemRow row || _picking.TryStart(row, _isShowingDetails ? Details.Row : null))
            return;

        ShowDetails(_last = row);
        if (!_isRoomForDetails)
            Details.FocusFirst();
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // The arrow keys move the choice: details that are open beside the list follow it.
        if (_isShowingDetails && _isRoomForDetails && List.SelectedItem is ItemRow row)
            ShowDetails(row);
        _picking.OnSelectionChanged(e);
    }

    private void OnPickingSwitched(object? sender, PickingSwitchedEventArgs e)
    {
        CloseDetails();
        SelectButton.IsChecked = _picking.IsOn;
        var isInList = Focused().Row is not null;
        ShowItems(keepsPlace: true);
        BottomChanged?.Invoke(this, EventArgs.Empty);

        // The keyboard was on the button for it, or in the bar that is gone.
        if (e.MovesKeyboard && !isInList)
            FocusList();
    }

    private void OnSelectClick(object sender, RoutedEventArgs e)
    {
        if (_picking.IsOn)
            _picking.End();
        else
            _picking.Start();
    }

    private void OnPickAllClick(object sender, RoutedEventArgs e) => PickGroup(sender, isPicked: true);

    private void OnPickNoneClick(object sender, RoutedEventArgs e) => PickGroup(sender, isPicked: false);

    [DynamicWindowsRuntimeCast(typeof(HyperlinkButton))]
    private void PickGroup(object sender, bool isPicked)
    {
        if (sender is HyperlinkButton { Tag: RowGroup group })
            _picking.Pick(group, isPicked);
    }

    private async void OnDeleteAllClick(object sender, RoutedEventArgs e)
    {
        if (_changes is not null)
            await _changes.ChangeSeveralAsync(ChangeKind.Delete, Rows.Select(row => row.Item).ToList());
    }

    /// <summary>Whether the page has the items of single types of files too is said where it can be changed.</summary>
    private void ShowTypesLink(ShownPage page, MenuCatalog catalog)
    {
        var isReading = page.HasTypes && catalog.ItemsOfTypes.Count == 0;
        TypesLink.Content = isReading ? UiText.ReadingTypes : page.HasTypes ? UiText.LeaveOutTypes : UiText.ShowTypes;
        TypesLink.IsEnabled = !isReading;
        TypesLink.Visibility = page.WithOtherTypes is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnBackLinkClick(object sender, RoutedEventArgs e)
    {
        if (_page is SuggestedPage { Known: var known })
            BackRequested?.Invoke(this, new SuggestedEventArgs(known));
    }

    private void OnTypesLinkClick(object sender, RoutedEventArgs e) => RequestOtherTypes();

    private void RequestOtherTypes()
    {
        // The link is out of use while the types are read, and the button of the empty state is gone.
        FocusList();
        if (_page?.WithOtherTypes is { } other)
            PageRequested?.Invoke(this, new PageRequestedEventArgs(other));
    }

    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.InRecycleQueue || args.Item is not ItemRow row)
            return;

        args.ItemContainer.IsEnabled = !row.IsPicking || row.CanBePicked;
        AutomationProperties.SetName(args.ItemContainer, row.FullName);
        AutomationProperties.SetAutomationId(args.ItemContainer, row.Item.Id);

        // The list uses its lines again for other items.
        args.ItemContainer.ContextRequested -= OnContextRequested;
        args.ItemContainer.ContextRequested += OnContextRequested;
    }

    private void OnContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        if (List.ItemFromContainer(sender) is not ItemRow row || _actions is null || _changes is null || _pages is null || _special is null)
            return;

        // The menu key has no position: the menu opens beside the line.
        MenuOf(row, _actions, _changes, _pages, _special, _page?.HasTypes is true, AsksForTypes).ShowAt(sender, new FlyoutShowOptions { Position = args.TryGetPosition(sender, out var position) ? position : null });
        args.Handled = true;
    }

    /// <param name="hasTypes">True when all of an app is taken with its items of single types of files.</param>
    /// <param name="asksForTypes">See <see cref="ChangeActions.SwitchAsync(MenuItem, bool, bool)"/>.</param>
    private static MenuFlyout MenuOf(ItemRow row, ItemActions actions, ChangeActions changes, ICommandPages pages, SpecialMenus special, bool hasTypes, bool asksForTypes)
    {
        var menu = new MenuFlyout();
        if (row.CanBeSwitched)
        {
            Add(row.IsOn
                ? new ItemAction(UiText.TurnOff, "\uE733", () => changes.SwitchAsync(row.Item, isOn: false, asksForTypes))
                : new ItemAction(UiText.TurnOn, "\uE73E", () => changes.SwitchAsync(row.Item, isOn: true, asksForTypes)));
        }

        foreach (var action in pages.For(row.Item).Concat(special.For(row.Item)).Concat(changes.For(row.Item)).Concat(changes.ForAppOf(row.Item, hasTypes)))
            Add(action);

        if (menu.Items.Count > 0)
            menu.Items.Add(new MenuFlyoutSeparator());
        foreach (var action in actions.For(row.Item))
            Add(action);

        var copy = new MenuFlyoutSubItem { Text = UiText.Copy, Icon = new FontIcon { Glyph = "\uE8C8" } };
        foreach (var field in ItemActions.FieldsOf(row.Item))
        {
            var entry = new MenuFlyoutItem { Text = field.Label };
            entry.Click += async (_, _) => await actions.CopyAsync(field.Value);
            copy.Items.Add(entry);
        }

        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(copy);
        return menu;

        void Add(ItemAction action)
        {
            var entry = new MenuFlyoutItem { Text = action.Text, Icon = new FontIcon { Glyph = action.Glyph } };
            entry.Click += async (_, _) => await action.Run();
            menu.Items.Add(entry);
        }
    }

    /// <remarks>It also comes when the list fills a line with another item, and halfway through that the switch may still name the
    /// item from before. Only a switch in the line of its own item was pressed by somebody.</remarks>
    [DynamicWindowsRuntimeCast(typeof(ToggleSwitch))]
    private async void OnToggled(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleSwitch { Tag: ItemRow row } button || button.IsOn == row.IsOn || _changes is null
            || List.ContainerFromItem(row) is not { } line || !object.Equals(VisualTree.FindIn<ToggleSwitch>(line), button))
        {
            return;
        }

        await _changes.SwitchAsync(row.Item, button.IsOn, AsksForTypes);
    }

    /// <summary>The list may have been made anew since the item was switched, so its line is looked for.</summary>
    private void OnSwitched(object? sender, SwitchedEventArgs e)
    {
        foreach (var row in Rows.Where(row => row.Item.Id == e.Item.Id))
            row.Wanted = _changes?.WantedOf(e.Item);
    }

    private async void OnTurnAllOffClick(object sender, RoutedEventArgs e) => await SwitchGroupAsync(sender, isOn: false);

    private async void OnTurnAllOnClick(object sender, RoutedEventArgs e) => await SwitchGroupAsync(sender, isOn: true);

    [DynamicWindowsRuntimeCast(typeof(HyperlinkButton))]
    private async Task SwitchGroupAsync(object sender, bool isOn)
    {
        if (sender is HyperlinkButton { Tag: RowGroup group } && _changes is not null)
            await _changes.SwitchAppAsync(group[0].Item.Owner.Name, group.ConvertAll(row => row.Item), isOn);
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        _isRoomForDetails = e.NewSize.Width >= RoomForDetails;
        PlaceDetails();
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args) => LoadIcons(Rows);

    private void OnListSizeChanged(object sender, SizeChangedEventArgs e) => PlaceButtons();

    private void PlaceButtons()
    {
        // The page may not have been shown yet.
        var width = Header.ActualWidth - Header.Padding.Left - Header.Padding.Right - Header.ColumnSpacing;
        if (width <= 0)
            return;

        // How wide the buttons are is only known once they are so. A margin would count as well.
        Commands.Margin = default;
        ShowLabels(false);
        var withoutLabels = VisualTree.WidthOf(Commands);
        ShowLabels(true);
        var (isBelow, hasLabels) = HeaderRoom.For(width, VisualTree.WidthOf(TitleText), VisualTree.WidthOf(Commands), withoutLabels);
        ShowLabels(hasLabels);
        ShowToolTips(!hasLabels);
        Grid.SetRow(Commands, isBelow ? 1 : 0);
        Grid.SetColumn(Commands, isBelow ? 0 : 1);
        Grid.SetColumnSpan(Commands, isBelow ? 2 : 1);
        Commands.HorizontalAlignment = isBelow ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
        if (isBelow)
            Commands.Margin = new Thickness(-16, 0, 0, 0);

        void ShowLabels(bool areShown)
        {
            Commands.DefaultLabelPosition = areShown ? CommandBarDefaultLabelPosition.Right : CommandBarDefaultLabelPosition.Collapsed;
            foreach (var button in new FrameworkElement[] { NewButton, AddButton, ChooseThingButton, DefaultsButton, ModernMenuButton, DeleteAllButton, SelectButton, ShownButton, CompactButton, SaveListButton, RefreshButton })
                button.Width = areShown ? double.NaN : WidthWithoutLabel;
        }

        // An icon alone does not say what it does. The button to choose a file by says more than its label at any width.
        void ShowToolTips(bool areShown)
        {
            foreach (var button in new AppBarButton[] { NewButton, AddButton, DefaultsButton, ModernMenuButton, DeleteAllButton, SaveListButton, RefreshButton })
                ToolTipService.SetToolTip(button, areShown ? button.Label : null);
            foreach (var button in new[] { SelectButton, CompactButton })
                ToolTipService.SetToolTip(button, areShown ? button.Label : null);
            ToolTipService.SetToolTip(ShownButton, areShown ? AutomationProperties.GetName(ShownButton) : null);
        }
    }

    private void OnCloseRequested(object? sender, EventArgs e) => CloseDetails();

    private void OnCoverTapped(object sender, TappedRoutedEventArgs e) => CloseDetails();

    private void OnEscapeInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = _isShowingDetails;
        CloseDetails();
    }

    [DynamicWindowsRuntimeCast(typeof(RadioMenuFlyoutItem))]
    private void OnShownClick(object sender, RoutedEventArgs e)
    {
        if (sender is RadioMenuFlyoutItem { Tag: ShownItems shown })
            Show(shown);
    }

    private void OnCompactClick(object sender, RoutedEventArgs e) =>
        _preferences?.Change(settings => settings with { IsCompact = CompactButton.IsChecked is true });

    private async void OnOpenFileClick(object sender, RoutedEventArgs e)
    {
        if (_pages is not null)
            await _pages.OpenFileAsync();
    }

    private void OnNewCommandClick(object sender, RoutedEventArgs e) => _pages?.OpenNew(isSubmenu: false, submenu: null, PlaceOfPage());

    private void OnNewSubmenuClick(object sender, RoutedEventArgs e) => _pages?.OpenNew(isSubmenu: true, submenu: null, PlaceOfPage());

    private void OnNewReadyMadeClick(object sender, RoutedEventArgs e) => _pages?.OpenReadyMade();

    private async void OnNewFromClassicClick(object sender, RoutedEventArgs e) => await (_pages?.OpenClassicAsync() ?? Task.CompletedTask);

    private void OnModernMenuClick(object sender, RoutedEventArgs e) => _pages?.OpenModernMenu();

    /// <summary>What a new command is most likely for.</summary>
    private MenuPlace? PlaceOfPage() => _page switch
    {
        TargetPage { Target: var target } => target.MainPlace,
        TypePage { Type: var type } => type.OwnPlace,
        ThingPage { Thing: { Type: { } type } } => type.OwnPlace,
        ThingPage { Thing.Kind: ClickedKind.Folder } => MenuPlace.Directory,
        ThingPage { Thing.Kind: ClickedKind.Drive } => MenuPlace.Drive,
        _ => null,
    };

    /// <summary>Puts the type into the boxes it is chosen by.</summary>
    private void ShowType(FileType type)
    {
        if (TypeBox.Items.Count == 0)
        {
            foreach (var choice in FileType.KindsOfFiles.Concat(FileType.KindsOfFolders).Concat(FileType.Special).Select(kind => new TypeChoice(kind, Wording.Of(kind))).Prepend(new TypeChoice(Type: null, UiText.OneExtension)))
                TypeBox.Items.Add(choice);
        }

        TypeBox.SelectedItem = TypeBox.Items.OfType<TypeChoice>().First(choice => choice.Type == (type.IsExtension ? null : type));
        ExtensionBox.Visibility = type.IsExtension ? Visibility.Visible : Visibility.Collapsed;
        if (type.IsExtension)
            ExtensionBox.Text = _extension = type.Key;
    }

    private void OnTypeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TypeBox.SelectedItem is TypeChoice { Type: var chosen } && _page is TypePage { Type: var shown } && (chosen ?? new FileType(_extension)) is var wanted && wanted != shown)
            TypeRequested?.Invoke(this, new TypeRequestedEventArgs(wanted));
    }

    private void OnExtensionTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason is AutoSuggestionBoxTextChangeReason.UserInput)
            sender.ItemsSource = SuggestionsFor(sender.Text);
    }

    /// <summary>Those that start with what was typed come first.</summary>
    private List<string> SuggestionsFor(string text)
    {
        var typed = text.Trim().TrimStart('*').TrimStart('.');
        return SearchQuery.Parse(typed) is not { } query ? [] :
        [
            .. (_catalog?.Extensions ?? []).Where(extension => query.Matches(extension))
                .OrderBy(extension => !extension.StartsWith($".{typed}", StringComparison.OrdinalIgnoreCase)).ThenBy(extension => extension.Length).Take(MostSuggestions),
        ];
    }

    private void OnExtensionSubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var typed = new FileFilter(FileFilterKind.Extensions, args.ChosenSuggestion as string ?? args.QueryText).Extensions;
        if (typed is [var extension, ..] && FileFilter.IsExtension(extension))
            TypeRequested?.Invoke(this, new TypeRequestedEventArgs(new FileType(extension)));
    }

    private void RequestTypes()
    {
        FocusList();
        ReadTypes();
    }

    private void ReadTypes()
    {
        SearchTypesButton.Content = UiText.ReadingTypes;
        SearchTypesButton.IsEnabled = false;
        TypesRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>A search goes by what the extensions are known to show, too, wherever in the app they were asked.</summary>
    private ShownPage WithTexts(ShownPage page) => page is SearchPage search && _looker is { } looker ? search with { Texts = new ShownTexts(looker.KnownNow()) } : page;

    private bool IsAllAsked => _asked is { } asked && _looker is { } looker && asked.All(entry => looker.Known(entry.Question) is not null);

    /// <summary>True where a thing that is dropped is to be searched for the words, and not to be shown instead of them.</summary>
    public bool SearchesThing => _page is SearchPage && IsAllAsked && !Asks.IsAsking && !Rows.Any();

    /// <summary>Finds out what there would be to ask of the menus as they are now, once somebody has asked at all.</summary>
    private async Task RenewAskedAsync()
    {
        if (_surveyed is not { WereAsked: true } surveyed || _catalog is not { } catalog || _page is not SearchPage)
            return;

        var asked = await surveyed.QuestionsAsync(catalog);
        if (!ReferenceEquals(catalog, _catalog) || _isClosed)
            return;

        _asked = asked;
        if (_page is SearchPage && !Asks.IsAsking)
            ShowItems(keepsPlace: true);
    }

    /// <summary>Asks the extensions what they show for all usual things, and reads the items of single types of files: some extensions are only there.</summary>
    private async Task AskShownAsync()
    {
        if (_surveyed is not { } surveyed || _catalog is not { } catalog)
            return;

        if (CanSearchTypes)
            ReadTypes();
        var asked = await surveyed.QuestionsAsync(catalog);
        await AskAsync(asked.Select(entry => entry.Item).ToList(), (next, cancellation) => surveyed.AskAsync(asked, next, cancellation, leavesKnown: true));
        await RenewAskedAsync();
        if (_page is SearchPage && !_isClosed)
            TellWhatIsFound();
    }

    /// <summary>Looks for the words in the menu of one thing, once its menu is read.</summary>
    public async Task SearchThingAsync(ClickedThing thing)
    {
        if (_looker is not { } looker || _page is not SearchPage || _catalog?.Clicked is not { } menu || menu.Thing != thing)
            return;

        // Only when all were asked can it be said that nothing there has the words.
        var isWhole = await AskAsync(LookTotals.QuestionsOf(menu).Select(entry => entry.Item).ToList(), (next, cancellation) => looker.AskAllAsync(menu, next, cancellation, leavesKnown: true));
        if (_page is not SearchPage || _isClosed)
            return;

        _searched = isWhole ? thing : null;
        ShowItems(keepsPlace: true);
        TellWhatIsFound();
    }

    /// <returns>False when not all were asked.</returns>
    private async Task<bool> AskAsync(IReadOnlyList<MenuItem> items, Func<Action<int>, CancellationToken, Task> ask)
    {
        if (_page is not SearchPage || Asks.IsAsking || _notify is not { } notify)
            return false;

        // The button is gone while it is asked.
        var isOnButton = new Control[] { EmptyButton, SecondEmptyButton, AskShownButton }.Any(button => button.FocusState is not FocusState.Unfocused);
        var running = Asks.RunAsync(items, ask, notify);
        ShowItems(keepsPlace: true);
        if (isOnButton)
            Asks.FocusStop();
        var isWhole = await running;
        if (_page is not SearchPage || _isClosed)
            return isWhole;

        ShowItems(keepsPlace: true);
        if (Asks.HadKeyboard)
            FocusList();
        return isWhole;
    }

    /// <summary>The window is gone, and nothing may touch its controls any more.</summary>
    public void Close()
    {
        _isClosed = true;
        Asks.Close();
        Waits.Close();
        NewsWaits.Close();
    }

    private void TellWhatIsFound() => LookWording.Announce(HintText, EmptyState.Visibility is Visibility.Visible ? new[] { EmptyTitle.Text, EmptyHint.Text } : new[] { HintText.Text });

    /// <summary>What an answer brings is there at once. The list stays as it is for the others.</summary>
    private void OnAskLooked(object? sender, EventArgs e)
    {
        if (_page is SearchPage && _catalog is { } catalog && WithTexts(_page).Of(catalog, Shown).Count != Rows.Count())
            ShowItems(keepsPlace: true);
    }

    private async void OnAskShownClick(object sender, RoutedEventArgs e) => await AskShownAsync();

    private void OnSearchTypesClick(object sender, RoutedEventArgs e) => RequestTypes();

    private async void OnAddClick(object sender, RoutedEventArgs e)
    {
        if (_special is not null && _page is not null)
            await _special.AddAsync(_page);
    }

    private async void OnDefaultsClick(object sender, RoutedEventArgs e)
    {
        if (_special is not null && _page is not null)
            await _special.BringBackDefaultsAsync(_page);
    }

    [DynamicWindowsRuntimeCast(typeof(ToggleSwitch))]
    private async void OnOptionToggled(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleSwitch { Tag: PageOption option } button && button.IsOn != option.IsOn)
            await option.ChangeAsync(button.IsOn);
    }

    /// <summary>Alt with an arrow moves the item. The list would take the arrow for itself before any accelerator.</summary>
    private async void OnListPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!e.KeyStatus.IsMenuKeyDown || e.Key is not (VirtualKey.Up or VirtualKey.Down) || _special is not { } special
            || Focused().Row is not { Item: var focused } || _catalog?.Items.FirstOrDefault(item => item.Id == focused.Id) is not { } item)
        {
            return;
        }

        var step = e.Key is VirtualKey.Up ? -1 : 1;
        e.Handled = item is not ClassicMenuItem;
        if (special.CanMove(item, step))
            await special.MoveAsync(item, step);
    }

    private void OnRefreshClick(object sender, RoutedEventArgs e) => RefreshRequested?.Invoke(this, EventArgs.Empty);

    private void OnShowHiddenClick(object sender, RoutedEventArgs e) => Show(ShownItems.All);

    private void OnEmptyButtonClick(object sender, RoutedEventArgs e) => _emptyAction?.Invoke();

    private void OnSecondEmptyButtonClick(object sender, RoutedEventArgs e) => _secondEmptyAction?.Invoke();
}
