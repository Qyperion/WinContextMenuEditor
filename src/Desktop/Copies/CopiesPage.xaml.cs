using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Desktop.Commands;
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

    /// <summary>With all that is different, whichever menus the user has chosen.</summary>
    private CopyComparison? _whole;
    private CopyComparison? _comparison;

    /// <summary>The menus that the commands of a partial copy are to go to; null until the user has chosen them.</summary>
    private CommandMenus? _menus;

    /// <summary>The ids of the picked differences. The list does not have them all: a line may stand for many.</summary>
    private HashSet<string> _picked = new(StringComparer.Ordinal);
    private List<CopyRow> _rows = [];
    private bool _isBusy;
    private Task _working = Task.CompletedTask;
    private bool _isSetting;

    public CopiesPage()
    {
        InitializeComponent();
        DeveloperLink.Content = UiText.OpenDeveloperSettings;
    }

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
        // As the page is shown, it compares anew with what was open before.
        while (_isBusy)
            await _working;
        if (_actions is not { } actions)
            return;

        OpenedCopy? opened = null;
        await WorkAsync(UiText.ComparingMenus, async () => opened = await actions.OpenAsync(path));
        if (opened is null)
        {
            FocusOpen();
            return;
        }

        _menus = null;
        await CompareAsync(opened, picked: null);
    }

    /// <summary>The button that was pressed was out of use meanwhile, and lost the keyboard.</summary>
    private void FocusOpen() => (_comparison is null ? OpenButton : OtherButton).Focus(FocusState.Programmatic);

    /// <param name="picked">What was picked so far; null when the copy was just opened.</param>
    [DynamicWindowsRuntimeCast(typeof(Control))]
    private async Task CompareAsync(OpenedCopy opened, HashSet<string>? picked)
    {
        CopyComparison? comparison = null;
        await WorkAsync(UiText.ComparingMenus, async () =>
        {
            comparison = _actions is null ? null : await _actions.CompareAsync(opened);
            if (opened.Copy.IsPartial && _actions is not null)
                await _actions.Package.ReadAsync();
        });
        if (comparison is null)
        {
            FocusOpen();
            return;
        }

        (_opened, _whole) = (opened, comparison);
        CopyName.Text = CopyWording.Of(opened.Copy);
        CopyDetails.Text = CopyWording.DetailsOf(comparison);
        ForeignBar.IsOpen = !opened.IsOwn;

        // Nothing of somebody else's is picked for the user, and nothing that would do nothing.
        Show(comparison, difference => picked?.Contains(difference.Id) ?? (opened.IsOwn && difference.Kind is not (DifferenceKind.New or DifferenceKind.NotHere)));
        (_rows.Count > 0 ? List : (Control)OtherButton).Focus(FocusState.Programmatic);
    }

    /// <summary>Lists what is different in the menus that the user has chosen.</summary>
    /// <param name="isPicked">Asked only of what can be restored.</param>
    private void Show(CopyComparison whole, Func<CopyDifference, bool> isPicked)
    {
        var menus = _menus ?? _actions?.Package.UsualMenus ?? CommandMenus.Classic;
        var comparison = _comparison = whole.For(menus);
        ShowMenus(whole, menus);
        _picked = [.. comparison.Differences.Where(difference => difference.CanBeRestored && isPicked(difference)).Select(difference => difference.Id)];
        _rows = [.. comparison.Things.Select(thing => new CopyRow(thing))];
        // The lines of before lose their marks as they go.
        Set(() => Groups.Source = _rows.GroupBy(row => row.Thing[0].Kind).OrderBy(group => group.Key).Select(group => new CopyGroup(group.Key, whole.Copy.IsPartial, group.OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase))).ToList());
        LoadIcons();
        ShowState();
        List.UpdateLayout();
        ShowPicked();
    }

    /// <summary>Lets the user choose the menus for commands from a file, and says why they cannot go to the modern one.</summary>
    private void ShowMenus(CopyComparison whole, CommandMenus menus)
    {
        MenusPart.Visibility = VisibleIf(whole.Copy.IsPartial);
        Set(() => MenusBox.SelectedIndex = Array.IndexOf(ReadyMadePage.Choices, menus));
        var package = _actions?.Package;
        MenusHint.Text = package is { CanBeRegistered: false } ? package.StateText : "";
        MenusHint.Visibility = VisibleIf(MenusHint.Text.Length > 0);
        DeveloperLink.Visibility = VisibleIf(package is { State: MenuPackageState.NeedsDeveloperMode });

        // Once the commands are in one menu the file may be opened again for the other.
        var missing = whole.For(CommandMenus.Both & ~menus).Things.Count(thing => thing[0].CanBeRestored);
        (AllSameText.Visibility, OtherMenuText.Visibility) = (VisibleIf(missing == 0), VisibleIf(missing > 0));
        OtherMenuText.Text = UiText.AllInChosenMenu(missing);
    }

    private async void OnMenusChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSetting || _actions is not { } actions || ReadyMadePage.Choices.ElementAtOrDefault(MenusBox.SelectedIndex) is not (not CommandMenus.None and var chosen))
            return;

        // The user may have come back from the settings of Windows.
        await actions.Package.ReadAsync();
        if (_whole is not { } whole)
            return;

        // Who has picked a command for one menu wants it in the other as well.
        var commands = _comparison?.Differences.Where(difference => _picked.Contains(difference.Id)).Select(difference => difference.Command).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
        var picked = _picked;
        _menus = chosen;
        Show(whole, difference => picked.Contains(difference.Id) || (difference.Command is { } command && commands.Contains(command)));
    }

    private void OnDeveloperClick(object sender, RoutedEventArgs e) => _actions?.Package.OpenDeveloperSettings();

    private async void OnRestoreClick(object sender, RoutedEventArgs e)
    {
        // The change has the comparison made anew.
        if (_actions is not null && _comparison is { } comparison && comparison.Differences.Where(difference => _picked.Contains(difference.Id)).ToList() is [_, ..] picked)
            await _actions.RestoreAsync(comparison, picked);
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Forget();
        OpenButton.Focus(FocusState.Programmatic);
    }

    /// <summary>Closes the copy that is open. Before another takes its place this spares comparing it once more as the page is shown.</summary>
    public void Forget()
    {
        (_opened, _whole, _comparison, _rows) = (null, null, null, []);
        Groups.Source = null;
        ShowState();
    }

    /// <summary>Shows that the page is at work for as long as the action takes.</summary>
    private async Task WorkAsync(string text, Func<Task> action)
    {
        var done = new TaskCompletionSource();
        (_isBusy, _working) = (true, done.Task);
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
            done.SetResult();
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
        List.Visibility = VisibleIf(isOpen && !_isBusy);
        EmptyState.Visibility = VisibleIf(_rows.Count == 0);
        Bottom.Visibility = VisibleIf(isOpen && !_isBusy && _rows.Exists(row => row.CanBePicked));
        BottomChanged?.Invoke(this, EventArgs.Empty);
    }

    private static Visibility VisibleIf(bool isVisible) => isVisible ? Visibility.Visible : Visibility.Collapsed;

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
