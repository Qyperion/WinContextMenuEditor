using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Infrastructure.Windows.Copies;

using WinRT;

namespace WinContextMenuEditor.Desktop.Copies;

/// <summary>Makes a copy of the menus, tells how they differ from one, and restores what the user picks.</summary>
internal sealed partial class CopiesPage
{
    private const int IconSize = 24;

    private CopyActions? _actions;
    private IconImages? _icons;
    private OpenedCopy? _opened;
    private CopyComparison? _comparison;

    /// <summary>The ids of the picked differences. The list does not have them all: a line may stand for many.</summary>
    private HashSet<string> _picked = new(StringComparer.Ordinal);
    private List<CopyRow> _rows = [];
    private bool _isBusy;
    private bool _isSetting;

    public CopiesPage() => InitializeComponent();

    /// <summary>The bar at the bottom comes and goes, and notices must not lie over it.</summary>
    public event EventHandler? BottomChanged;

    /// <summary>The room the page takes at its bottom for its own.</summary>
    public double BottomHeight => Bottom.Visibility is Visibility.Visible ? Bottom.Height : 0;

    public void Initialize(CopyActions actions, IconImages icons) => (_actions, _icons) = (actions, icons);

    /// <summary>Compares with the open copy again, once the menus may be different.</summary>
    public async Task RefreshAsync()
    {
        if (_opened is { } opened && !_isBusy)
            await CompareAsync(opened, _picked);
    }

    private async void OnMakeClick(object sender, RoutedEventArgs e)
    {
        if (_actions is not { } actions || await actions.PickNewAsync() is not { } path)
            return;

        await WorkAsync(UiText.ReadingMenus, () => actions.MakeAsync(path));
        MakeButton.Focus(FocusState.Programmatic);
    }

    private async void OnOpenClick(object sender, RoutedEventArgs e)
    {
        if (_actions is { } actions && await actions.PickAsync() is { } path)
            await OpenAsync(path);
    }

    /// <summary>Compares with a file the user has chosen.</summary>
    public async Task OpenAsync(string path)
    {
        if (_actions is not { } actions || _isBusy)
            return;

        OpenedCopy? opened = null;
        await WorkAsync(UiText.ComparingMenus, async () => opened = await actions.OpenAsync(path));
        if (opened is not null)
            await CompareAsync(opened, picked: null);
        else
            FocusOpen();
    }

    /// <summary>The button that was pressed was out of use meanwhile, and lost the keyboard.</summary>
    private void FocusOpen() => (_comparison is null ? OpenButton : OtherButton).Focus(FocusState.Programmatic);

