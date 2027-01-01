using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Clicked;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Export;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Application.Settings;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Application.Updates;
using WinContextMenuEditor.Desktop.Advice;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Desktop.Commands;
using WinContextMenuEditor.Desktop.Copies;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Desktop.Looks;
using WinContextMenuEditor.Desktop.News;
using WinContextMenuEditor.Desktop.Removal;
using WinContextMenuEditor.Desktop.Settings;
using WinContextMenuEditor.Desktop.Special;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.Infrastructure.Windows.Watching;

using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.UI.ViewManagement;

using WinRT;

namespace WinContextMenuEditor.Desktop;

public sealed partial class MainWindow
{
    private const double RoomForTitle = 720;
    private const double SearchWidth = 420;

    // What the title bar needs beside the search: its buttons, those of Windows, and a place to drag the window by.
    private const double RoomBesideSearch = 330;

    // Below this the whole of what the search is for has no room in its box.
    private const double RoomForSearchHint = 260;

    private const double NarrowestPane = 240;

    // What the list of pages needs beside a name: its icon, and the edges.
    private const double RoomBesidePageName = 80;

    private const double NoticeMargin = 24;

    /// <summary>What WinUI calls the button that opens the list of pages.</summary>
    private const string PaneButton = "PART_PaneToggleButton";

    /// <summary>How long an extension or an app may take to tell what it adds to a menu.</summary>
    private static readonly TimeSpan TimeToAnswer = TimeSpan.FromSeconds(10);

    private readonly MenuCatalogReader _reader;
    private readonly UserPreferences _preferences;
    private readonly ChangeActions _changes;
    private readonly MenuPackageActions _package;
    private readonly UpdateActions _updates;
    private readonly NewsActions _news;
    private readonly IWatchIcon _icon;
    private readonly MenuWatch _watch;
    private WindowCalls _calls;
    private readonly NavigationViewItem _readyMadeItem = new() { Content = UiText.ReadyMadeCommands, Icon = new FontIcon { Glyph = "\uE90F" } };
    private readonly NavigationViewItem _speedItem = new() { Content = UiText.Speed, Icon = new FontIcon { Glyph = MeasureBar.MeasureGlyph } };
    private readonly NavigationViewItem _suggestionsItem = new() { Content = UiText.Suggestions, Icon = new FontIcon { Glyph = "\uEA80" } };
    private readonly NavigationViewItem _historyItem = new() { Content = UiText.History, Icon = new FontIcon { Glyph = "\uE81C" } };

    private readonly NavigationViewItem _newsItem = NavigationItem(new NewsPage([]), "\uEA8F");

    private readonly NavigationViewItem _copiesItem = new() { Content = UiText.Copies, Icon = new FontIcon { Glyph = "\uE74E" } };

    private readonly NavigationViewItem _typesItem = NavigationItem(new TypePage(new FileType(".txt")), "\uE8E9");

    private readonly NavigationViewItem _thingItem = NavigationItem(new ThingPage(Thing: null), "\uE8E5");
    private readonly ThingFinder _things;
    private readonly UISettings _windows = new();

    private ShownPage _page = new TargetPage(ClickTarget.Files);
    private CatalogScope _scope = new();
    private MenuKind? _firstMenu;
    private Task _reading = Task.CompletedTask;
    private bool _readsAgain;

    /// <summary>What is read by then has no controls to be shown in: to touch them ends the app with an error.</summary>
    private bool _isClosed;
    private UIElement _shown;
    private object? _selected;

    /// <summary>True from when a page is chosen in the list that lies over the others, which closes then, until the page has the keyboard.</summary>
    private bool _leavesPages;

    /// <summary>What had the keyboard last on the page that is shown, or on those of commands over it.</summary>
    private Control? _lastOnPage;

