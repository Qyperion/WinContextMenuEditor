using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Clicked;

/// <summary>A key Windows looks into for the thing.</summary>
/// <param name="Role">Why, when it is one of the type; null when it is there for all things of this sort.</param>
public sealed record ClickedPlace(MenuPlace Place, TypeKeyRole? Role);

/// <param name="From">The first of the places it is registered for.</param>
/// <param name="CoveredBy">The command of the same name that Windows shows in its place; null when there is none.</param>
public sealed record ClickedItem(MenuItem Item, ClickedPlace From, MenuItem? CoveredBy = null);

/// <summary>Everything in the menus of a single thing.</summary>
/// <param name="Places">In the order of the menu.</param>
/// <param name="Items">In the order of their places. What decides in its own code whether it is shown is among them.</param>
/// <param name="OfTarget">What Windows adds for the target of a shortcut and is not among the items already.</param>
public sealed record ClickedMenu(ClickedThing Thing, IReadOnlyList<ClickedPlace> Places, IReadOnlyList<ClickedItem> Items, IReadOnlyList<ClickedItem> OfTarget, IReadOnlyList<ReadProblem> Gaps)
{
    public IEnumerable<MenuItem> AllItems => Items.Concat(OfTarget).Select(entry => entry.Item);
}
