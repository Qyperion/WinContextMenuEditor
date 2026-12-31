using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Names;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>Why Windows looks into a key for a type of files.</summary>
public enum TypeKeyRole
{
    /// <summary>The program that opens the files. Another program brings other items.</summary>
    Program,

    /// <summary>The extension itself, which counts only when no program opens the files.</summary>
    NoProgram,

    /// <summary>The type, whichever program opens it.</summary>
    Type,

    /// <summary>The kind the type is of.</summary>
    Kind,
}

public sealed record TypeKey(MenuPlace Place, TypeKeyRole Role);

/// <summary>What the menu of one type has beside the items of all files or folders.</summary>
/// <param name="Keys">In the order of the menu.</param>
public sealed record FileTypeMenu(FileType Type, IReadOnlyList<TypeKey> Keys, IReadOnlyList<MenuItem> Items, IReadOnlyList<ReadProblem> Gaps)
{
    /// <summary>The extension of Windows that rotates pictures.</summary>
    private static readonly Guid Rotation = new("FFE2A43C-56B9-4BF5-9A79-CC6D4285608A");

    /// <summary>It is registered for these as well, but neither menu has it there: they were tried on all it is registered for.</summary>
    private static readonly string[] NeverRotated = [".avci", ".dds", ".gif", ".ico", ".rle", ".webp"];

    /// <summary>True for a command that only some types have, when it is certain that this one has it. The menu takes these from what the classic menu
    /// has for the type, so what is off there is not here either.</summary>
    public bool Has(SwitchedCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        return command.Files switch
        {
            SwitchedFor.Printable => Items.Any(item => item is ShellVerb { State: MenuItemState.Enabled, NeedsShift: false, Key.Name: var name } && string.Equals(name, "print", StringComparison.OrdinalIgnoreCase)),
            SwitchedFor.Pictures => Type == FileType.Pictures
                || (!NeverRotated.Contains(Type.Key, StringComparer.OrdinalIgnoreCase) && Items.Any(item => item is ShellExtension { State: MenuItemState.Enabled, ClassId: { } classId } && classId == Rotation)),
            _ => false,
        };
    }
}

/// <summary>Puts the menu of a type together from the keys Windows looks into, seen on menus made of temporary keys.</summary>
internal sealed class FileTypeReader(IRegistry registry, IFileTypes types, ClassicMenuReader classic, FileClassNames names)
{
    public FileTypeMenu Read(FileType type)
    {
        var gaps = new List<ReadProblem>();
        var uses = UsesOf(type).ToList();
        return new FileTypeMenu(type, [.. uses.Select(use => use.Key with { Place = names.Named(use.Key.Place) })], [.. uses.SelectMany(use => ItemsOf(use.Key.Place, [use], gaps))], gaps);
    }

    /// <summary>The items of every type, each once, for as many extensions as a program opens.</summary>
    public IReadOnlyList<MenuItem> ReadAll(IEnumerable<string> extensions)
    {
        // What one type only shows may be what opens another one, so a key is not looked at before all of its types are known.
        return
        [
            .. extensions.Select(extension => new FileType(extension)).Concat(FileType.KindsOfFiles).Concat(FileType.KindsOfFolders).Concat(FileType.Special)
                .SelectMany(UsesOf).GroupBy(use => use.Key.Place).SelectMany(uses => ItemsOf(uses.Key, [.. uses], [])),
        ];
    }

    /// <summary>The items of a single place that several types have.</summary>
    /// <param name="ofTypes">All of them: what one only shows may be what opens another.</param>
    public IEnumerable<ClassicMenuItem> ReadPlace(MenuPlace place, IEnumerable<FileType> ofTypes) => ItemsOf(place, [.. ofTypes.SelectMany(UsesOf).Where(use => use.Key.Place == place)], []);

    private IEnumerable<KeyUse> UsesOf(FileType type)
    {
        var keys = KeysOf(type).ToList();
        var opening = OpeningCommandOf(type, keys);
        return keys.Select(key => new KeyUse(key, opening));
    }

