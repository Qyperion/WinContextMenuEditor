using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;

using WinContextMenuEditor.Domain;

using Windows.System;

using WinRT;

namespace WinContextMenuEditor.Desktop.Commands;

/// <summary>A submenu on the way to the one that is shown.</summary>
internal sealed record SubmenuStep(IReadOnlyList<CommandKey> Keys, string Name);

/// <summary>An entry of a submenu as a line of the list.</summary>
/// <param name="canMove">False when the order cannot be changed at all.</param>
/// <param name="isWhole">True for a command of its own in the modern menu, which may be in the classic menu too.</param>
internal sealed partial class EntryRow(SubmenuEntry entry, int index, int count, bool canMove, bool isListOfWindows, bool isWhole) : ObservableObject
{
    private const int LongestDescription = 200;
    private const double TurnedOffOpacity = 0.55;

    public SubmenuEntry Entry => entry;

    public int Index => index;

    public string Name => entry.Kind is SubmenuEntryKind.Separator ? UiText.Separator : entry.Name;

    /// <summary>What the history calls it.</summary>
    public string Subject => entry.Name;

    public string Description => entry.Kind switch
    {
        SubmenuEntryKind.Submenu => UiText.KindSubmenu,
        SubmenuEntryKind.Separator => "",
        _ when entry.Command is { } command => command.Length > LongestDescription ? $"{command[..LongestDescription]}…" : command,
        _ => UiText.CommandOfWindows,
    };

    public bool HasDescription => Description.Length > 0;

    public string FullName => HasDescription ? $"{Name}, {Description}" : Name;

    public string Glyph => entry.Kind switch
    {
        SubmenuEntryKind.Separator => "\uE738",
        SubmenuEntryKind.Submenu => "\uE8FD",
        _ => "\uE756",
    };

    public bool CanMoveUp => canMove && index > 0;

    public bool CanMoveDown => canMove && index < count - 1;

    public bool CanBeEdited => !isListOfWindows && entry.Kind is not SubmenuEntryKind.Separator;

    public bool IsOn => entry.IsOn;

    public double Opacity => entry.IsOn ? 1 : TurnedOffOpacity;

    /// <summary>In a list the entries are commands of Windows, which other menus have too.</summary>
    public bool CanBeSwitched => CanBeEdited;

    /// <summary>A command of its own is deleted where all of it is seen.</summary>
    public bool CanBeDeleted => !isWhole;

    public string MoveUpName => UiText.MoveUp(Name);

    public string MoveDownName => UiText.MoveDown(Name);

    public string EditName => UiText.EditTitle(Name);

    public string DeleteName => UiText.DeleteEntry(Name);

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
}

/// <summary>What is in a submenu, in the order of the menu. Everything done here is a change of its own and is made at once.</summary>
internal sealed partial class SubmenuPage
{
    private const double RoomForLabels = 620;
    private const int IconSize = 24;

    private CommandTools? _tools;
    private ICommandPages? _pages;
    private List<EntryRow> _rows = [];
    private bool _isShown;

    public SubmenuPage() => InitializeComponent();

    public event EventHandler? Closed;

    /// <summary>The submenus from the one at the top to the one shown.</summary>
    public IReadOnlyList<SubmenuStep> Path { get; private set; } = new List<SubmenuStep>();

    private IReadOnlyList<CommandKey> Keys => Path[^1].Keys;

    private bool IsModernMenuItself => Keys[0].Location == RegistryLocation.ModernMenu;

    public void Initialize(CommandTools tools, ICommandPages pages) => (_tools, _pages) = (tools, pages);

    /// <param name="path">See <see cref="Path"/>.</param>
    /// <returns>False when the submenu is gone.</returns>
    public async Task<bool> ShowAsync(IReadOnlyList<SubmenuStep> path)
    {
        (Path, _isShown) = (path, false);
        List.ItemsSource = _rows = [];
        return await RefreshAsync();
    }

