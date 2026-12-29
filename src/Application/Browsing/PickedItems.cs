using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Browsing;

/// <summary>The items the user has picked from a list, to do the same to all of them.</summary>
public sealed record PickedItems(IReadOnlyList<MenuItem> Items)
{
    public bool CanBeTurnedOff => Items.Any(item => item.State is not MenuItemState.Disabled);

    public bool CanBeTurnedOn => Items.Any(item => item.State is MenuItemState.Disabled);

    /// <inheritdoc cref="ItemFacts.CanBeTurnedOffForAll"/>
    public bool CanBeTurnedOffForAll => Items.Any(item => item.CanBeTurnedOffForAll);

    /// <inheritdoc cref="ItemFacts.CanBeShownOnlyWithShift"/>
    public bool CanBeShownOnlyWithShift => Items.Any(item => item.CanBeShownOnlyWithShift);

    /// <inheritdoc cref="ItemFacts.CanBeShownAlways"/>
    public bool CanBeShownAlways => Items.Any(item => item.CanBeShownAlways);

    /// <summary>True when that is so for one of them: the change names the others.</summary>
    public bool CanBeDeleted => Items.Any(item => item.CanBeDeleted);

    /// <summary>False for an item that nothing here can be done to.</summary>
    public static bool Allows(MenuItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return item.CanBeSwitched;
    }

    /// <summary>The places of the items that are wanted, those beside each other as one: a list takes them much faster than one by one.</summary>
    public static IEnumerable<(int First, int Count)> RangesOf(IReadOnlyList<bool> isWanted)
    {
        ArgumentNullException.ThrowIfNull(isWanted);

        for (var first = 0; first < isWanted.Count; first++)
        {
            var end = first;
            while (end < isWanted.Count && isWanted[end])
                end++;
            if (end > first)
                yield return (first, end - first);
            first = end;
        }
    }
}
