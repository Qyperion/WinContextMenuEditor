using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.News;

/// <summary>What the user did with this app to the items lately, as the history tells it: none of that is news, whichever copy of the app
/// did it. What another program made of it afterwards is.</summary>
internal sealed class OwnChanges
{
    private readonly Dictionary<string, OwnEffect> _effects = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="changes">The one that was made or undone last comes last.</param>
    public OwnChanges(IEnumerable<Change> changes, IRegistry registry, IMenuFiles files)
    {
        foreach (var (order, change) in changes.Index())
        {
            var writes = change.State is ChangeState.Undone ? change.Writes.Reversed : change.Writes;
            foreach (var (id, parts) in writes.SelectMany(write => NewsIds.Of(write).Select(item => (item.Id, item.IsWhole, Write: write))).GroupBy(part => part.Id, StringComparer.OrdinalIgnoreCase)
                .Select(item => (item.Key, item.ToList())))
            {
                ChangeWrite[] ofItem = [.. parts.Select(part => part.Write)];

                // When a single entry of a submenu is switched, the submenu itself stays what it was.
                ChangeWrite[] ofWhole = [.. parts.Where(part => part.IsWhole || part.Write is ValueWrite { Key.IsBlockedClasses: true }).Select(part => part.Write)];
                var before = _effects.GetValueOrDefault(id);
                var isThere = IsThereAfter(change, ofWhole);
                var turned = ofWhole.Length > 0 && IsOffAfter(change, ofWhole, isThere) is { } isOff
                    ? new OwnSwitch(isOff, Holds(ofWhole), order, change.Time) { PutsAside = ofWhole.Any(RestoredState.PutsAside), Hives = [.. ofWhole.OfType<RegistryWrite>().Select(write => write.Key.Hive).Distinct()] }
                    : before?.Switch;
                _effects[id] = new OwnEffect(Holds(ofItem), isThere ?? before?.IsThere, turned, change.Time);
            }

            // One that was cut short may have come to either end.
            bool Holds(ChangeWrite[] parts) => IsAsLeft(parts, registry, files) || (change.State is ChangeState.Started && IsAsLeft([.. parts.Reversed], registry, files));
        }
    }

    /// <param name="wasThere">False for an item nobody has seen before: what the user did to its class was not done to it, unless they brought it here
    /// themselves.</param>
    /// <returns>Null when this app did nothing to the item.</returns>
    public OwnEffect? On(string id, MenuItem item, bool wasThere)
    {
        var ofItem = _effects.GetValueOrDefault(NewsIds.OfWritesTo(item, id));
        var ofClass = (wasThere || ofItem is not null) && item is { CanBeBlocked: true, ClassOfCode: { } classId } ? _effects.GetValueOrDefault(NewsIds.OfClass(classId)) : null;
        if (ofClass is null)
            return ofItem;

        return new OwnEffect(ofItem is { Holds: true } || ofClass.Holds, ofItem?.IsThere, SwitchOf(ofItem?.Switch, ofClass.Switch, item), ofItem?.Time > ofClass.Time ? ofItem.Time : ofClass.Time);
    }

    /// <summary>Either of the two may turn the item off, and whichever did decides whether it is still so.</summary>
    private static OwnSwitch? SwitchOf(OwnSwitch? ofItem, OwnSwitch? ofClass, MenuItem item)
    {
        // That the class was let go says nothing of an item that is off for another reason.
        if (ofClass is { Holds: true, IsOff: false } && item.State is MenuItemState.Disabled)
            ofClass = null;

        // To turn an item on takes every mark away, that of its class too.
        if (ofItem is { IsOff: false } && ofClass is { IsOff: true } && ofItem.Order > ofClass.Order)
            ofClass = null;

        return (ofItem, ofClass) switch
        {
            ({ IsOff: true }, { IsOff: true }) => ofItem with { Holds = ofItem.Holds || ofClass.Holds },
            (_, { IsOff: true }) => ofClass,
            _ => ofItem ?? ofClass,
        };
    }

    /// <summary>True when the user deleted the item: it is not one that a program may put back unnoticed.</summary>
    public bool Deleted(string id) => _effects.GetValueOrDefault(id) is { IsThere: false };