    /// <summary>Reads the entries anew.</summary>
    /// <param name="selected">The place of the entry that gets the keyboard; null to leave it where it is.</param>
    /// <returns>False when the submenu is gone.</returns>
    public async Task<bool> RefreshAsync(int? selected = null)
    {
        if (_tools is not { } tools || Path.Count == 0)
            return false;

        // Only the classic menu has a limit.
        var (keys, top) = (Keys, Path[0].Keys.FirstOrDefault(key => !key.IsModern));
        Submenu? submenu;
        int count;
        try
        {
            (submenu, count) = await Task.Run(() => (tools.Reader.ReadSubmenu(keys[0]), top is null ? 0 : tools.Reader.CountEntries(top)));
        }
        catch (UnauthorizedAccessException)
        {
            (submenu, count) = (null, 0);
        }

        if (submenu is null)
            return false;

        TitleText.Text = string.Join(" › ", Path.Select(step => step.Name));
        LimitBar.IsOpen = count > CommandReader.MostEntries;
        LimitBar.Message = UiText.TooManyEntries(Path[0].Name, CommandReader.MostEntries, count);
        ListBar.IsOpen = submenu.IsList;
        HintText.Text = IsModernMenuItself ? UiText.ModernMenuItselfHint
            : keys.Any(key => key.IsModern) ? UiText.Sentences(UiText.SubmenuHint, UiText.SubmenuInModernMenuHint)
            : UiText.SubmenuHint;
        AddButton.Visibility = IsModernMenuItself ? Visibility.Collapsed : Visibility.Visible;
        foreach (var item in new[] { AddCommandItem, AddReadyMadeItem, AddSubmenuItem })
            item.Visibility = submenu.IsList ? Visibility.Collapsed : Visibility.Visible;

        // What was just added gets the choice, so the next one goes after it.
        var at = selected ?? (submenu.Entries.Count == _rows.Count + 1 && _isShown ? IndexOfNew(submenu.Entries) : List.SelectedIndex);
        _isShown = true;
        _rows = [.. submenu.Entries.Select((entry, index) => new EntryRow(entry, index, submenu.Entries.Count, submenu.CanBeArranged, submenu.IsList, IsModernMenuItself))];
        List.ItemsSource = _rows;
        EmptyState.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        LoadIcons();
        if (_rows.Count > 0 && at >= 0)
        {
            List.SelectedIndex = Math.Min(at, _rows.Count - 1);
            if (selected is not null)
                FocusOn(List.SelectedIndex);
        }

        return true;
    }

    /// <summary>Puts the keyboard on the entry that is chosen: the user has come from it, or has just added it.</summary>
    public void FocusChosen()
    {
        UpdateLayout();
        if (List.SelectedIndex >= 0)
            FocusOn(List.SelectedIndex);
        else
            BackButton.Focus(FocusState.Programmatic);
    }

    /// <summary>Chooses the entry of the submenu the user has come back from.</summary>
    public void Choose(SubmenuStep left) => List.SelectedIndex = _rows.FindIndex(row => EntryNamesAreSame(row.Entry.KeyName, left.Keys[0].Location.Name));

    [DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    private void FocusOn(int index)
    {
        List.ScrollIntoView(_rows[index]);
        List.UpdateLayout();
        if (List.ContainerFromIndex(index) is ListViewItem line)
            line.Focus(FocusState.Programmatic);
    }

    private int IndexOfNew(IReadOnlyList<SubmenuEntry> entries)
    {
        var known = _rows.Select(row => row.Entry.KeyName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return entries.Select((entry, index) => known.Contains(entry.KeyName) ? -1 : index).Max();
    }

    private void LoadIcons()
    {
        foreach (var row in _rows)
            _ = LoadIconAsync(row);
    }

    private async Task LoadIconAsync(EntryRow row)
    {
        if (row.Entry.Icon is { } source && _tools is not null)
            row.Icon = await _tools.Icons.LoadAsync(source, (int)Math.Round(IconSize * (XamlRoot?.RasterizationScale ?? 1)), ActualTheme is ElementTheme.Light);
    }

    /// <summary>After the chosen entry, or at the end.</summary>
    private SubmenuPlace PlaceForNew() => new(Keys, List.SelectedIndex >= 0 ? List.SelectedIndex + 1 : _rows.Count);

    private async Task MakeAsync(Func<CommandPlanner, ChangePlan> plan, int selected)
    {
        if (_tools is not null && await _tools.Changes.MakeAsync(planner => plan(planner.Commands)))
            await RefreshAsync(selected);
    }

    private Task MoveAsync(EntryRow row, int step)
    {
        var (keys, to) = (Keys, row.Index + step);
        return MakeAsync(planner => planner.MoveEntry(keys, row.Index, to, row.Entry.KeyName, row.Subject), to);
    }

    /// <remarks>The list is made anew also when nothing came of it, so that the switch shows what is.</remarks>
    private async Task SwitchAsync(EntryRow row, bool isOn)
    {
        if (_tools is not { } tools)
            return;

        var keys = Keys;
        if (WholeOf(row) is { } whole)
            await tools.Changes.SwitchAsync(whole, isOn);
        else
            await tools.Changes.MakeAsync(planner => planner.Commands.SwitchEntry(keys, row.Index, row.Entry.KeyName, row.Subject, isOn));
        if (await RefreshAsync() && row.Index < _rows.Count && SwitchOf(_rows[row.Index]) is { } button)
            button.Focus(FocusState.Programmatic);
    }

    private ToggleSwitch? SwitchOf(EntryRow row)
    {
        List.UpdateLayout();
        return List.ContainerFromItem(row) is { } line ? VisualTree.FindIn<ToggleSwitch>(line) : null;
    }

    private async Task EditAsync(EntryRow row)
    {
        List.SelectedIndex = row.Index;
        if (_tools is not null && _pages is not null)
            await _pages.OpenSettingsAsync(KeysOf(row), isInSubmenu: !IsModernMenuItself);
    }

    private IReadOnlyList<CommandKey> KeysOf(EntryRow row) => _tools is not { } tools ? new List<CommandKey>()
        : WholeOf(row) is { } whole ? CommandKey.Of(whole.Parts)
        : tools.Reader.KeysOf(Keys, row.Entry);

    /// <summary>What is changed here changes in the classic menu too.</summary>
    /// <returns>Null for an entry of a submenu.</returns>
    private OwnCommand? WholeOf(EntryRow row) =>
        IsModernMenuItself ? _tools?.Changes.Catalog?.OwnCommands.FirstOrDefault(own => EntryNamesAreSame(own.Key.Name, row.Entry.KeyName)) : null;

    private static bool EntryNamesAreSame(string one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

    [DynamicWindowsRuntimeCast(typeof(Button))]
    private static EntryRow? RowOf(object sender) => sender is Button { Tag: EntryRow row } ? row : null;

    private async void OnItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not EntryRow { CanBeEdited: true } row || _tools is null || _pages is null)
            return;

        if (row.Entry.Kind is SubmenuEntryKind.Submenu)
            _pages.OpenSubmenu(KeysOf(row), row.Name);
        else
            await EditAsync(row);
    }

    private async void OnMoveUpClick(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { } row)
            await MoveAsync(row, -1);
    }