    internal MainWindow(AppParts parts, WindowCalls calls, UpdateCheck updates)
    {
        _calls = calls;
        _reader = parts.Reader;
        _preferences = new UserPreferences(parts.Settings, reason => Show(new Notice(InfoBarSeverity.Warning, UiText.SettingsNotSaved, ErrorWording.Of(reason))));

        InitializeComponent();
        _shown = Items;
        _things = new ThingFinder(new ClickedThings(parts.Files, parts.Shortcuts), AppWindow.Id);

        // Chinese and Japanese share signs that each draws in its own way. Unless it is told, the window goes by the language of Windows.
        (Title, Root.Language) = (UiText.AppName, UiText.Language);
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        WindowIcon.Set(AppWindow);
        WindowPlacing.Put(AppWindow, _preferences.Place);
        AppWindow.Closing += OnClosing;

        AddPages();
        ApplyTheme();
        _preferences.Changed += (_, _) => ApplyTheme();

        var (registry, files, menuFiles, shortcuts, shell) = (parts.Registry, parts.Files, parts.MenuFiles, parts.Shortcuts, parts.Shell);
        _changes = new ChangeActions(registry, menuFiles, shortcuts, parts.Types, parts.AppMenus, parts.Runner, parts.Log, () => parts.Helper.WillAsk, () => parts.Helper.IsProtected, shell, Root, Show, ShowChangedAsync);
        var images = new IconImages(new ModuleIcons());
        (_updates, _icon, _watch) = (new UpdateActions(updates, shell, Show), parts.Icon, parts.NewWatch());
        _package = new MenuPackageActions(parts.Package, _updates.Version, _changes, _preferences, shell, Show, ShowChangedAsync);
        Closed += OnClosed;
        _news = new NewsActions(parts.NewNews(), _changes, TimeProvider.System, Show, ShowNewsAsync);
        _news.Changed += OnNewsChanged;
        var copies = new CopyActions(registry, menuFiles, shortcuts, parts.Types, parts.Reader, parts.AppMenus, parts.AppIcons, _changes, _package, shell, AppWindow.Id, Show);
        var tools = new CommandTools(new CommandReader(registry, parts.Texts, files), new CommandRules(files, shortcuts), registry, files, shell, images, _changes, _package, parts.Apps, parts.AppIcons, parts.Terminals, copies,
            new ClassicCommands(registry, parts.Texts, files, parts.Types), parts.Samples, parts.Starter, AppWindow.Id);
        Commands.Initialize(tools);
        Commands.FileChosen += OnCommandFileChosen;
        ReadyMade.Initialize(tools, Commands);
        Items.Initialize(images, new ItemActions(shell, menuFiles, parts.Signatures, new RegistryExport(registry), AppWindow.Id, Show), _changes, Commands, new SpecialMenus(tools, parts.Types, menuFiles, shortcuts), _preferences);
        var looker = new Looker(parts.LookPrograms, parts.Samples, TimeToAnswer);
        Closed += (_, _) => looker.Dispose();
        Items.Initialize(new ListActions(parts.Reader, shell, AppWindow.Id, Show));
        InitializeAdvice(images, new SurveyedMenus(parts.Reader, looker));
        History.Initialize(_changes, parts.Log);
        Copies.Initialize(copies, images);
        Settings.Initialize(_preferences, _changes, _package, new IconActions(parts.Icon, shell, Show), _updates, new RemovalActions(parts.OwnData, parts.Uninstaller, _changes, _preferences, Show, ShowChangedAsync), RestartAsync);
        Navigation.SelectedItem = ItemOf(_page);
        WatchDrops();
    }

    private void InitializeAdvice(IconImages images, SurveyedMenus surveyed)
    {
        _changes.Elsewhere = new SameItemsFinder(_reader);
        Items.Watch(surveyed, Show);
        Suggestions.Initialize(_changes, images, () => WorkComputer.IsThis);
        Speed.Initialize(_changes, images, surveyed, Show);
    }

    /// <summary>Shows the window as the user has left it the last time.</summary>
    public void Open() => WindowPlacing.Show(this, _preferences.Place);

    /// <summary>Reads the menus for the first time.</summary>
    /// <param name="showsNews">True to begin with what is new in them.</param>
    public async Task StartAsync(bool showsNews)
    {
        _calls.Listen(OnCall);
        await ReadAsync();

        // Nothing had the keyboard so far. A frame around the first line would only be in the way of those who have a mouse.
        if (!_isClosed && FocusManager.GetFocusedElement(Root.XamlRoot) is null)
            FocusPage(FocusState.Pointer);

        // The user may have gone to another page by now, and that could not tell what is in the menus.
        await RenewPageAsync();
        await _news.ReloadAsync();
        if (showsNews)
            await ShowNewsAsync();
        var isTold = await _package.RenewAsync();
        await RepairIconAsync();

        // Of an x64 program on Windows for ARM64: the other way round Windows starts none. It can load only those extensions that Explorer cannot.
        if (AppParts.IsEmulated)
        {
            Show(new Notice(InfoBarSeverity.Warning, UiText.EditionForOtherProcessor, UiText.EditionForOtherProcessorHint, new ItemAction(UiText.OpenReleasePage, "", () =>
            {
                _updates.Open(OwnRepository.Downloads);
                return Task.CompletedTask;
            })));
            isTold = true;
        }

        // There is room for one notice, and that one does not come again.
        if (isTold)
            await NoticeIsReadAsync();

        // The icon looks by itself, and it may have to turn off what it finds.
        if (!_preferences.Current.IgnoresNewItems && !WatchIcon.IsThere)
            await _news.LookAsync();
        await TellOfLostClassicAsync();
        if (_preferences.Current.ChecksForUpdates)
        {
            // There is room for one notice, and the page of this one is under Settings as well.
            await NoticeIsReadAsync();
            await _updates.AskAtStartAsync();
        }
    }

