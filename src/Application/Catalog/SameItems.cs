using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>An item in the menu of a type of files, and the same one wherever else files have it: a program registers its command for each type by itself.</summary>
/// <param name="Types">Those whose menu has the item from this very key. A switch acts on all of them.</param>
/// <param name="Others">The same item elsewhere, as far as it is on or off like this one and a switch for this user alone can change that.</param>
/// <param name="OtherTypes">Those whose menu has it only from there.</param>
/// <param name="Kept">Those where the same command opens the files, so that it stays as it is.</param>
public sealed record SameItems(ClassicMenuItem Item, IReadOnlyList<FileType> Types, IReadOnlyList<ClassicMenuItem> Others, IReadOnlyList<FileType> OtherTypes, IReadOnlyList<FileType> Kept)
{
    public IReadOnlyList<MenuItem> All => [Item, .. Others];

    public int TypeCount => Types.Count + OtherTypes.Count;

    /// <summary>True when the same types have it from another key as well, such as that of their kind: turned off in the one alone, it would stay in their menu.</summary>
    public bool IsThereTwice { get; init; }

    /// <summary>True when it is registered for all files too.</summary>
    public bool AreForAllFiles => Others.Any(item => item.Place == MenuPlace.AllFiles || item.Place == MenuPlace.AllObjects);

    /// <summary>True when folders have it with the files, from one key for both.</summary>
    public bool AreForFolders => Others.Any(item => item.Place == MenuPlace.AllObjects);
}

internal sealed class SameItemReader(IRegistry registry, FileTypeReader reader)
{
    /// <returns>Null for an item that is not of a type of files, and for one of which a switch reaches everywhere or more than this user anyway.</returns>
    public SameItems? Read(MenuCatalog catalog, TypePlaces places, MenuItem item)
    {
        if (item is not ClassicMenuItem { Place: { IsFileType: true, IsKindOfFolder: false } } classic || item.IsOwn || !CanBeSwitchedForUser(item) || SignatureOf(classic) is not { } signature)
            return null;

        var types = TypesOf(classic.Place);
        var isOff = item.State is MenuItemState.Disabled;
        var same = places.PlacesWith(classic).Where(place => place != classic.Place).SelectMany(place => reader.ReadPlace(place, places.TypesOf(place)))
            .Concat(catalog.Items.OfType<ClassicMenuItem>().Where(other => other.Place == MenuPlace.AllFiles || other.Place == MenuPlace.AllObjects))
            .Where(other => SignatureOf(other) == signature)
            // What both hives have is one item, and each half stands for it.
            .DistinctBy(other => (other.Place, other.Key.Name.ToUpperInvariant()))
            .ToList();
        var others = same.FindAll(other => (other.State is MenuItemState.Disabled) == isOff && CanBeSwitchedForUser(other));
        return new SameItems(classic, types, others, Without(others), Without(same.FindAll(other => other.Lock is ItemLock.OpensFiles)))
        {
            IsThereTwice = others.Exists(other => !other.Place.IsFileType || places.TypesOf(other.Place).Intersect(types).Any()),
        };

        List<FileType> Without(List<ClassicMenuItem> items) => [.. items.SelectMany(other => TypesOf(other.Place)).Distinct().Except(types)];

        // A kind of files is there only for those that name no extension.
        IReadOnlyList<FileType> TypesOf(MenuPlace place) => places.TypesOf(place) is var all && all.Where(type => type.IsExtension).ToList() is { Count: > 0 } extensions ? extensions : all;
    }

    /// <summary>A blocked class is off in all menus, and to turn one of its items on lets it go everywhere.</summary>
    private static bool CanBeSwitchedForUser(MenuItem item) => item is { CanBeSwitched: true, NeedsAdministrator: false } && !item.DisableMarks.Any(mark => mark.Key.IsBlockedClasses);

    /// <summary>What two items have to have in common to be one for the user.</summary>
    /// <returns>Null when too little is known of it.</returns>
    private string? SignatureOf(ClassicMenuItem item) => item switch
    {
        ShellExtension { ClassId: { } classId } => classId.ToString(),
        ShellVerb { IsOnlyMark: true } => null,
        ShellVerb { OpensSubmenu: true } submenu => string.Join('\n', TypePlaces.WithoutNumber(submenu.Key.Name).ToUpperInvariant(), submenu.Name, EntriesOf(submenu)),
        ShellVerb verb when verb.Command is { Length: > 0 } || verb.HandlerClassId is not null =>
            string.Join('\n', TypePlaces.WithoutNumber(verb.Key.Name).ToUpperInvariant(), verb.Name, verb.Command?.ToUpperInvariant(), verb.HandlerClassId, verb.AsAdministrator, verb.IsNamedByCode),
        _ => null,
    };

    private string EntriesOf(ShellVerb submenu)
    {
        var key = MergedKey.Read(registry, submenu.Key.Path);
        return string.Join('\n', new[] { key.Text("SubCommands"), key.Text("ExtendedSubCommandsKey") }.Concat(key.Child("shell").SubKeys.Order(StringComparer.OrdinalIgnoreCase)));
    }
}
