using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.News;

/// <summary>Tells of an item that is off whether this app has turned it off, as far as the history knows.</summary>
public sealed class SwitchHistory
{
    private readonly IReadOnlyList<Change> _changes;
    private readonly OwnChanges _own;

    private SwitchHistory(IReadOnlyList<Change> changes, IRegistry registry, IMenuFiles files) => (_changes, _own) = (changes, new OwnChanges(changes, registry, files));

    /// <summary>Reads all of the history, and holds it against what is there now.</summary>
    public static SwitchHistory Read(IChangeLog log, IRegistry registry, IMenuFiles files)
    {
        ArgumentNullException.ThrowIfNull(log);

        return new SwitchHistory(log.ReadSavedSince(DateTimeOffset.MinValue), registry, files);
    }

    /// <returns>Null when there is nothing to tell: the item is on, Windows itself leaves it out, or this app had a part in it that cannot be told for certain.</returns>
    public SwitchedOff? Of(MenuItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (item.State is not MenuItemState.Disabled || item is SwitchedCommand)
            return null;

        // The parts of a command of the user are switched together, and the last of these changes left them as they are.
        IReadOnlyList<MenuItem> parts = item is OwnCommand own ? own.Parts : [item];
        var last = parts.Select(part => NewsIds.Of(part) is { } id ? _own.On(id, part, wasThere: true)?.Switch : null).OfType<OwnSwitch>().MaxBy(change => change.Order);

        // When something else has turned it off since, this app is not the one to ask.
        if (last is null or { IsOff: false })
            return new SwitchedOff(Change: null);

        // An undone change that turned it on has left it off, but was made at another time than that.
        return last.Holds && _changes[last.Order] is { State: ChangeState.Done } change ? new SwitchedOff(change) { IsOfSeveral = change.ItemCount > 1 || HasOthers(change, parts) } : null;
    }

    /// <summary>A suggestion and an app count as one thing, and may have turned off many items.</summary>
    private static bool HasOthers(Change change, IReadOnlyList<MenuItem> parts)
    {
        var own = parts.Select(part => NewsIds.Of(part) is { } id ? NewsIds.OfWritesTo(part, id) : null).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return change.Writes.SelectMany(NewsIds.Of).Any(written => written.IsWhole && !own.Contains(written.Id));
    }
}

/// <param name="Change">What turned it off; null when this app did not.</param>
public sealed record SwitchedOff(Change? Change)
{
    /// <summary>True when the change was about other items too, which would all come back with this one.</summary>
    public bool IsOfSeveral { get; init; }
}
