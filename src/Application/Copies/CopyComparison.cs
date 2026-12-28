using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Copies;

/// <summary>What has become of an item since the copy was made.</summary>
public enum DifferenceKind
{
    /// <summary>It was on in the copy.</summary>
    TurnedOff,

    /// <summary>It was off in the copy.</summary>
    TurnedOn,
    Changed,
    Gone,

    /// <summary>It is gone, and so is the program it belongs to: put back, it would do nothing.</summary>
    NotHere,

    /// <summary>A switch of the menu that the user can arrange, which this app cannot move here: Windows does not have that menu, or takes its switches from
    /// nobody else.</summary>
    NoSuchSwitch,

    /// <summary>The copy does not have it.</summary>
    New,
}

/// <param name="Copied">Null for a new item.</param>
/// <param name="Item">The item as it would be, or as it is when it is new; null for what is no item, or none that can be read.</param>
/// <param name="Writes">What restoring it takes; for a new item nothing is said here.</param>
/// <param name="CanBeRestored">False when there is nothing to write, or it would be written where a copy may not write to. For a new item, that
/// it cannot be turned off.</param>
public sealed record CopyDifference(DifferenceKind Kind, CopiedItem? Copied, MenuItem? Item, IReadOnlyList<ChangeWrite> Writes, bool CanBeRestored)
{
    public string Id => Copied?.Id ?? $"New {Item?.Id}";

    /// <summary>What is called here what the copy is about, where <paramref name="Item"/> does not say it: it has the name from the copy, which may be from
    /// somebody who calls one thing by the name of another. Null when that is no other, and when there is no such thing here.</summary>
    public string? NameHere { get; init; }

    /// <summary>Where a copied item of the classic menu is, by the name that place has here; null for what is no such item.</summary>
    public MenuPlace? Place { get; init; }

    /// <summary>The items here of the class the copy is about, where that is all it has to do with them. Whatever the copy calls it, these change.</summary>
    public IReadOnlyList<MenuItem> OfClass { get; init; } = [];

    /// <summary>The submenus that have the item among their entries, for its key is not in them. Nothing else tells where it is shown.</summary>
    public IReadOnlyList<MenuItem> Submenus { get; init; } = [];

    public bool NeedsAdministrator => Writes.NeedAdministrator || (Kind is DifferenceKind.New && Item!.NeedsAdministrator);

    /// <summary>What may run that does not now: the user has to see it before they say yes.</summary>
    public IReadOnlyList<Started> Starts { get; init; } = [];
}

/// <param name="SameCount">The items that are as they were.</param>
/// <param name="Catalog">The menus as they are now.</param>
/// <param name="Moved">The items under Win+X as they are now, by the ids of those in the copy.</param>
public sealed record CopyComparison(MenuCopy Copy, IReadOnlyList<CopyDifference> Differences, int SameCount, MenuCatalog Catalog, IReadOnlyDictionary<string, WinXItem> Moved)
{
    /// <summary>The differences, those of one thing together: an app may have the same item for a hundred types of files. They differ in nothing but where it is
    /// shown, and may be written each on its own.</summary>
    public IReadOnlyList<IReadOnlyList<CopyDifference>> Things => [.. Differences.GroupBy(ThingOf).Select(thing => thing.ToList())];

    /// <summary>What is no item, or none that is known, is like nothing else.</summary>
    private static (DifferenceKind, bool, bool, string, string?, string?, string) ThingOf(CopyDifference difference) => difference.Item is { } item
        ? (difference.Kind, difference.CanBeRestored, difference.Writes.Count > 0, item.Name, difference.NameHere, item.Owner.Name ?? item.Owner.File,
            string.Join('\n', difference.Starts.Select(start => start.ToString()).Concat(difference.Submenus.Select(submenu => submenu.Id))))
        : (difference.Kind, difference.CanBeRestored, false, "", null, null, difference.Id);
}
