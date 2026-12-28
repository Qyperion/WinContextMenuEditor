using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

using WinContextMenuEditor.Application.Advice;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Desktop.Items;

using WinRT;

namespace WinContextMenuEditor.Desktop.Advice;

/// <summary>Known items that many people turn off, as far as they are in the menus of this computer, to be turned off with one press.</summary>
internal sealed partial class SuggestionsPage
{
    private const int IconSize = 24;

    /// <summary>What the user has ticked or not, whatever the page would do. It stays for as long as the window does.</summary>
    private readonly Dictionary<string, bool> _ticks = new(StringComparer.Ordinal);

    private ChangeActions? _changes;
    private IconImages? _icons;
    private Func<bool> _isAtWork = () => false;
    private MenuCatalog? _catalog;
    private MenuCatalog? _shown;
    private string? _wantedFocus;

    public SuggestionsPage() => InitializeComponent();

    /// <summary>The user wants to see the items a suggestion stands for.</summary>
    public event EventHandler<SuggestedEventArgs>? ItemsRequested;

    public event EventHandler? RefreshRequested;

    /// <summary>What was waited for is there now, and can take the keyboard.</summary>
    public event EventHandler? Shown;

    /// <summary>The bar at the bottom comes and goes, and notices must not lie over it.</summary>
    public event EventHandler? BottomChanged;

    /// <summary>The room the page takes at its bottom for its own.</summary>
    public double BottomHeight => Bottom.Visibility is Visibility.Visible ? Bottom.Height : 0;

    private IEnumerable<SuggestionRow> Rows => (Groups.ItemsSource as List<SuggestionRows> ?? []).SelectMany(group => group.Rows);

    private List<SuggestionRow> OffRows => OffList.ItemsSource as List<SuggestionRow> ?? [];

    /// <param name="isAtWork">True for a computer that belongs to a company. It is asked outside of the thread of the window.</param>
    public void Initialize(ChangeActions changes, IconImages icons, Func<bool> isAtWork) => (_changes, _icons, _isAtWork) = (changes, icons, isAtWork);

    /// <summary>The menus are read. What is listed stays meanwhile.</summary>
    public void ShowReading()
    {
        if (_shown is not null)
            WorkingBar.Visibility = Visibility.Visible;
        else if (EmptyState.Visibility is Visibility.Collapsed)
            Reading.Visibility = Visibility.Visible;
    }

    public void ShowCatalog(MenuCatalog catalog)
    {
        _catalog = catalog;
        if (Visibility is Visibility.Visible)
            _ = ShowAsync();
    }

    public void ShowFailure(string message)
    {
        (_catalog, _shown) = (null, null);
        WorkingBar.Visibility = Reading.Visibility = Visibility.Collapsed;
        Fill([]);
        Off.Visibility = Visibility.Collapsed;
        ShowEmpty("\uE783", UiText.ReadingFailed, message, canTryAgain: true);
    }

    /// <summary>Puts the keyboard back where the user left the page.</summary>
    public void ReturnTo(KnownItem known) => _wantedFocus = known.Id;

    /// <summary>Puts the keyboard on the page: on its button, or on the first line when nothing is ticked.</summary>
    public void FocusList()
    {
        if (!TurnOffButton.Focus(FocusState.Programmatic))
            FocusOn(id: null);
    }

    /// <summary>Shows what is known of the menus. That is done only while the page is seen.</summary>
    public async Task ShowAsync()
    {
        // The items of single file types come a moment after the others. What is listed until then may have been changed elsewhere.
        if (_catalog is not { ItemsOfTypes.Count: > 0 } catalog)
        {
            ShowReading();
            return;
        }

        if (!ReferenceEquals(catalog, _shown))
        {
            var suggestions = await Task.Run(() => Adviser.In(catalog, _isAtWork()));
            if (!ReferenceEquals(catalog, _catalog))
                return;

            _shown = catalog;
            Show(suggestions);
        }

        WorkingBar.Visibility = Visibility.Collapsed;
        if (_wantedFocus is { } id)
            FocusOn(id);
        _wantedFocus = null;
        Shown?.Invoke(this, EventArgs.Empty);
    }

