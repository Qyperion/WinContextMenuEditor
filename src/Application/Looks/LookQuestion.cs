using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Clicked;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Looks;

/// <summary>What the user wants to know of an item: what its code adds to the menu of a thing.</summary>
/// <param name="Code">See <see cref="LookRequest"/>.</param>
/// <param name="Place">See <see cref="LookRequest"/>.</param>
/// <param name="Path">The thing the user has chosen; null for a sample.</param>
/// <param name="Sample">Null for a thing the user has chosen.</param>
/// <param name="Verb">See <see cref="LookRequest"/>.</param>
/// <param name="IsEmulated">See <see cref="LookRequest"/>.</param>
public sealed record LookQuestion(Guid ClassId, LookedCode Code, MenuPlace Place, string? Path, LookSample? Sample, string Verb = "", bool IsEmulated = false)
{
    /// <summary>For an item in the menu of a single thing.</summary>
    /// <returns>Null when nobody's code says what the item adds, or it is not in that menu.</returns>
    public static LookQuestion? For(MenuItem item, ClickedMenu menu)
    {
        ArgumentNullException.ThrowIfNull(menu);

        // Windows makes a class once for a menu, for the first of the places it is registered for.
        if (AskedOf(item) is not { } asked)
            return null;
        if (menu.Items.FirstOrDefault(entry => AskedOf(entry.Item) == asked) is { } entry)
            return Of(asked, entry.From.Place, menu.Thing.Path, sample: null);

        return menu.Thing.LeadsTo is { } target && menu.OfTarget.FirstOrDefault(other => AskedOf(other.Item) == asked) is { } ofTarget
            ? Of(asked, ofTarget.From.Place, target.Path, sample: null)
            : null;
    }

    /// <summary>For an item in the menu of all things of one sort.</summary>
    /// <returns>Null when nobody's code says what the item adds.</returns>
    public static LookQuestion? For(MenuItem item, ClickTarget target) =>
        AskedOf(item) is { } asked && item.Places.FirstOrDefault(place => target.Shows(place)) is { } place
            // A drive has what is registered for all folders too, but it is a drive that is clicked.
            && LookSample.Of(target is ClickTarget.Files ? place : target.MainPlace) is { } sample
                ? Of(asked, place, path: null, sample)
                : null;

    /// <summary>For an item in the menu of a type of files.</summary>
    /// <returns>Null when nobody's code says what the item adds, or when there is no sample for it.</returns>
    public static LookQuestion? For(MenuItem item, FileTypeMenu type)
    {
        ArgumentNullException.ThrowIfNull(type);

        // Packages name an extension as a place of its own. What is registered for a kind of files, or for the class of a program, is asked about
        // the type all the same: it may add something else to a photo than to a drawing.
        return AskedOf(item) is { } asked && LookSample.Of(type.Type) is { } sample
            && item.Places.FirstOrDefault(place => type.Type.IsNamedBy(place) || type.Keys.Any(key => key.Place == place)) is { } place
                ? Of(asked, place, path: null, sample)
                : For(item);
    }

    /// <summary>For an item wherever it is.</summary>
    /// <returns>Null when nobody's code says what the item adds, or when there is no sample for it.</returns>
    public static LookQuestion? For(MenuItem item) =>
        AskedOf(item) is { } asked && item.Places.Select(place => (Place: place, Sample: LookSample.Of(place))).FirstOrDefault(found => found.Sample is not null) is { Sample: { } sample, Place: var place }
            ? Of(asked, place, path: null, sample)
            : null;

    /// <summary>True when the answer tells of this item. Windows makes a class once for a menu, whichever of the places it is registered for that menu has: the answer is that of each of
    /// them, and the line stays for as long as one is on.</summary>
    public bool IsAbout(MenuItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return AskedOf(item) == new Asked(ClassId, Code, Verb, IsEmulated) && item.Places.Any(IsOfSameMenu);
    }

    private bool IsOfSameMenu(MenuPlace place)
    {
        if (place == Place)
            return true;

        // What is chosen may be a file or a folder where the place is that of both.
        var isOfFile = Sample is { Kind: var kind } ? kind is LookSampleKind.File or LookSampleKind.Shortcut or LookSampleKind.Program : ClickTarget.Files.Shows(Place);
        if (isOfFile && (place == MenuPlace.AllFiles || place == MenuPlace.AllObjects || IsOfType(place)))
            return true;

        return Enum.GetValues<ClickTarget>().Any(target => target is not (ClickTarget.Files or ClickTarget.Dragging) && target.Shows(Place) && target.Shows(place)
            && (Sample is null || LookSample.Of(target.MainPlace)?.Kind == Sample.Kind));

        bool IsOfType(MenuPlace other) => other.IsFileType && LookSample.Of(other)?.Extension is { Length: > 0 } extension
            && string.Equals(extension, Sample?.Extension ?? System.IO.Path.GetExtension(Path), StringComparison.OrdinalIgnoreCase);
    }

    private static LookQuestion Of(Asked asked, MenuPlace place, string? path, LookSample? sample) => new(asked.ClassId, asked.Code, place, path, sample, asked.Verb, asked.IsEmulated);

    /// <summary>What is dragged needs a second place to be dropped at, and is not asked about. Nor is a class that only says whether a command is
    /// shown: what that adds is known without it. What Explorer cannot load adds nothing. On Windows for ARM64 nobody here can load what is for 32-bit programs, and whether the
    /// menu has the extension of a package for x64 is not known.</summary>
    private static Asked? AskedOf(MenuItem item) => item switch
    {
        ShellExtension { Fit: LibraryFit.EmulatedX86 } or PackagedExtension { Fit: LibraryFit.EmulatedX64 } => null,
        _ when item.Problems.Any(problem => problem.Kind is ReadProblemKind.FileForOtherProcessor) => null,
        PackagedCommand command => new Asked(command.ClassId, LookedCode.Command),
        PackagedExtension { IsForDragging: false } extension => new Asked(extension.ClassId, LookedCode.Extension),
        ShellExtension { IsForDragging: false, ClassId: { } id, Fit: var fit } => new Asked(id, LookedCode.Extension, IsEmulated: fit is LibraryFit.EmulatedX64),
        ShellVerb { IsNamedByCode: true, HandlerClassId: { } id, Key.Name: var name } => new Asked(id, LookedCode.Verb, name),
        _ => null,
    };

    private readonly record struct Asked(Guid ClassId, LookedCode Code, string Verb = "", bool IsEmulated = false);
}
