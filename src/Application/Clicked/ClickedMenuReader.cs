using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Clicked;

/// <summary>Puts the menu of a single thing together from what was read of all things of its sort and of its type.</summary>
/// <param name="common">The items that belong to no type.</param>
internal sealed class ClickedMenuReader(IRegistry registry, FileTypeReader types, IReadOnlyList<MenuItem> common)
{
    public ClickedMenu Read(ClickedThing thing)
    {
        ArgumentNullException.ThrowIfNull(thing);

        List<ReadProblem> gaps = [];
        var (places, items) = MenuOf(thing, gaps);

        // Nobody has seen which of the commands of Windows itself it adds for the target.
        var ofTarget = thing.LeadsTo is { } target ? MenuOf(target, gaps).Items.FindAll(entry => entry.Item is not (SwitchedCommand or ActionsMenu)) : [];
        var there = items.Select(entry => entry.Item.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new ClickedMenu(thing, places, items, [.. ofTarget.Where(entry => !there.Contains(entry.Item.Id))], gaps);
    }

    private (List<ClickedPlace> Places, List<ClickedItem> Items) MenuOf(ClickedThing thing, List<ReadProblem> gaps)
    {
        var type = thing.Type is { } known ? types.Read(known) : null;
        gaps.AddRange(type?.Gaps ?? []);
        var places = PlacesOf(thing, type).ToList();

        // The items of a type were read with it, and know what of them opens the files.
        var items = places.SelectMany(from => (from.Role is null ? common.Where(item => item is ClassicMenuItem) : type!.Items).Where(item => item.Places.Contains(from.Place) && item.Menu is not MenuKind.Dragging)
            .Select(item => new ClickedItem(item, from))).ToList();
        items.AddRange(common.Where(item => item is not ClassicMenuItem && item.Menu is MenuKind.Modern or MenuKind.Classic).Select(item => (Item: item, From: PlaceOf(item, thing, places)))
            .Where(found => found.From is not null).OrderBy(found => places.IndexOf(found.From!)).Select(found => new ClickedItem(found.Item, found.From!)));
        return (places, Covered(items.FindAll(entry => MayBeShown(entry.Item, thing, type))));
    }

    private IEnumerable<ClickedPlace> PlacesOf(ClickedThing thing, FileTypeMenu? type)
    {
        var ofType = (type?.Keys ?? []).Select(key => new ClickedPlace(key.Place, key.Role)).ToList();

        if (thing.Kind is ClickedKind.File && ofType is [var program, ..] && FileTypeReader.IsClassOfShortcuts(registry, program.Place))
            return [program, All(MenuPlace.AllObjects)];

        return ofType.Concat((thing.Kind switch
        {
            ClickedKind.File => [MenuPlace.AllFiles, MenuPlace.AllObjects],
            ClickedKind.Folder => [MenuPlace.Directory, MenuPlace.Folder, MenuPlace.AllObjects],
            ClickedKind.Drive => [MenuPlace.Drive, MenuPlace.Folder],
            _ => new[] { MenuPlace.LibraryFolder, MenuPlace.UserLibraryFolder, MenuPlace.Folder },
        }).Select(All));

        static ClickedPlace All(MenuPlace place) => new(place, Role: null);
    }

    /// <returns>Null when what a package or this app has for the modern menu is for other things.</returns>
    private static ClickedPlace? PlaceOf(MenuItem item, ClickedThing thing, List<ClickedPlace> places)
    {
        // Windows gives these to every file, a shortcut among them.
        if (item is SystemCommand or SwitchedCommand && thing.Kind is ClickedKind.File)
            return places.Find(from => from.Place == MenuPlace.AllFiles) ?? places[^1];
        if (item is SystemCommand)
            return null;

        // Packages name an extension as a place of its own.
        return thing.Type is { IsExtension: true, Key: var extension } && item.Places.Contains(new MenuPlace(extension))
            ? places.Find(from => from.Role is TypeKeyRole.Type) ?? places[0]
            : places.Find(from => item.Places.Contains(from.Place));
    }

    /// <summary>False only when it is certain that the menu of this thing does not have the item, and for a command of Windows when nobody can tell.</summary>
    private bool MayBeShown(MenuItem item, ClickedThing thing, FileTypeMenu? type) => item switch
    {
        SwitchedCommand { Files: not SwitchedFor.AllFiles } command => type?.Has(command) is true,
        ModernVerb verb => ModernEntries.IsFor(registry, verb.Key, new SelectedItem(thing.Path, thing.Kind switch
        {
            ClickedKind.File => MenuPlace.AllFiles,
            ClickedKind.Drive => MenuPlace.Drive,
            _ => MenuPlace.Directory,
        })),
        // A condition about anything but the extension is left to Windows.
        ShellVerb { Condition: { } condition } => FileFilter.Understood(condition)?.ToTest()(thing.Name) is not false,
        _ => true,
    };

    /// <summary>Of commands with one name Windows shows the first that nothing hides, whichever places they are from.</summary>
    private static List<ClickedItem> Covered(List<ClickedItem> items)
    {
        var shown = new Dictionary<string, ShellVerb>(StringComparer.OrdinalIgnoreCase);
        return items.ConvertAll(entry =>
        {
            if (entry.Item is not ShellVerb { State: not MenuItemState.Disabled } verb)
                return entry;
            if (shown.TryGetValue(verb.Key.Name, out var first))
                return first.Place == verb.Place ? entry : entry with { CoveredBy = first };

            // Whether one with a condition is there is for Windows to say.
            if (verb is { NeedsShift: false, Condition: null })
                shown.Add(verb.Key.Name, verb);
            return entry;
        });
    }
}
