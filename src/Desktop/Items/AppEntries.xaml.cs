using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Domain;

using WinRT;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>What the app of an extension lets the user choose of its entries. Not there for any other item.</summary>
internal sealed partial class AppEntries
{
    private ChangeActions? _changes;
    private MenuItem? _item;
    private AppMenuState? _state;

    public AppEntries() => InitializeComponent();

    /// <summary>All of it is gone, and the keyboard was on it.</summary>
    public event EventHandler? LostKeyboard;

    private string Title => _state is null ? "" : UiText.EntriesOf(_state.Menu.App);

    private string Hint => _state is null ? "" : UiText.EntriesHint(_state.Menu.App, _state.Menu.Place);

    private List<EntryRow> Rows { get; set; } = [];

    public void Show(MenuItem item, ChangeActions changes)
    {
        (_item, _changes, _state) = (item, changes, changes.EntriesOf(item));
        var (before, focused) = (Rows, FocusedSwitch());
        Rows = EntryRow.Renew(before, _state is null ? [] : [.. RowsOf(_state)]);
        Visibility = _state is null ? Visibility.Collapsed : Visibility.Visible;
        Bindings.Update();
        ShowCount();
        if (focused is not null && Rows != before)
            ReturnFocus(focused);
    }

    private static IEnumerable<EntryRow> RowsOf(AppMenuState state)
    {
        if (state is { IsInSubmenu: { } isInSubmenu, Menu: { Submenu: { } submenu, App: var app } })
        {
            var hint = UiText.EntriesSubmenuHint(submenu.Name, app);
            yield return new EntryRow(submenu, UiText.EntriesInSubmenu, state.Menu.NeedsSubmenuInModernMenu ? UiText.Sentences(hint, UiText.EntriesOneCommand(app)) : hint, isInSubmenu, isEnabled: true);
        }

        foreach (var (entry, isOn) in state.Entries)
            yield return new EntryRow(entry, entry.Name, hint: "", isOn, isEnabled: !state.HasSingleCommand);
    }

    private void ShowCount()
    {
        var entries = _state?.Entries ?? [];
        CountText.Text = UiText.EntriesCount(entries.Count(entry => entry.IsOn), entries.Count);
        CountText.Visibility = _state?.HasCount is true ? Visibility.Visible : Visibility.Collapsed;
    }

    [DynamicWindowsRuntimeCast(typeof(ToggleSwitch))]
    private AppSwitch? FocusedSwitch() => XamlRoot is not null && FocusManager.GetFocusedElement(XamlRoot) is ToggleSwitch { Tag: EntryRow row } ? row.Option : null;

    /// <summary>The switch with the keyboard is gone with the old rows: its place is taken by the same one among the new, if it is there.</summary>
    private void ReturnFocus(AppSwitch option)
    {
        List.UpdateLayout();
        if (Rows.Find(row => row.Option == option) is { } row && List.ContainerFromItem(row) is { } line && VisualTree.FindIn<ToggleSwitch>(line) is { } button)
            button.Focus(FocusState.Programmatic);
        else if (Rows.Count > 0)
            Section.Focus(FocusState.Programmatic);
        else
            LostKeyboard?.Invoke(this, EventArgs.Empty);
    }

    [DynamicWindowsRuntimeCast(typeof(ToggleSwitch))]
    private async void OnToggled(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleSwitch { Tag: EntryRow row } button || button.IsOn == row.IsOn || _state is not { Menu: var menu } || _changes is not { } changes)
            return;

        // Until it is done the switch stays where the user has put it.
        row.IsOn = button.IsOn;
        await changes.SwitchEntryAsync(menu, row.Option, row.IsOn);

        // By now the details of another item may be here, or the same ones made anew.
        if (_item is not null)
            Show(_item, changes);
    }
}