    /// <param name="uses">Those of all types that are looked at.</param>
    private IEnumerable<ClassicMenuItem> ItemsOf(MenuPlace place, IReadOnlyList<KeyUse> uses, List<ReadProblem> gaps) =>
        classic.Read(place, gaps).Select(item => item with { Lock = LockOf(item, uses) });

    /// <returns>Null when no command opens the files.</returns>
    private Opening? OpeningCommandOf(FileType type, IReadOnlyList<TypeKey> keys)
    {
        // A kind of files is never all there is of a file: its program comes first.
        if (FileType.KindsOfFiles.Contains(type))
            return null;

        // A folder of a kind is a folder too, and these have the command that opens it.
        return DoubleClick.Read(registry, [.. keys.Select(key => key.Place), .. type.IsKindOfFolder ? new[] { MenuPlace.Directory, MenuPlace.Folder } : []]);
    }

    private ItemLock? LockOf(ClassicMenuItem item, IReadOnlyList<KeyUse> uses)
    {
        var isOfAllUsers = item.Key.Hive is Hive.LocalMachine;
        var isOpening = uses.Any(use => use.Opening?.IsIt(item) is true
            || (item is ShellVerb && use.Key.Role is TypeKeyRole.Program or TypeKeyRole.NoProgram && Opening.IsNamed(item, DoubleClick.Open) && !DoubleClick.IsOpenedByItsClass(registry, DoubleClick.KeysOf(item.Place))));

        // Turned off by another program it may come back, but not for all users: the helper leaves it alone.
        if (isOpening && (isOfAllUsers || item.State is not MenuItemState.Disabled))
            return ItemLock.OpensFiles;

        // A mark of the user is enough for both halves of an item, but not of an extension that Windows finds by the name of its key. One of all users hides
        // a command of both.
        var ofAllUsers = isOfAllUsers ? item.Key
            : item is ShellExtension { IsNamedByClass: true } || (item is ShellVerb && item.DisableMarks.Any(mark => mark.Key.Hive is Hive.LocalMachine)) ? item.OtherHiveKey
            : null;
        return ofAllUsers is null || MenuKeys.HoldsItem(ofAllUsers) ? null
            : MenuKeys.IsOfWhatRuns(item.Place) ? ItemLock.RunsPrograms
            : ItemLock.OfAllUsers;
    }

    /// <summary>True for a class of shortcuts. Windows leaves everything else out of their menu but what all things have, which was seen on the menu
    /// of a class with this mark.</summary>
    internal static bool IsClassOfShortcuts(IRegistry registry, MenuPlace place) => MergedKey.Read(registry, $@"{RegistryLocation.Classes}\{place.ClassKey}").Has("IsShortcut");

    private IEnumerable<TypeKey> KeysOf(FileType type) => KeysOf(registry, types, type);

    internal static IEnumerable<TypeKey> KeysOf(IRegistry registry, IFileTypes types, FileType type)
    {
        if (!type.IsExtension)
        {
            yield return new TypeKey(type.OwnPlace, TypeKeyRole.Type);

            // A program has what its extension has as well. A shortcut does not: see IsClassOfShortcuts.
            if (type == FileType.Programs)
            {
                foreach (var key in KeysOf(registry, types, new FileType(type.Extension!)).Where(key => key.Place != type.OwnPlace))
                    yield return key;
            }

            yield break;
        }

        if (types.ClassOf(type.Key) is { } program)
        {
            yield return new TypeKey(new MenuPlace(DoubleClick.CurrentOf(registry, program)), TypeKeyRole.Program);
        }
        else
        {
            yield return new TypeKey(new MenuPlace(type.Key), TypeKeyRole.NoProgram);
            yield return new TypeKey(FileType.Unknown.OwnPlace, TypeKeyRole.NoProgram);
        }

        yield return new TypeKey(type.OwnPlace, TypeKeyRole.Type);
        if (types.KindOf(type.Key) is { } kind)
            yield return new TypeKey(new MenuPlace($@"{FileType.Associations}\{kind}"), TypeKeyRole.Kind); // there are more kinds than those with a name here
    }

    /// <summary>A key as one type of files has it.</summary>
    /// <param name="Opening">What opens the files of the type.</param>
    private readonly record struct KeyUse(TypeKey Key, Opening? Opening);
}
