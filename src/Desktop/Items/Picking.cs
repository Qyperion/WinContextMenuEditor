using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Domain;

using Windows.System;
using Windows.UI.Core;

namespace WinContextMenuEditor.Desktop.Items;

/// <param name="movesKeyboard">True when the keyboard is to go to the list, since what it was on is done with.</param>
internal sealed class PickingSwitchedEventArgs(bool movesKeyboard) : EventArgs
{
    public bool MovesKeyboard => movesKeyboard;
}

/// <summary>Lets the user pick several items of the list and do the same to all of them. It is a state of the list that they ask for, or get
/// into with Ctrl or Shift held down: for those who only click, a click opens an item as ever.</summary>
internal sealed class Picking
{
    private readonly ListView _list;
    private readonly PickBar _bar;
    private readonly HashSet<string> _picked = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<ItemRow> _rows = [];
    private bool _isSetting;

    public Picking(ListView list, PickBar bar)
    {
        (_list, _bar) = (list, bar);
        bar.AllRequested += (_, _) => Pick(row => true);
        bar.NoneRequested += (_, _) => Pick(row => false);
        bar.EndRequested += (_, _) => End();
        bar.SaveRequested += async (_, _) =>
        {
            if (Save is { } save && await save(Picked))
                End();
        };
        bar.ActionRequested += async (_, e) =>
        {
            if (Change is { } change && await change(e.Kind, Picked))
                End();
        };
    }

    /// <summary>It began or came to its end: the list has to be filled anew, by <see cref="Take"/>.</summary>
    public event EventHandler<PickingSwitchedEventArgs>? Switched;

    /// <summary>Changes the picked items. It tells whether that was done.</summary>
    public Func<ChangeKind, IReadOnlyList<MenuItem>, Task<bool>>? Change { get; set; }

    /// <summary>Writes the picked commands of the user to a file. It tells whether that was done.</summary>
    public Func<IReadOnlyList<MenuItem>, Task<bool>>? Save { get; set; }

    public bool IsOn { get; private set; }

    /// <summary>Nothing is picked that the list does not show.</summary>
    private List<MenuItem> Picked => [.. _rows.Where(row => _picked.Contains(row.Item.Id)).Select(row => row.Item)];

    /// <summary>Begins when Ctrl or Shift is held down with a click, as in Explorer.</summary>
    /// <param name="open">The line whose details are open: it is picked as well, or the end of the range. Null when there is none.</param>
    /// <returns>False for a mere click.</returns>
    public bool TryStart(ItemRow clicked, ItemRow? open)
    {
        var isRange = IsKeyDown(VirtualKey.Shift);
        if (!isRange && !IsKeyDown(VirtualKey.Control))
            return false;

        var rows = _rows.ToList();
        var (from, to) = (open is null ? -1 : rows.IndexOf(open), rows.IndexOf(clicked));
        List<ItemRow> first = from < 0 || to < 0 ? [clicked] : isRange ? rows[Math.Min(from, to)..(Math.Max(from, to) + 1)] : [open!, clicked];

        // The list is not done with the click yet, and ends the app when its lines are gone by then.
        _list.DispatcherQueue.TryEnqueue(() => Start(first));
        return true;

        static bool IsKeyDown(VirtualKey key) => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
    }

    /// <param name="first">What is picked to begin with.</param>
    public void Start(params IEnumerable<ItemRow> first)
    {
        _picked.Clear();
        _picked.UnionWith(first.Select(row => row.Item.Id));
        Switch(isOn: true, movesKeyboard: true);
    }

    public void End() => End(movesKeyboard: true);

    /// <summary>Ends it for another page. Whoever goes there has the keyboard where they need it: they search, or go through the pages.</summary>
    public void Leave() => End(movesKeyboard: _bar.HasFocus);

    private void End(bool movesKeyboard)
    {
        _picked.Clear();
        if (IsOn)
            Switch(isOn: false, movesKeyboard);
    }

    /// <summary>Fills the list. What was picked stays so, as long as it is there.</summary>
    /// <param name="fill">Gives the list its new lines.</param>
    public void Take(IReadOnlyList<ItemRow> rows, Action fill)
    {
        _isSetting = true;
        fill();
        _isSetting = false;
        _rows = rows;
        if (!IsOn)
            return;

        _list.UpdateLayout();
        Pick(row => _picked.Contains(row.Item.Id));
    }

    /// <summary>Picks the lines of a group, or takes them back, and leaves the others as they are.</summary>
    public void Pick(IReadOnlyCollection<ItemRow> group, bool isPicked)
    {
        var ofGroup = group.ToHashSet();
        Pick(row => ofGroup.Contains(row) ? isPicked : _picked.Contains(row.Item.Id));
    }

    public void OnSelectionChanged(SelectionChangedEventArgs e)
    {
        if (!IsOn || _isSetting)
            return;

        // Ctrl+A and a range picked with Shift take in the lines as well that cannot be picked.
        if (e.AddedItems.OfType<ItemRow>().Any(row => !row.CanBePicked))
            Set(() => ForEach(row => !row.CanBePicked, _list.DeselectRange));
        ShowPicked();
    }

    private void Switch(bool isOn, bool movesKeyboard)
    {
        IsOn = isOn;
        Set(() => (_list.IsItemClickEnabled, _list.SelectionMode) = (!isOn, isOn ? ListViewSelectionMode.Multiple : ListViewSelectionMode.Single));
        _bar.Visibility = isOn ? Visibility.Visible : Visibility.Collapsed;
        Switched?.Invoke(this, new PickingSwitchedEventArgs(movesKeyboard));
    }

    private void Pick(Func<ItemRow, bool> isPicked)
    {
        Set(() =>
        {
            if (_rows.Count > 0)
                _list.DeselectRange(new ItemIndexRange(0, (uint)_rows.Count));
            ForEach(row => row.CanBePicked && isPicked(row), _list.SelectRange);
        });
        ShowPicked();
    }

    /// <summary>Changes the list without an answer to each of its events.</summary>
    private void Set(Action change)
    {
        _isSetting = true;
        change();
        _isSetting = false;
    }

    /// <summary>A list takes a range of lines much faster than one by one.</summary>
    private void ForEach(Func<ItemRow, bool> isWanted, Action<ItemIndexRange> action)
    {
        foreach (var (first, count) in PickedItems.RangesOf(_rows.Select(isWanted).ToList()).ToList())
            action(new ItemIndexRange(first, (uint)count));
    }

    private void ShowPicked()
    {
        _picked.Clear();
        foreach (var range in _list.SelectedRanges)
        {
            for (var index = Math.Max(range.FirstIndex, 0); index <= range.LastIndex && index < _rows.Count; index++)
                _picked.Add(_rows[index].Item.Id);
        }

        _bar.Show(new PickedItems(Picked), _rows.Count(row => row.CanBePicked));
    }
}