    /// <summary>Says once that a right-click opens the modern menu though the user has had the classic one open first.</summary>
    private async Task TellOfLostClassicAsync()
    {
        if (_preferences.Current.HasToldOfLostClassic || !await IsClassicLostAsync())
            return;

        // The user may have settled it by the time there is room for it.
        await NoticeIsReadAsync();
        if (_isClosed || !await IsClassicLostAsync() || _isClosed || !_preferences.TellsLostClassic())
            return;

        Show(new Notice(InfoBarSeverity.Informational, UiText.ClassicMenuLost, UiText.ClassicMenuLostHint,
            new ItemAction(UiText.OpenClassicMenuFirst, "", () => _changes.OpenFirstAsync(MenuKind.Classic)),
            new ItemAction(UiText.KeepModernMenu, "", () => _changes.OpenFirstAsync(MenuKind.Modern))));

        async Task<bool> IsClassicLostAsync() => await _changes.FirstMenuAsync() is { IsClassicLost: true };
    }

    /// <summary>Waits until nothing is said any more, nor about to be.</summary>
    private async Task NoticeIsReadAsync()
    {
        await _changes.WhenDoneAsync();
        while (!_isClosed && NoticeBar.IsOpen)
        {
            await NoticeIsClosedAsync();

            // What takes the place of a notice closes it first, and so does each of its buttons, before there is anything to tell.
            await Task.Yield();
            await _changes.WhenDoneAsync();
        }
    }

    private Task NoticeIsClosedAsync()
    {
        var closed = new TaskCompletionSource();
        NoticeBar.Closed += OnClosed;
        return closed.Task;

        void OnClosed(InfoBar sender, InfoBarClosedEventArgs args)
        {
            NoticeBar.Closed -= OnClosed;
            closed.TrySetResult();
        }
    }

    /// <summary>Reads the menus anew. The window stays usable meanwhile.</summary>
    public Task ReadAsync()
    {
        // The reading that is under way may have passed by what has changed since.
        _readsAgain = true;
        return _reading.IsCompleted ? _reading = ReadUntilCurrentAsync() : _reading;
    }

    private async Task ReadUntilCurrentAsync()
    {
        Items.ShowReading();
        Suggestions.ShowReading();
        while (_readsAgain)
        {
            _readsAgain = false;
            try
            {
                var scope = _scope;
                var catalog = await Task.Run(() =>
                {
                    _watch.Begin();
                    return _reader.Read(scope);
                });
                _firstMenu = (await _changes.FirstMenuAsync())?.Menu;
                if (!_isClosed)
                    catalog = await InScopeAsync(catalog, scope);
                if (_isClosed)
                    return;
                while (!_readsAgain)
                {
                    var shown = _scope;
                    Show(catalog);

                    // What is shown may have asked for more at once, as a search does that finds a line of a single type of files.
                    if (_scope == shown)
                        break;

                    catalog = await InScopeAsync(catalog, shown);
                    if (_isClosed)
                        return;
                }
            }
            catch (Exception) when (_isClosed)
            {
                return;
            }
            catch (Exception exception)
            {
                // What the reader expects to go wrong is in the catalog. Anything else is told here: without a list the window has
                // nothing else to show, and ending it would tell nobody why.
                Items.ShowFailure(ErrorWording.Of(exception));
                Suggestions.ShowFailure(ErrorWording.Of(exception));
            }
        }
    }

    /// <summary>Makes the menus ready to be shown, together with what is new in them.</summary>
    /// <param name="scope">What the catalog was read with; null when that is not enough. The user may want to see something else by now.</param>
    private async Task<MenuCatalog> InScopeAsync(MenuCatalog catalog, CatalogScope? scope)
    {
        do
        {
            if (_scope != scope)
            {
                var wanted = scope = _scope;
                catalog = await Task.Run(() => _reader.With(catalog, wanted));
            }

            await _news.RenewAsync(catalog);
        }
        while (_scope != scope);

        return catalog;
    }

    private void Show(MenuCatalog catalog)
    {
        _changes.Catalog = catalog;
        Items.ShowCatalog(catalog, _firstMenu);
        Suggestions.ShowCatalog(catalog);
        Speed.ShowCatalog(catalog);
    }

    /// <summary>Reads what has to be read beside the common places. The rest stays as it is.</summary>
    private async Task ShowScopeAsync(CatalogScope scope)
    {
        if (_scope == scope)
            return;

        _scope = scope;
        if (_reading.IsCompleted && _changes.Catalog is { } catalog)
        {
            var shown = await InScopeAsync(catalog, scope: null);

            // Were the menus read anew meanwhile, this would bring back what they were before.
            if (_reading.IsCompleted && ReferenceEquals(_changes.Catalog, catalog))
                Show(shown);
        }

        // A reading that is under way brings it along.
        await _reading;
    }

    /// <summary>Shows what a change has made of the menus.</summary>
    private async Task ShowChangedAsync()
    {
        await ReadAsync();
        await RenewPageAsync();
    }

    /// <summary>Shows on the page what is so now. The lists of items are shown anew with every reading.</summary>
    private async Task RenewPageAsync()
    {
        if (_isClosed)
            return;

        await Commands.RefreshAsync();
        if (object.Equals(_shown, ReadyMade))
            await ReadyMade.RefreshAsync();
        if (object.Equals(_shown, History))
            await History.ShowAsync();
        if (object.Equals(_shown, Copies))
            await Copies.RefreshAsync();
        if (object.Equals(_shown, Settings))
            await Settings.ShowAsync();
    }

