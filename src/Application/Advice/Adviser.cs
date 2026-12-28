using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Advice;

/// <summary>A known item as it is in the menus of this computer.</summary>
/// <param name="Items">All that it is there and that can be changed: in each of the menus, for each of the places. At least one.</param>
public sealed record Suggestion(KnownItem Known, IReadOnlyList<MenuItem> Items)
{
    /// <summary>What it is there as well, but this app does not change.</summary>
    public IReadOnlyList<MenuItem> Locked { get; init; } = [];

    /// <summary>What is in the menus even after the others are turned off.</summary>
    public IReadOnlyList<MenuItem> Staying => [.. Locked.Where(item => item.State is not MenuItemState.Disabled)];

    /// <summary>True as long as one of the items is in a menu.</summary>
    public bool IsOn => Items.Any(item => item.State is not MenuItemState.Disabled);

    /// <summary>True when to switch it writes something that applies to all users.</summary>
    public bool NeedsAdministrator => Items.Any(item => item.State is MenuItemState.Disabled != IsOn && item.NeedsAdministrator);
}

/// <summary>Finds the known items in the menus.</summary>
public static class Adviser
{
    /// <param name="catalog">With the items of all types of files: several are in the menus of these alone.</param>
    /// <param name="isAtWork">True for a computer that belongs to a company.</param>
    /// <returns>Those that are on and can be turned off, and those that are off already.</returns>
    public static IReadOnlyList<Suggestion> In(MenuCatalog catalog, bool isAtWork)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var items = ItemsOf(catalog).ToList();

        // What is off is listed in any case: there has to be a way to turn it on again.
        return [.. KnownItems.All.Select(known => Find(items, known)).Where(found => found.Items.Count > 0 && (!found.IsOn || IsDue(found.Known)))];

        bool IsDue(KnownItem known) =>
            !(known.IsForWork && isAtWork) && (known.OnlyBeside.Count == 0 || items.Exists(item => item.State is not MenuItemState.Disabled && known.OnlyBeside.Any(sign => sign.Fits(item))));
    }

    /// <summary>All that the known item stands for in the menus, with what this app does not change.</summary>
    public static IReadOnlyList<MenuItem> ItemsOf(MenuCatalog catalog, KnownItem known)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(known);

        return [.. ItemsOf(catalog).Where(known.Fits)];
    }

    /// <summary>Without those that are in no menu: Windows shows the item of a package in their place, and to turn them off changes nothing.</summary>
    private static IEnumerable<MenuItem> ItemsOf(MenuCatalog catalog) => catalog.AllItems.Where(item => item is not NewFileItem { IsTakenByPackage: true });

    /// <summary>Turns all that the suggestions stand for on or off, as a single change.</summary>
    /// <param name="nameOf">What the user reads of a known item: that is what they are asked about, and what the history keeps.</param>
    public static ChangePlan Switch(ChangePlanner planner, IReadOnlyList<Suggestion> suggestions, bool isOn, Func<KnownItem, string> nameOf)
    {
        ArgumentNullException.ThrowIfNull(planner);
        ArgumentNullException.ThrowIfNull(suggestions);
        ArgumentNullException.ThrowIfNull(nameOf);

        var plan = planner.ForSeveral(isOn ? ChangeKind.TurnOn : ChangeKind.TurnOff, [.. suggestions.SelectMany(AllOf)]);
        var alongside = plan.LeftOut.Concat(plan.AlsoAffected).SelectMany(item => KnownItems.All.Where(known => known.Fits(item)), (item, known) => (Item: item, Known: known));
        var names = suggestions.SelectMany(AllOf, (suggestion, item) => (Item: item, suggestion.Known)).Concat(alongside)
            .DistinctBy(entry => entry.Item.Id, StringComparer.OrdinalIgnoreCase).ToDictionary(entry => entry.Item.Id, entry => nameOf(entry.Known), StringComparer.OrdinalIgnoreCase);
        var changed = plan.Items.Select(item => item.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var switched = suggestions.Where(suggestion => suggestion.Items.Any(item => changed.Contains(item.Id))).ToList();
        return plan with
        {
            Names = names,
            Subject = switched is [var only] ? nameOf(only.Known) : "",
            ItemCount = switched.Count,
            KnownItems = [.. switched.Select(suggestion => suggestion.Known.Id)],
        };

        // The planner tells what stays as it is.
        static IEnumerable<MenuItem> AllOf(Suggestion suggestion) => suggestion.Items.Concat(suggestion.Locked);
    }

    private static Suggestion Find(IReadOnlyList<MenuItem> items, KnownItem known)
    {
        var found = items.Where(known.Fits).ToLookup(item => item.CanBeSwitched);
        return new Suggestion(known, [.. found[true]]) { Locked = [.. found[false]] };
    }
}
