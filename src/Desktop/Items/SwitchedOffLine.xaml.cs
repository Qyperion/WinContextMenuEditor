using Microsoft.UI.Xaml;

using System.Globalization;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>Says when this app has turned off the item that is open, or that it did not.</summary>
internal sealed partial class SwitchedOffLine
{
    private MenuItem? _item;
    private ChangeActions? _changes;
    private Change? _change;

    public SwitchedOffLine()
    {
        InitializeComponent();
        UndoButton.Content = UiText.Undo;
    }

    /// <summary>The button had the keyboard, and is gone.</summary>
    public event EventHandler? LostKeyboard;

    public async Task ShowAsync(MenuItem item, ChangeActions changes)
    {
        var isSame = _item?.IsSameAs(item) is true && _item.State == item.State;
        (_item, _changes) = (item, changes);
        if (!isSame)
            Hide();
        if (item.State is not MenuItemState.Disabled)
            return;

        await Task.Delay(SignatureLine.TimeToPassBy);
        if (_item != item)
            return;

        var history = await changes.SwitchHistoryAsync();
        var off = await Task.Run(() => history.Of(item));
        if (_item != item)
            return;

        if (off is null)
        {
            Hide();
            return;
        }

        // The change is undone as a whole: for one of many the switch above is there.
        var isOfSeveral = off.Change is { ItemCount: > 1 };
        _change = isOfSeveral ? null : off.Change;
        OffText.Text = off.Change?.Time.LocalDateTime.ToString("g", CultureInfo.CurrentCulture) is not { } time ? UiText.TurnedOffByOthers
            : isOfSeveral ? UiText.TurnedOffHereWithOthers(time) : UiText.TurnedOffHere(time);
        UndoButton.Visibility = _change is null ? Visibility.Collapsed : Visibility.Visible;
        Visibility = Visibility.Visible;
    }

    private void Hide()
    {
        var hadKeyboard = VisualTree.HasFocusIn(this);
        (_change, Visibility) = (null, Visibility.Collapsed);
        if (hadKeyboard)
            LostKeyboard?.Invoke(this, EventArgs.Empty);
    }

    private async void OnUndoClick(object sender, RoutedEventArgs e)
    {
        if (_change is { } change && _changes is { } changes)
            await changes.ReplayAsync(change);
    }
}