    private async void OnMoveDownClick(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { } row)
            await MoveAsync(row, 1);
    }

    /// <summary>Alt with an arrow moves the entry. The list would take the arrow for itself before any accelerator.</summary>
    private async void OnListPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!e.KeyStatus.IsMenuKeyDown || e.Key is not (VirtualKey.Up or VirtualKey.Down) || List.SelectedItem is not EntryRow row)
            return;

        e.Handled = true;
        if (e.Key is VirtualKey.Up ? row.CanMoveUp : row.CanMoveDown)
            await MoveAsync(row, e.Key is VirtualKey.Up ? -1 : 1);
    }

    private async void OnEditClick(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { } row)
            await EditAsync(row);
    }

    /// <remarks>It also comes when the list fills a line with another entry: see the list of items.</remarks>
    [DynamicWindowsRuntimeCast(typeof(ToggleSwitch))]
    private async void OnToggled(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleSwitch { Tag: EntryRow row } button && button.IsOn != row.IsOn && Equals(SwitchOf(row), button))
            await SwitchAsync(row, button.IsOn);
    }

    private async void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is not { } row)
            return;

        var keys = Keys;
        await MakeAsync(planner => planner.DeleteEntry(keys, row.Index, row.Entry.KeyName, row.Subject), row.Index);
    }

    private void OnAddCommandClick(object sender, RoutedEventArgs e) => _pages?.OpenNew(isSubmenu: false, PlaceForNew());

    private void OnAddSubmenuClick(object sender, RoutedEventArgs e) => _pages?.OpenNew(isSubmenu: true, PlaceForNew());

    private void OnAddReadyMadeClick(object sender, RoutedEventArgs e) => _pages?.OpenReadyMade(PlaceForNew());

    private async void OnAddSeparatorClick(object sender, RoutedEventArgs e)
    {
        var place = PlaceForNew();
        await MakeAsync(planner => planner.AddEntry(place.Keys, new SeparatorDraft(), place.Index), place.Index);
    }

    private async void OnAddStoreCommandClick(object sender, RoutedEventArgs e)
    {
        if (_tools is not { } tools)
            return;

        var place = PlaceForNew();
        var commands = await Task.Run(tools.Reader.StoreCommands);
        // Several commands may have the same text, and only their names tell them apart.
        var choices = commands.Select(command => new Choice(command, command.Title, command.Description is { } description ? $"{command.Name} · {description}" : command.Name, command.Icon));
        var dialog = new ChoiceDialog(
            new ChoiceTexts(UiText.ChooseCommandOfWindows, UiText.CommandsOfWindowsHint, UiText.FilterCommands, UiText.CommandsOfWindows, UiText.Add), choices, tools.Icons);
        if (await tools.Changes.AskAsync(dialog) && dialog.Chosen is StoreCommand command)
            await MakeAsync(planner => planner.AddEntry(place.Keys, new StoreCommandDraft(command.Name, command.Title), place.Index), place.Index);
    }

    private async void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        if (_pages is not null)
            await _pages.OpenSettingsAsync(Keys, isInSubmenu: Path.Count > 1);
    }

    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args is { InRecycleQueue: false, Item: EntryRow row })
            AutomationProperties.SetName(args.ItemContainer, row.FullName);
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        foreach (var text in new[] { SettingsText, AddText })
            text.Visibility = e.NewSize.Width >= RoomForLabels ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args) => LoadIcons();

    private void OnBackClick(object sender, RoutedEventArgs e) => Closed?.Invoke(this, EventArgs.Empty);

    private void OnBackInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        Closed?.Invoke(this, EventArgs.Empty);
    }
}