    private void Show(IReadOnlyList<Suggestion> suggestions)
    {
        var (focused, isInBottom, isInOff) = (FocusedId(), VisualTree.HasFocusIn(Bottom), VisualTree.HasFocusIn(Off));
        var rows = suggestions.Select(suggestion => new SuggestionRow(suggestion)).ToList();
        var (on, off) = (rows.FindAll(row => row.Suggestion.IsOn), rows.FindAll(row => !row.Suggestion.IsOn));
        foreach (var row in on)
            row.IsTicked = _ticks.GetValueOrDefault(row.Suggestion.Known.Id, row.Suggestion.Known.Group is AdviceGroup.HardlyMissed);

        Reading.Visibility = Visibility.Collapsed;
        Fill(on);
        OffList.ItemsSource = off;
        OffTitle.Text = UiText.AlreadyOff(off.Count);
        AutomationProperties.SetName(Off, OffTitle.Text);
        Off.Visibility = off.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (on.Count > 0)
            EmptyState.Visibility = Visibility.Collapsed;
        else if (off.Count > 0)
            ShowEmpty("\uE73E", UiText.AllSuggestedOff, UiText.AllSuggestedOffHint);
        else
            ShowEmpty("\uE73E", UiText.NothingToSuggest, UiText.NothingToSuggestHint);
        LoadIcons();

        // What is said now stands at the top, whichever line was pressed last.
        if (on.Count == 0)
            Scroller.ChangeView(horizontalOffset: null, verticalOffset: 0, zoomFactor: null, disableAnimation: true);

        // The line with the keyboard is gone with the old list, or the bar is.
        if (focused is not null)
            FocusOn(focused);
        else if (isInBottom && on.Count > 0)
            TurnOffButton.Focus(FocusState.Programmatic);
        else if (isInBottom || isInOff)
            FocusOnOff();
    }

    private void Fill(List<SuggestionRow> on)
    {
        Groups.ItemsSource = on.GroupBy(row => row.Suggestion.Known.Group).OrderBy(group => group.Key).Select(group => new SuggestionRows(group.Key, [.. group])).ToList();
        Bottom.Visibility = on.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Scroller.Visibility = Visibility.Visible;
        ShowTicked();
        BottomChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ShowEmpty(string glyph, string title, string hint, bool canTryAgain = false)
    {
        (EmptyIcon.Glyph, EmptyTitle.Text, EmptyHint.Text) = (glyph, title, hint);
        AgainButton.Visibility = canTryAgain ? Visibility.Visible : Visibility.Collapsed;
        EmptyState.Visibility = Visibility.Visible;
    }

    private void ShowTicked()
    {
        var ticked = Rows.Count(row => row.IsTicked is true);
        TickedText.Text = UiText.PickedCount(ticked, Rows.Count());
        TurnOffButton.Content = ticked == 0 ? UiText.TurnOff : UiText.TurnOffMany(ticked);
        TurnOffButton.IsEnabled = ticked > 0;
    }

    [DynamicWindowsRuntimeCast(typeof(CheckBox))]
    private void OnTickClick(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { Tag: SuggestionRow row } box)
            Tick([row], box.IsChecked is true);
    }

    private void OnTickAllClick(object sender, RoutedEventArgs e) => TickGroup(sender, isTicked: true);

    private void OnTickNoneClick(object sender, RoutedEventArgs e) => TickGroup(sender, isTicked: false);

    [DynamicWindowsRuntimeCast(typeof(HyperlinkButton))]
    private void TickGroup(object sender, bool isTicked)
    {
        if (sender is HyperlinkButton { Tag: SuggestionRows group })
            Tick(group.Rows, isTicked);
    }