    private void AddPages()
    {
        Navigation.MenuItems.Add(_thingItem);
        foreach (var target in Enum.GetValues<ClickTarget>().Where(target => target is not ClickTarget.Dragging))
            Navigation.MenuItems.Add(NavigationItem(new TargetPage(target), GlyphOf(target)));

        Navigation.MenuItems.Add(new NavigationViewItemSeparator());
        Navigation.MenuItems.Add(_typesItem);
        Navigation.MenuItems.Add(NavigationItem(new TargetPage(ClickTarget.Dragging), GlyphOf(ClickTarget.Dragging)));
        Navigation.MenuItems.Add(NavigationItem(new NewFilesPage(), "\uE8F4"));
        Navigation.MenuItems.Add(NavigationItem(new SendToPage(), "\uE724"));
        Navigation.MenuItems.Add(NavigationItem(new OpenWithPage(), "\uE7AC"));
        Navigation.MenuItems.Add(NavigationItem(new WinXPage(), "\uE765"));
        Navigation.MenuItems.Add(new NavigationViewItemSeparator());
        Navigation.MenuItems.Add(NavigationItem(new OwnPage(), "\uE77B"));
        Navigation.MenuItems.Add(_readyMadeItem);
        Navigation.MenuItems.Add(new NavigationViewItemSeparator());
        Navigation.MenuItems.Add(NavigationItem(new AppsPage(), "\uE71D"));
        Navigation.MenuItems.Add(_suggestionsItem);
        Navigation.MenuItems.Add(_speedItem);
        Navigation.MenuItems.Add(NavigationItem(new LeftoversPage(), "\uEA99"));
        Navigation.MenuItems.Add(_newsItem);
        Navigation.MenuItems.Add(_historyItem);
        Navigation.MenuItems.Add(_copiesItem);
        FitPane();
        _windows.TextScaleFactorChanged += (_, _) => DispatcherQueue.TryEnqueue(FitPane);
    }

    /// <summary>The list of pages cuts a name off that is wider than it, and how wide the names are depends on the language and on the size of
    /// texts.</summary>
    private void FitPane() => Navigation.OpenPaneLength = Math.Max(NarrowestPane, RoomBesidePageName + Pages.Max(page =>
    {
        var name = new TextBlock { Text = page.Content.ToString() };
        name.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return name.DesiredSize.Width;
    }));

    private static NavigationViewItem NavigationItem(ShownPage page, string glyph) =>
        new() { Content = page.Title, Icon = new FontIcon { Glyph = glyph }, Tag = page };