    /// <summary>What is known of an item that is gone, with what the user did to it before it went.</summary>
    public SeenItem Left(SeenItem item) =>
        (_effects.GetValueOrDefault(item.Id)?.IsOff ?? (NewsIds.OfClassIn(item.Id) is { } ofClass ? _effects.GetValueOrDefault(ofClass)?.IsOff : null)) is { } isOff ? item with { IsOff = isOff, IsOffByUser = isOff ? true : null } : item;

    /// <summary>True when nobody has changed since what the writes left.</summary>
    private static bool IsAsLeft(IReadOnlyList<ChangeWrite> writes, IRegistry registry, IMenuFiles files)
    {
        // Each write is held against what the one after it found, so they are gone through from their end.
        var back = new WriteList(registry, files);
        try
        {
            foreach (var write in writes.Reverse())
            {
                if (!back.Holds(write))
                    return false;

                // What the item lay in may be gone with it.
                back.EnsurePlaceOf(write.Reversed);
                back.Add(write.Reversed);
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <param name="writes">Those to the keys or the files that make the item: it may have one in each hive.</param>
    /// <returns>Null when it was there before and stayed.</returns>
    private static bool? IsThereAfter(Change change, IReadOnlyCollection<ChangeWrite> writes)
    {
        var there = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var write in writes)
        {
            // A key of the user that is only there for a mark comes and goes, and the item stays.
            if (write is KeyWrite { Key.Hive: Hive.CurrentUser, Key: var key } made && UserMarks.AreAll(key, (made.After ?? made.Before)!))
                continue;
            if (write is KeyWrite or FileWrite)
                there[write.Place] = write is KeyWrite { After: not null } or FileWrite { After: not null };
        }

        // A copy takes nothing away. Where it only deletes a key, the item is still in the one beside it.
        if (!there.ContainsValue(true) && change is { Kind: ChangeKind.Restore, State: not ChangeState.Undone } && writes.Any(write => write is KeyWrite))
            return null;

        return there.Count == 0 ? null : there.ContainsValue(true);
    }

    /// <param name="writes">Those of the change to the item as a whole, in the order they were made last.</param>
    private static bool? IsOffAfter(Change change, IReadOnlyList<ChangeWrite> writes, bool? isThere) => change.Kind switch
    {
        ChangeKind.TurnOff or ChangeKind.TurnOffForAllUsers or ChangeKind.TurnOffAgain or ChangeKind.Block or ChangeKind.BlockForAllUsers => change.State is not ChangeState.Undone,
        ChangeKind.TurnOn => change.State is ChangeState.Undone,
        ChangeKind.Restore when isThere is not false => RestoredState.IsOffAfter(writes),
        // What Windows gives a new user comes back, whether the user had it turned off or not.
        _ when isThere is true && RestoredState.IsOffAfter(writes) is false && RestoredState.IsOffAfter(writes.Reversed) is not false => false,
        _ => null,
    };
}

/// <param name="Holds">True when the last change of the item, whatever it was about, is as this app has left it.</param>
/// <param name="IsThere">Whether it left the item there at all; null when it did not touch that.</param>
/// <param name="Switch">What last turned it on or off; null when nothing did.</param>
/// <param name="Time">When the last change of it was made first.</param>
internal sealed record OwnEffect(bool Holds, bool? IsThere, OwnSwitch? Switch, DateTimeOffset Time)
{
    /// <summary>Whether this app left the item turned off; null when it did not touch that.</summary>
    public bool? IsOff => Switch?.IsOff;
}

/// <summary>What turned an item on or off.</summary>
/// <param name="Holds">True when that is as this app has left it, whatever became of the rest of the item.</param>
/// <param name="Order">Of two the later one has the greater number.</param>
/// <param name="Time">When the change was made first.</param>
internal sealed record OwnSwitch(bool IsOff, bool Holds, int Order, DateTimeOffset Time)
{
    /// <summary>Whose keys it wrote to: what lies in the other hive is as it was.</summary>
    public IReadOnlyList<Hive> Hives { get; init; } = [];

    /// <summary>True when that moved a key to where Windows does not look.</summary>
    public bool PutsAside { get; init; }
}