    private void Tick(List<SuggestionRow> rows, bool isTicked)
    {
        foreach (var row in rows)
            row.IsTicked = _ticks[row.Suggestion.Known.Id] = isTicked;
        ShowTicked();
    }

    private async void OnTurnOffClick(object sender, RoutedEventArgs e) => await SwitchAsync(Rows.Where(row => row.IsTicked is true).Select(row => row.Suggestion).ToList(), isOn: false);

    [DynamicWindowsRuntimeCast(typeof(Button))]
    private async void OnTurnOnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: SuggestionRow row })
            return;

        // Whoever wants it back does not want it ticked.
        _ticks[row.Suggestion.Known.Id] = false;
        await SwitchAsync(new[] { row.Suggestion }, isOn: true);
    }

    private Task SwitchAsync(IReadOnlyList<Suggestion> suggestions, bool isOn) =>
        _changes?.MakeAsync(planner => Adviser.Switch(planner, suggestions, isOn, known => UiText.Suggested(known.Id))) ?? Task.CompletedTask;

    [DynamicWindowsRuntimeCast(typeof(Button))]
    private void OnShowItemsClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: SuggestionRow row })
            ItemsRequested?.Invoke(this, new SuggestedEventArgs(row.Suggestion.Known));
    }

    private void OnAgainClick(object sender, RoutedEventArgs e) => RefreshRequested?.Invoke(this, EventArgs.Empty);

    [DynamicWindowsRuntimeCast(typeof(CheckBox))]
    private string? FocusedId() => XamlRoot is not null && FocusManager.GetFocusedElement(XamlRoot) is CheckBox { Tag: SuggestionRow row } ? row.Suggestion.Known.Id : null;

    /// <summary>Puts the keyboard on the line of the suggestion, which may be off by now, or on the first when it is there no longer.</summary>
    /// <param name="id">Null for whichever comes first.</param>
    private void FocusOn(string? id)
    {
        Scroller.UpdateLayout();
        var isOff = OffRows.Exists(row => row.Suggestion.Known.Id == id);
        var line = isOff ? FindLine(OffList, id) : FindLine(Groups, id) ?? FindLine(Groups, id: null);

        // The lines of what is off cannot take it while they are folded away.
        if (line?.Focus(FocusState.Programmatic) is not true)
            FocusOnOff();
    }

    private void FocusOnOff()
    {
        Off.UpdateLayout();
        Off.Focus(FocusState.Programmatic);
    }

    /// <summary>What takes the keyboard on a line: its box, or its button when it is off.</summary>
    /// <param name="id">Null for whichever comes first.</param>
    [DynamicWindowsRuntimeCast(typeof(CheckBox))]
    [DynamicWindowsRuntimeCast(typeof(Button))]
    private static Control? FindLine(DependencyObject element, string? id)
    {
        return element switch
        {
            CheckBox { Tag: SuggestionRow row } box when IsWanted(row) => box,
            Button { Tag: SuggestionRow row } button when IsWanted(row) => button,
            _ => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(element)).Select(index => FindLine(VisualTreeHelper.GetChild(element, index), id)).FirstOrDefault(found => found is not null),
        };

        bool IsWanted(SuggestionRow row) => id is null || row.Suggestion.Known.Id == id;
    }

    private void LoadIcons()
    {
        var size = (int)Math.Round(IconSize * (XamlRoot?.RasterizationScale ?? 1));
        foreach (var row in Rows.Concat(OffRows))
            _ = LoadIconAsync(row, size, ActualTheme is ElementTheme.Light);
    }

    private async Task LoadIconAsync(SuggestionRow row, int size, bool isOnLight)
    {
        if (row.Suggestion.Items.Select(item => item.Icon).FirstOrDefault(icon => icon is not null) is { } source && _icons is not null)
            row.Icon = await _icons.LoadAsync(source, size, isOnLight);
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args) => LoadIcons();
}