    private static string GlyphOf(ClickTarget target) => target switch
    {
        ClickTarget.Files => "\uE8A5",
        ClickTarget.Folders => "\uE8B7",
        ClickTarget.FolderBackground => "\uE838",
        ClickTarget.Desktop => "\uE7F4",
        ClickTarget.Drives => "\uEDA2",
        ClickTarget.ThisPC => "\uE977",
        ClickTarget.RecycleBin => "\uE74D",
        ClickTarget.Libraries => "\uE8F1",
        ClickTarget.Dragging => "\uE7C2",
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, message: null),
    };

    private IEnumerable<NavigationViewItem> Pages
    {
        [DynamicWindowsRuntimeCast(typeof(NavigationViewItem))]
        get => Navigation.MenuItems.OfType<NavigationViewItem>();
    }

    private NavigationViewItem? ItemOf(ShownPage page) => Pages.FirstOrDefault(item => item.Tag is ShownPage shown && shown == page);

    private void ApplyTheme()
    {
        Root.RequestedTheme = _preferences.Current.Theme switch
        {
            AppTheme.Light => ElementTheme.Light,
            AppTheme.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        ApplyThemeToTitleBar();
    }

    /// <summary>The buttons of the window are drawn by Windows and do not know the theme of its content.</summary>
    private void ApplyThemeToTitleBar() =>
        AppWindow.TitleBar.PreferredTheme = Root.ActualTheme is ElementTheme.Dark ? TitleBarTheme.Dark : TitleBarTheme.Light;

    private void Show(Notice notice)
    {
        if (!DispatcherQueue.HasThreadAccess)
        {
            DispatcherQueue.TryEnqueue(() => Show(notice));
            return;
        }

        if (_isClosed)
            return;

        // Opened anew, the bar is read out again: what it says now is another thing.
        NoticeBar.IsOpen = false;
        NoticeBar.Severity = notice.Severity;
        NoticeBar.Title = notice.Title;
        NoticeBar.Message = notice.Message;
        var (link, isOnly) = (notice.Links.FirstOrDefault(), notice.Links.Count == 1);
        (NoticeButton.Content, NoticeButton.Tag) = (link?.Text, link);
        NoticeButton.Visibility = isOnly ? Visibility.Visible : Visibility.Collapsed;
        NoticeButtons.ItemsSource = isOnly ? null : notice.Links;
        NoticeButtons.Visibility = notice.Links.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        NoticeBar.IsOpen = true;
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var width = e.NewSize.Width;
        AppTitleBar.Title = width < RoomForTitle ? "" : UiText.AppName;

        // The smallest size of the window is that of the screen it was opened on: on another it may leave no room.
        SearchBox.Width = Math.Clamp(width - RoomBesideSearch, 0, SearchWidth);
        SearchBox.PlaceholderText = SearchBox.Width < RoomForSearchHint ? UiText.Search : UiText.SearchAllMenus;
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args) => ApplyThemeToTitleBar();

    private async void OnNavigationSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (Commands.IsOpen && !await LeaveCommandsAsync(args.SelectedItem))
            return;

        _selected = args.SelectedItem;
        await ShowSelectedAsync(args);
        OnPageShown(this, EventArgs.Empty);
    }

    /// <summary>Before it was read there may have been nothing on the page that could take the keyboard.</summary>
    private void OnPageShown(object? sender, EventArgs e) => FocusPageLater(FocusState.Programmatic);

    private void OnPageInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args) =>
        _leavesPages = sender is { IsPaneOpen: true, DisplayMode: not NavigationViewDisplayMode.Expanded };

    private async Task ShowSelectedAsync(NavigationViewSelectionChangedEventArgs args)
    {
        if (args.IsSettingsSelected)
        {
            ShowOnly(Settings);
            await Settings.ShowAsync();
        }
        else if (args.SelectedItemContainer == _readyMadeItem)
        {
            ShowOnly(ReadyMade);
            await ReadyMade.ShowAsync();
        }
        else if (args.SelectedItemContainer == _suggestionsItem)
        {
            ShowOnly(Suggestions);
            await Suggestions.ShowAsync();
            await ShowTypesAsync();
        }
        else if (args.SelectedItemContainer == _speedItem)
        {
            ShowOnly(Speed);
            await Speed.ShowAsync();
        }
        else if (args.SelectedItemContainer == _historyItem)
        {
            ShowOnly(History);
            await History.ShowAsync();
        }
        else if (args.SelectedItemContainer == _copiesItem)
        {
            ShowOnly(Copies);
            await Copies.RefreshAsync();
        }
        else if (args.SelectedItemContainer?.Tag is ShownPage page)
        {
            _page = page;
            Items.Show(page);
            ShowOnly(Items);
            if (page is NewsPage)
            {
                await LookAtNewsAsync();
                return;
            }

            // The next reading does without the types of files again.
            _scope = _scope with { HasAllTypes = false };
            if (page is TypePage { Type: var type })
                await ShowScopeAsync(_scope with { Type = type });
            else if (page is ThingPage { Thing: { } thing })
                await ShowScopeAsync(_scope with { Clicked = thing });
            else if (page.HasTypes)
                await ShowTypesAsync();
        }
    }

    /// <summary>What is in it is compared and restored like any other copy.</summary>
    private async void OnCommandFileChosen(object? sender, FileChosenEventArgs e)
    {
        Copies.Forget();
        Navigation.SelectedItem = _copiesItem;
        await Copies.OpenAsync(e.Path);
    }

    private async Task ShowTypesAsync()
    {
        // Once they are read they stay in the catalog until the menus are read anew.
        if (_reading.IsCompleted && _changes.Catalog?.ItemsOfTypes.Count > 0)
            _scope = _scope with { HasAllTypes = true };
        else
            await ShowScopeAsync(_scope with { HasAllTypes = true });
    }

    /// <summary>The entry on the left leads to the page as it was left, so that it is the one that is selected.</summary>
    private async void OnPageRequested(object? sender, PageRequestedEventArgs e)
    {
        if (ItemOf(_page) is { } item)
            item.Tag = e.Page;
        Items.Show(_page = e.Page);
        if (e.Page.HasTypes)
            await ShowTypesAsync();
        else
            _scope = _scope with { HasAllTypes = false };
    }

    /// <summary>The list of items has their details and their switches. Its page is about one suggestion, so it has no entry on the left.</summary>
    private void OnSuggestedItemsRequested(object? sender, SuggestedEventArgs e)
    {
        Navigation.SelectedItem = null;
        Items.Show(new SuggestedPage(e.Known));
        ShowOnly(Items);
        Items.FocusList();
    }

    private void OnBackToSuggestionsRequested(object? sender, SuggestedEventArgs e)
    {
        Suggestions.ReturnTo(e.Known);
        Navigation.SelectedItem = _suggestionsItem;
    }

    private async Task RepairIconAsync()
    {
        try
        {
            await Task.Run(_icon.Repair);
        }
        catch (IOException)
        {
            // Settings tells whether it is on.
        }
    }

    private void OnCall(WindowCall call) => _ = OnCallAsync(call);

    /// <summary>The icon in the notification area has something to say, or the user has started the app once more.</summary>
    private async Task OnCallAsync(WindowCall call)
    {
        if (call is WindowCall.MenusChanged)
        {
            // The other lists have it as well.
            _changes.Elsewhere?.Forget();
            await ReadAsync();
            await _news.ReloadAsync();
            return;
        }

        BringToFront();
        if (call is not WindowCall.ShowNews)
            return;

        await _news.ReloadAsync();
        await ShowNewsAsync();
    }

    [DynamicWindowsRuntimeCast(typeof(OverlappedPresenter))]
    private void BringToFront()
    {
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
            presenter.Restore();
        AppWindow.Show();

        // While it asks for a file, that window is the one that answers.
        SetForegroundWindow(GetLastActivePopup(Win32Interop.GetWindowFromWindowId(AppWindow.Id)));
    }

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetLastActivePopup(nint window);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    private bool IsShowingNews => _page is NewsPage && object.Equals(_shown, Items) && !Commands.IsOpen && object.Equals(Navigation.SelectedItem, _newsItem);

    private Task ShowNewsAsync()
    {
        Navigation.SelectedItem = _newsItem;
        return Task.CompletedTask;
    }

    /// <summary>The user sees the list now. What is new may be in the menus of file types, which are read only for those who ask.</summary>
    private async Task LookAtNewsAsync()
    {
        if (IsAnyMissing())
            await ShowScopeAsync(_scope with { HasAllTypes = true });

        // Or it has come after the menus were read.
        if (IsShowingNews && IsAnyMissing())
            await ReadAsync();

        // Whoever has gone to another page by now has not seen it.
        if (IsShowingNews)
            await _news.LookedAsync();

        bool IsAnyMissing() => _changes.Catalog is { } catalog && MenuNews.ById(catalog) is var items && _news.Entries.Any(entry => !items.ContainsKey(entry.Id));
    }

    private async void OnNewsChanged(object? sender, EventArgs e)
    {
        if (_isClosed)
            return;

        var page = new NewsPage(_news.Entries);
        var isShown = IsShowingNews;
        var isNew = _newsItem.Tag is NewsPage { News: var before } && !before.Select(entry => (entry.Id, entry.Found)).SequenceEqual(_news.Entries.Select(entry => (entry.Id, entry.Found)));
        _newsItem.Tag = page;
        if (_page is NewsPage)
            _page = page; // also while a search covers it
        _newsItem.InfoBadge = _news.Count > 0 ? new InfoBadge { Value = _news.Count } : null;
        AutomationProperties.SetName(_newsItem, _news.Count > 0 ? UiText.NewsCount(_news.Count) : UiText.News);
        if (!isShown)
            return;

        if (!isNew)
        {
            Items.Renew(page);
            return;
        }

        Items.Show(page);
        await LookAtNewsAsync();
    }

    private async void OnThingRequested(object? sender, ThingRequestedEventArgs e)
    {
        if (await _things.PickAsync(e.IsFolder) is { } path)
            await ShowThingAsync(path, e.IsFolder);
    }

    /// <summary>Shows the menu of a file, a folder or a drive.</summary>
    /// <param name="isFolder">Null when nobody knows.</param>
    /// <returns>False when there is nothing at the path; the user was told.</returns>
    internal async Task<bool> ShowThingAsync(string path, bool? isFolder = null)
    {
        LookingBar.Visibility = Visibility.Visible;
        var thing = await _things.LookAsync(path, isFolder);
        LookingBar.Visibility = Visibility.Collapsed;
        if (thing is null)
        {
            Show(new Notice(InfoBarSeverity.Warning, UiText.NothingAt, path));
            return false;
        }

        _thingItem.Tag = new ThingPage(thing);
        if (object.Equals(_shown, Items) && !Commands.IsOpen && Items.SearchesThing)
        {
            await ShowScopeAsync(_scope with { Clicked = thing });
            await Items.SearchThingAsync(thing);
        }
        else if (object.Equals(Navigation.SelectedItem, _thingItem))
        {
            Items.Show(_page = new ThingPage(thing));
            await ShowScopeAsync(_scope with { Clicked = thing });
        }
        else
        {
            Navigation.SelectedItem = _thingItem;
        }

        return true;
    }

    private void OnThingMenuRequested(object? sender, EventArgs e) => Navigation.SelectedItem = _thingItem;

    /// <summary>Has whatever is dropped on the window shown, on whichever page.</summary>
    private void WatchDrops() => FileDrops.Watch(
        Win32Interop.GetWindowFromWindowId(AppWindow.Id),
        ShowDropCover,
        // The program it came from waits for the end of the call.
        paths => DispatcherQueue.TryEnqueue(() => _ = ShowDroppedAsync(paths)));

    private void ShowDropCover(bool isShown) => DropCover.Visibility = isShown ? Visibility.Visible : Visibility.Collapsed;

    // Where WinUI takes what is dropped before the window gets it, these events come instead.
    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems))
            return;

        e.AcceptedOperation = DataPackageOperation.Link;
        e.DragUIOverride.Caption = UiText.DropCaption;
        ShowDropCover(isShown: true);
    }

    private void OnDragLeave(object sender, DragEventArgs e) => ShowDropCover(isShown: false);

    private async void OnDrop(object sender, DragEventArgs e)
    {
        ShowDropCover(isShown: false);
        var items = await e.DataView.GetStorageItemsAsync();
        await ShowDroppedAsync(items.Select(item => item.Path).Where(path => path.Length > 0).ToList());
    }

    private async Task ShowDroppedAsync(IReadOnlyList<string> paths)
    {
        if (paths is not [var first, ..])
        {
            Show(new Notice(InfoBarSeverity.Informational, UiText.NothingDropped, UiText.NothingDroppedHint));
            return;
        }

        if (await ShowThingAsync(first) && paths.Count > 1)
            Show(new Notice(InfoBarSeverity.Informational, UiText.FirstOfSeveral(Path.GetFileName(first)), UiText.FirstOfSeveralHint));
    }

    private async void OnTypeRequested(object? sender, TypeRequestedEventArgs e)
    {
        _typesItem.Tag = _page = new TypePage(e.Type);
        Items.Show(_page);
        await ShowScopeAsync(_scope with { Type = e.Type });
    }

    private async void OnTypesRequested(object? sender, EventArgs e) => await ShowScopeAsync(_scope with { HasAllTypes = true });

    /// <summary>A form with something in it is not left without a question.</summary>
    /// <param name="wanted">Where the user wants to go.</param>
    /// <returns>False when the window stays where it is.</returns>
    private async Task<bool> LeaveCommandsAsync(object? wanted)
    {
        if (wanted == _selected)
            return false;

        if (!await Commands.MayCloseAsync())
        {
            Navigation.SelectedItem = _selected;
            return false;
        }

        Commands.CloseAll();
        return true;
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        _isClosed = true;
        _preferences.Leave(WindowPlacing.Of(AppWindow));
        _calls.Dispose();
        Settings.Close();
        Items.Close();
        Speed.Close();
    }

    /// <summary>The user may come back from the settings of Windows, where some of the switches are too: links of this app lead there. Or they have
    /// installed something meanwhile.</summary>
    private async void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState is WindowActivationState.Deactivated)
            return;

        var isChanged = _watch.HasChanged && _changes is { IsBusy: false, IsAsking: false };
        if (isChanged)
            _changes.Elsewhere?.Forget();
        if (_reading.IsCompleted && (isChanged || await _changes.IsArrangedAnewAsync()) && !_isClosed)
            await ReadAsync();
        if (object.Equals(_shown, Settings) && !_isClosed)
            await Settings.ShowAsync();
    }

    private async void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!Commands.HasUnsaved && !_changes.IsBusy)
            return;

        // The event does not wait for an answer, so the window stays, and is closed anew after it.
        args.Cancel = true;
        if (_changes.IsAsking || !await Commands.MayCloseAsync())
            return;

        // What waits looks as if it was done already, and of what is under way only a part is.
        Commands.CloseAll();
        await _changes.EndAsync();
        Close();
    }

    /// <returns>False when the window goes on after all; the user was told why, or did not want to leave a form.</returns>
    private async Task<bool> RestartAsync()
    {
        // The new window reads the menus at once, and shows them as it finds them: there must be no half of a change among them.
        await _changes.EndAsync();

        // By now the user may be in the middle of a command.
        if (!await Commands.MayCloseAsync() || !TryStartAnew())
        {
            _changes.GoOn();
            return false;
        }

        Commands.CloseAll();
        Close();
        return true;
    }

    private bool TryStartAnew()
    {
        // The new window opens in the place of this one, and would only bring this one to the front if it found it.
        _preferences.Leave(WindowPlacing.Of(AppWindow));
        _calls.Dispose();
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false });
            return true;
        }
        catch (Win32Exception exception)
        {
            _calls = WindowCalls.Again();
            _calls.Listen(OnCall);
            Show(ItemActions.Failure(exception));
            return false;
        }
    }

    private void ShowOnly(UIElement shown)
    {
        (_shown, _lastOnPage) = (shown, null);
        ShowPage();
        if (Navigation.SelectedItem is not null)
            SearchBox.Text = "";
    }

    /// <summary>The pages of commands lie over the others.</summary>
    private void ShowPage()
    {
        foreach (var page in new UIElement[] { Items, Suggestions, Speed, ReadyMade, History, Copies, Settings })
            page.Visibility = page == _shown && !Commands.IsOpen ? Visibility.Visible : Visibility.Collapsed;
        SearchBox.IsEnabled = !Commands.IsOpen;
        PlaceNotice();
    }

    /// <summary>The bar must not lie over the buttons at the bottom of a page.</summary>
    private void PlaceNotice()
    {
        var taken = Commands.IsFormOpen ? CommandForm.ButtonsHeight : object.Equals(_shown, Copies) ? Copies.BottomHeight : object.Equals(_shown, Suggestions) ? Suggestions.BottomHeight : object.Equals(_shown, Speed) ? Speed.BottomHeight : object.Equals(_shown, Items) ? Items.BottomHeight : 0;
        NoticeBar.Margin = new Thickness(NoticeMargin, NoticeMargin, NoticeMargin, NoticeMargin + taken);
    }

    private void OnBottomChanged(object? sender, EventArgs e) => PlaceNotice();

    [DynamicWindowsRuntimeCast(typeof(NavigationViewItem))]
    private void OnCommandsPageChanged(object? sender, EventArgs e)
    {
        ShowPage();

        // The buttons of a form are where the bar would be, and what it says is about the page before.
        if (Commands.IsFormOpen)
            NoticeBar.IsOpen = false;

        // Whoever goes to another page may be on their way through the list of pages. If that closes, the keyboard goes to the page then.
        if (!Commands.IsOpen && FocusManager.GetFocusedElement(Root.XamlRoot) is not NavigationViewItem)
            FocusPage();
    }

    /// <summary>What had the keyboard is gone, or the window has just opened. WinUI gives the keyboard to the first button of the window then, far
    /// from where the user was, and that one tells its name beside it.</summary>
    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private void OnGettingFocus(UIElement sender, GettingFocusEventArgs args)
    {
        if (args is { Direction: FocusNavigationDirection.None, FocusState: not FocusState.Pointer, NewFocusedElement: FrameworkElement { Name: PaneButton } }
            && (_changes.IsAsking || IsLeft(args.OldFocusedElement)) && args.TryCancel())
        {
            // That of the keyboard brings what has it into sight, and frames it.
            var state = args.InputDevice is FocusInputDeviceKind.Keyboard ? FocusState.Programmatic : FocusState.Pointer;
            FocusPageLater(state);
        }
    }

    [DynamicWindowsRuntimeCast(typeof(Control))]
    private void OnGotFocus(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is Control control && VisualTree.HasFocusIn(Commands.IsOpen ? Commands : _shown))
            (_lastOnPage, _leavesPages) = (control, false);
    }

    /// <summary>True for what is gone, and for the list of pages and its button once they have served their turn. Whoever closes the list without a choice goes back to the
    /// button.</summary>
    [DynamicWindowsRuntimeCast(typeof(NavigationViewItem))]
    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private bool IsLeft(DependencyObject? element) => !VisualTree.IsThere(element) || (element is NavigationViewItem or FrameworkElement { Name: PaneButton } && _leavesPages);

    /// <summary>What is about to close, such as a dialog, has to be gone first.</summary>
    private void FocusPageLater(FocusState state) => DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => FocusPageIfLost(state));

    [DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    private void FocusPageIfLost(FocusState state)
    {
        // While the menus are read for the first time there is nothing on the page.
        if (_isClosed || _changes is { IsAsking: true } or { Catalog: null } || !IsLeft(FocusManager.GetFocusedElement(Root.XamlRoot) as DependencyObject))
            return;

        if (!VisualTree.IsThere(_lastOnPage) || _lastOnPage?.Focus(state) is not true)
            FocusPage(state);
    }

    /// <summary>Puts the keyboard where the user goes on on the page that is shown.</summary>
    [DynamicWindowsRuntimeCast(typeof(Control))]
    private void FocusPage(FocusState state = FocusState.Programmatic)
    {
        if (Commands.IsOpen)
            FocusFirst(Commands);
        else if (object.Equals(_shown, Items))
            Items.FocusList(state, Commands.Made);
        else if (object.Equals(_shown, Suggestions))
            Suggestions.FocusList();
        else if (!object.Equals(_shown, ReadyMade) || !ReadyMade.FocusPressed())
            FocusFirst(_shown);

        void FocusFirst(UIElement page) => (FocusManager.FindFirstFocusableElement(page) as Control)?.Focus(state);
    }

    private void OnSearchTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (SearchQuery.Parse(sender.Text) is { } query)
        {
            Navigation.SelectedItem = null;
            Items.Show(new SearchPage(query));
            ShowOnly(Items);
        }
        else if (Navigation.SelectedItem is null)
        {
            // The next reading does without the types of files again.
            _scope = _scope with { HasAllTypes = false };
            Navigation.SelectedItem = ItemOf(_page);
        }
    }

    private void OnClearSearchRequested(object? sender, EventArgs e)
    {
        SearchBox.Text = "";
        SearchBox.Focus(FocusState.Programmatic);
    }

    private void OnFindInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        SearchBox.Focus(FocusState.Keyboard);
    }

    private async void OnRefreshInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await RefreshAsync();
    }

    private async void OnRefreshRequested(object? sender, EventArgs e) => await RefreshAsync();

    private async Task RefreshAsync()
    {
        Items.ForgetLooks();
        _changes.Elsewhere?.Forget();

        // What is at the path may be something else by now, or answer at last.
        if (_page is ThingPage { Thing: { } thing } && object.Equals(Navigation.SelectedItem, _thingItem))
            await ShowThingAsync(thing.Path, thing.Kind is ClickedKind.Folder or ClickedKind.Drive);
        await ReadAsync();
    }

    private void OnPaneToggleRequested(TitleBar sender, object args)
    {
        _leavesPages = false;
        Navigation.IsPaneOpen = !Navigation.IsPaneOpen;
    }

    [DynamicWindowsRuntimeCast(typeof(HyperlinkButton))]
    private async void OnNoticeButtonClick(object sender, RoutedEventArgs e)
    {
        NoticeBar.IsOpen = false;
        if (sender is HyperlinkButton { Tag: ItemAction action })
            await action.Run();
    }
}