    /// <param name="picked">What was picked so far; null when the copy was just opened.</param>
    [DynamicWindowsRuntimeCast(typeof(Control))]
    private async Task CompareAsync(OpenedCopy opened, HashSet<string>? picked)
    {
        CopyComparison? comparison = null;
        await WorkAsync(UiText.ComparingMenus, async () => comparison = _actions is null ? null : await _actions.CompareAsync(opened));
        if (comparison is null)
        {
            FocusOpen();
            return;
        }

        (_opened, _comparison) = (opened, comparison);

        // Nothing of somebody else's is picked for the user, and nothing that would do nothing.
        _picked = [.. comparison.Differences.Where(difference => difference.CanBeRestored && (picked?.Contains(difference.Id) ?? (opened.IsOwn && difference.Kind is not (DifferenceKind.New or DifferenceKind.NotHere)))).Select(difference => difference.Id)];
        _rows = [.. comparison.Things.Select(thing => new CopyRow(thing))];
        // The lines of before lose their marks as they go.
        Set(() => Groups.Source = _rows.GroupBy(row => row.Thing[0].Kind).OrderBy(group => group.Key).Select(group => new CopyGroup(group.Key, opened.Copy.IsPartial, group.OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase))).ToList());
        CopyName.Text = CopyWording.Of(opened.Copy);
        CopyDetails.Text = CopyWording.DetailsOf(comparison);
        ForeignBar.IsOpen = !opened.IsOwn;
        LoadIcons();
        ShowState();
        List.UpdateLayout();
        ShowPicked();
        (_rows.Count > 0 ? List : (Control)OtherButton).Focus(FocusState.Programmatic);
    }

    private async void OnRestoreClick(object sender, RoutedEventArgs e)
    {
        // The change has the comparison made anew.
        if (_actions is not null && _comparison is { } comparison && comparison.Differences.Where(difference => _picked.Contains(difference.Id)).ToList() is [_, ..] picked)
            await _actions.RestoreAsync(comparison, picked);
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        (_opened, _comparison, _rows) = (null, null, []);
        Groups.Source = null;
        ShowState();
        OpenButton.Focus(FocusState.Programmatic);
    }

    /// <summary>Shows that the page is at work for as long as the action takes.</summary>
    private async Task WorkAsync(string text, Func<Task> action)
    {
        _isBusy = true;
        WorkingText.Text = text;
        ShowState();
        try
        {
            await action();
        }
        finally
        {
            _isBusy = false;
            ShowState();
        }
    }

    private void ShowState()
    {
        var isOpen = _comparison is not null;
        foreach (var button in new[] { MakeButton, OpenButton, OtherButton, CloseButton })
            button.IsEnabled = !_isBusy;
        Start.Visibility = VisibleIf(!isOpen);
        Opened.Visibility = VisibleIf(isOpen);
        Working.Visibility = VisibleIf(_isBusy);
        List.Visibility = VisibleIf(isOpen && !_isBusy && _rows.Count > 0);
        EmptyState.Visibility = VisibleIf(isOpen && !_isBusy && _rows.Count == 0);
        Bottom.Visibility = VisibleIf(isOpen && !_isBusy && _rows.Exists(row => row.CanBePicked));
        BottomChanged?.Invoke(this, EventArgs.Empty);

        static Visibility VisibleIf(bool isVisible) => isVisible ? Visibility.Visible : Visibility.Collapsed;
    }

    private void LoadIcons()
    {
        var size = (int)Math.Round(IconSize * (XamlRoot?.RasterizationScale ?? 1));
        foreach (var row in _rows)
            _ = LoadIconAsync(row, size, ActualTheme is ElementTheme.Light);
    }

    private async Task LoadIconAsync(CopyRow row, int size, bool isOnLight)
    {
        if (row.Thing.Select(difference => difference.Item?.Icon).FirstOrDefault(icon => icon is not null) is { } source && _icons is not null)
            row.Icon = await _icons.LoadAsync(source, size, isOnLight);
    }

    /// <summary>Marks each line of which all is picked.</summary>
    private void ShowPicked()
    {
        var marked = List.SelectedItems.OfType<CopyRow>().ToHashSet();
        Set(() =>
        {
            foreach (var row in (Groups.Source as List<CopyGroup> ?? []).SelectMany(group => group))
            {
                row.PickedCount = row.Thing.Count(difference => _picked.Contains(difference.Id));
                if (row.HasParts && List.ContainerFromItem(row) is { } line)
                    AutomationProperties.SetName(line, row.FullName);
                if (row.PickedCount == row.Thing.Count && !marked.Contains(row))
                    List.SelectedItems.Add(row);
                else if (row.PickedCount < row.Thing.Count && marked.Contains(row))
                    List.SelectedItems.Remove(row);
            }
        });
        PickedText.Text = UiText.PickedCount(_picked.Count, _rows.Where(row => row.CanBePicked).Sum(row => row.Thing.Count));
        RestoreButton.IsEnabled = _picked.Count > 0;
    }

    /// <summary>Changes the list without an answer to its events.</summary>
    private void Set(Action change)
    {
        _isSetting = true;
        change();
        _isSetting = false;
    }

    private void Pick(IEnumerable<CopyDifference> differences, bool isPicked)
    {
        var ids = differences.Where(difference => difference.CanBeRestored).Select(difference => difference.Id);
        if (isPicked)
            _picked.UnionWith(ids);
        else
            _picked.ExceptWith(ids);
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSetting)
            return;

        // Ctrl+A marks the lines as well that cannot be picked. They lose the mark again.
        Pick(e.RemovedItems.OfType<CopyRow>().SelectMany(row => row.Thing), isPicked: false);
        Pick(e.AddedItems.OfType<CopyRow>().SelectMany(row => row.Thing), isPicked: true);
        ShowPicked();
    }

    /// <summary>Lists what a line stands for below it, or no longer.</summary>
    [DynamicWindowsRuntimeCast(typeof(Button))]
    private void OnOpenLineClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: CopyRow row } || (Groups.Source as List<CopyGroup>)?.Find(group => group.Contains(row)) is not { } group)
            return;

        row.IsOpen = !row.IsOpen;
        Set(group.ShowLines);
        ShowPicked();
    }

    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.InRecycleQueue || args.Item is not CopyRow row)
            return;

        // What stands for several can be opened all the same.
        args.ItemContainer.IsEnabled = row.CanBePicked || row.HasParts;
        AutomationProperties.SetName(args.ItemContainer, row.FullName);
        AutomationProperties.SetAutomationId(args.ItemContainer, row.Id);
    }

    private void OnPickAllClick(object sender, RoutedEventArgs e) => PickGroup(sender, isPicked: true);

    private void OnPickNoneClick(object sender, RoutedEventArgs e) => PickGroup(sender, isPicked: false);

    [DynamicWindowsRuntimeCast(typeof(HyperlinkButton))]
    private void PickGroup(object sender, bool isPicked)
    {
        if (sender is not HyperlinkButton { Tag: CopyGroup group })
            return;

        Pick(group.All, isPicked);
        ShowPicked();
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args) => LoadIcons();
}
