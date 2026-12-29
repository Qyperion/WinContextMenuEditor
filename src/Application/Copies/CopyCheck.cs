using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Copies;

public enum CopyFailure
{
    /// <summary>The file is something else.</summary>
    NotACopy,

    /// <summary>A newer version of the app made it, and may mean something by it that this one does not know.</summary>
    Newer,
    TooLarge,

    /// <summary>A part of it is missing, or is not what it should be.</summary>
    Damaged,

    /// <summary>It names a key or a file that belongs to no menu.</summary>
    Foreign,
}

/// <summary>A file that is not taken for a copy. Nothing of it is used.</summary>
public sealed class CopyException(CopyFailure failure, Exception? innerException = null) : IOException(failure.ToString(), innerException)
{
    public CopyFailure Failure { get; } = failure;
}

/// <summary>Looks through what a file says before anything is done with it. The file may be from anywhere, and what its types promise is not
/// so before it was looked at.</summary>
public static class CopyCheck
{
    /// <summary>What the history keeps of a file.</summary>
    private const int LongestFile = 4 * 1024 * 1024;

    private const int LongestText = 32 * 1024;
    private const int LongestTitle = 1024;

    private const FileAttributes Settable =
        FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive | FileAttributes.NotContentIndexed | FileAttributes.Temporary | FileAttributes.Offline;

    /// <exception cref="CopyException"/>
    public static void Check(MenuCopy? copy)
    {
        if (copy is not { Origin: { } origin, Items: { } items } || !AreNames(origin.Computer, origin.Windows, origin.App) || items.Any(item => item is null) || copy.LeftOut?.Any(id => id is null) is true)
            throw new CopyException(CopyFailure.Damaged);
        if (!items.All(IsWhole) || items.DistinctBy(item => item.Id, StringComparer.OrdinalIgnoreCase).Count() != items.Count)
            throw new CopyException(CopyFailure.Damaged);
        if (!items.All(IsOfMenu))
            throw new CopyException(CopyFailure.Foreign);

        // A class is blocked or not. Of two items that differ in it, one would be told as what it does not become.
        if (!AreDistinct([.. items.SelectMany(BlockedBy).Distinct()], blocked => blocked.ClassId))
            throw new CopyException(CopyFailure.Damaged);
    }

    /// <summary>True when the item could be in a copy.</summary>
    internal static bool Allows(CopiedItem item) => IsWhole(item) && IsOfMenu(item);

    /// <summary>True when nothing is missing that the item has to have.</summary>
    private static bool IsWhole(CopiedItem item) => item switch
    {
        CopiedClassic classic => classic is { Place: not null, Folder: not null, Name: not null } && AreWhole(classic.Blocked)
            && classic.Parts is { Count: > 0 } parts && parts.All(part => part is not null && IsWhole(part.Key, depth: 0)) && AreDistinct(parts, part => (part.IsForAll, part.IsAside)),
        CopiedModern modern => modern.Name is not null && IsWhole(modern.Key, depth: 0),
        CopiedModernMenu menu => AreWhole(menu.Values),
        CopiedPackaged packaged => packaged.Item is not null && AreNames(packaged.Name, packaged.App ?? "") && AreWhole(packaged.Blocked),
        CopiedStoreCommand command => command.Name is not null && AreWhole(command.Hidden),
        CopiedNewFile file => file is { Extension: not null, Class: not null } && (file.Name is null || IsWhole(file.Name))
            && file.Parts is { Count: > 0 } parts && parts.All(part => part is not null && IsWhole(part.Key, depth: 0)) && AreDistinct(parts, part => (part.IsForAll, part.IsInClass, part.IsAside)),
        CopiedFile file => file.Path is not null && Enum.IsDefined(file.Folder) && (file.Bytes is null) != (file.Shortcut is null) && file.Bytes is null or { Length: <= LongestFile }
            && file.Shortcut is null or { File: { Length: <= LongestText }, Arguments: { Length: <= LongestText }, Icon: { Length: <= LongestText } },
        CopiedOpenWith program => program.Name is not null && AreWhole(program.Hidden) && (program.Key is null || IsWhole(program.Key, depth: 0)),
        CopiedBlock block => block.Blocked is { Count: > 0 } && AreWhole(block.Blocked) && block.Blocked.DistinctBy(mark => mark.Value.Name, StringComparer.OrdinalIgnoreCase).Count() == 1,
        CopiedPolicy policy => Enum.IsDefined(policy.Policy),
        CopiedFirstMenu first => first.Menu is MenuKind.Modern or MenuKind.Classic,
        CopiedOrder order => order.Extensions is { } extensions && extensions.All(extension => extension is not null),
        CopiedAppMenu app => app.App is not null && app.Switches is { Count: > 0 } switches && switches.All(option => option?.Value is not null) && AreDistinct(switches, option => (option.Value, option.Bits)),
        CopiedMenuSwitch option => option.Switch is not null && AreNames(option.Name ?? ""),
        _ => false,
    };

    /// <summary>True when the item names nothing outside of the menus.</summary>
    private static bool IsOfMenu(CopiedItem item) => item switch
    {
        CopiedClassic classic => IsFolder(classic.Folder) && Changes.MenuKeys.IsKeyName(classic.Name) && classic.Parts.All(part => IsClassic(classic, part)) && ClassesOf(classic) is var classes
            && !classes.Contains(OwnPackage.Class) && classic.Blocked.All(mark => IsOfClass(mark, classes)),
        CopiedModern modern => modern.Name.StartsWith(OwnCommand.KeyPrefix, StringComparison.OrdinalIgnoreCase) && Changes.MenuKeys.IsKeyName(modern.Name),
        CopiedModernMenu menu => menu.Values.All(value => value.Name is "MUIVerb" or "Icon" or CommandValues.IconOnDark),
        // The class of this app stands behind no item, but behind all commands of the user in the modern menu.
        CopiedPackaged packaged => packaged.ClassId != OwnPackage.Class && IsPackaged(packaged) && packaged.Blocked.All(mark => IsOfClass(mark, [packaged.ClassId])),
        CopiedStoreCommand command => SystemCommandReader.Names.Contains(command.Name, StringComparer.OrdinalIgnoreCase) && command.Hidden.All(mark => IsNamed(mark, VerbMarks.HideByFeature)),
        CopiedNewFile file => FileFilter.IsExtension(file.Extension) && Changes.MenuKeys.IsKeyName(file.Extension) && Changes.MenuKeys.IsKeyName(file.Class)
            && file.Name is null or { Type: RegistryValueType.Text or RegistryValueType.ExpandableText, Text: not null },
        CopiedFile file => CopyKeys.IsFile(file.Folder, file.Path) && (file.Attributes & ~Settable) is FileAttributes.None && file.Title is null or { Length: > 0 and <= LongestTitle } && file.Title?.Any(char.IsControl) is not true
            && (file.Shortcut is null || CopyForm.IsOnDrive(file.Shortcut)),
        CopiedOpenWith program => Changes.MenuKeys.IsKeyName(program.Name) && program.Hidden.All(mark => IsNamed(mark, OpenWith.OpenWithPrograms.Mark)),
        CopiedBlock block => block.Blocked[0].Value.Name is var name && ClassIds.Parse(name) is { } classId && string.Equals(name, ClassIds.Text(classId), StringComparison.OrdinalIgnoreCase),
        CopiedOrder order => order.Extensions.All(extension => extension == NewFiles.NewFileKeys.Folder || FileFilter.IsExtension(extension)),
        CopiedAppMenu app => app.Menu is { } menu && app.Switches.All(option => option.In(menu) is not null),
        CopiedMenuSwitch option => IsInCopies(option),
        _ => true,
    };

    /// <summary>The window has names for the switches of the menu itself, and the place of the user's own commands is in no copy.</summary>
    private static bool IsInCopies(CopiedMenuSwitch option) => option.Option switch
    {
        null => false,
        { FamilyName: { } family } => !OwnPackage.IsFamily(family),
        { IsOfCommand: true } => true,
        _ => option.Name is null,
    };

    /// <summary>True for an id as <see cref="PackagedItem"/> has it: the user reads there whose it is.</summary>
    private static bool IsPackaged(CopiedPackaged item) => item.Item.Split('\\') is [var family, .. var menu, var classId]
        && MenuSwitch.IsFamilyName(family) && menu is [] or ["Classic" or "Dragging"] && string.Equals(classId, $"{item.ClassId:B}", StringComparison.OrdinalIgnoreCase);

    private static bool IsFolder(string folder) => folder is "shell" or $@"shellex\{HandlerFolder.OfMenu}" or $@"shellex\{HandlerFolder.OfDragging}";

    private static bool IsClassic(CopiedClassic item, CopiedPart part)
    {
        var key = item.KeyOf(part.IsForAll, part.IsAside);
        if (!part.IsForAll && !part.IsAside && CopyKeys.HoldsMark(key) && CopyKeys.AreMarks(key, part.Key))
            return true;

        // An entry of a submenu is a part of an item, and no other line would tell of it.
        return !CopyKeys.HoldsItem(key.Parent!.Path) && (part.IsForAll ? Changes.MenuKeys.HoldsItem(key) && key.Path.Split('\\').All(Changes.MenuKeys.IsKeyName) : (!part.IsAside || item.Folder is not "shell") && CopyKeys.HoldsItem(key.Path));
    }

    /// <summary>True for one that tells only what the user has of an item: the rest of it belongs to all users, and is not for this app to change.</summary>
    internal static bool IsLockedForAll(CopiedClassic item) => item.Parts is [{ IsForAll: false, IsAside: false, Key: var key }] && item.KeyOf(isForAll: false, isAside: false) is var place
        && !CopyKeys.HoldsItem(place.Path) && CopyKeys.AreMarks(place, key);

    /// <summary>True for a command of programs and shortcuts that the user has only with Shift. Older versions of this app take no such copy.</summary>
    public static bool AsksForShiftOfLocked(CopiedItem item) => item is CopiedClassic { Folder: "shell" } classic
        && IsLockedForAll(classic) && classic.Parts[0].Key.Values.Any(value => UserMarks.AsksForShift(classic.KeyOf(isForAll: false, isAside: false), value.Name));

    /// <summary>The classes the extension names, by its key or in it.</summary>
    internal static IReadOnlyList<Guid> ClassesOf(CopiedClassic item) => item.Folder is "shell" ? [] :
    [
        .. new[] { ClassIds.Parse(item.Name) }.Concat(item.Parts.Select(part => ClassIds.Parse(part.Key.Values.FirstOrDefault(value => value.Name.Length == 0)?.Text))).OfType<Guid>().Distinct(),
    ];

    /// <summary>For whom the item has its classes blocked.</summary>
    private static IEnumerable<(Guid ClassId, bool ForUser, bool ForAll)> BlockedBy(CopiedItem item)
    {
        var (classes, marks) = item switch
        {
            CopiedClassic classic => (ClassesOf(classic), classic.Blocked),
            CopiedPackaged packaged => ([packaged.ClassId], packaged.Blocked),
            CopiedBlock block => ([block.ClassId], block.Blocked),
            _ => (Array.Empty<Guid>(), []),
        };
        return classes.Select(classId => (classId, IsMarked(classId, isForAll: false), IsMarked(classId, isForAll: true)));

        bool IsMarked(Guid classId, bool isForAll) => marks.Any(mark => mark.IsForAll == isForAll && ClassIds.Parse(mark.Value.Name) == classId);
    }

    private static bool IsOfClass(CopiedMark mark, IReadOnlyList<Guid> classes) => ClassIds.Parse(mark.Value.Name) is { } classId && classes.Contains(classId);

    private static bool IsNamed(CopiedMark mark, string name) => string.Equals(mark.Value.Name, name, StringComparison.OrdinalIgnoreCase);

    /// <summary>For texts that are only shown.</summary>
    private static bool AreNames(params ReadOnlySpan<string?> texts)
    {
        foreach (var text in texts)
        {
            if (text is not { Length: <= LongestTitle } || text.Any(char.IsControl))
                return false;
        }

        return true;
    }

    private static bool AreWhole(IReadOnlyList<CopiedMark>? marks) => marks is not null && marks.All(mark => mark is not null && IsWhole(mark.Value)) && AreDistinct(marks, mark => (mark.IsForAll, mark.Value.Name.ToUpperInvariant()));

    private static bool AreWhole(IReadOnlyList<CopiedValue>? values) => values is not null && values.All(IsWhole) && AreDistinct(values, value => value.Name.ToUpperInvariant());

    private static bool IsWhole(CopiedKey? key, int depth) => key is { Name: not null, Keys: { } keys } && depth <= Changes.MenuKeys.DeepestTree && AreWhole(key.Values)
        && keys.All(inner => Changes.MenuKeys.IsKeyName(inner?.Name) && IsWhole(inner, depth + 1)) && AreDistinct(keys, inner => inner.Name.ToUpperInvariant());

    private static bool IsWhole(CopiedValue? value) => value is not null && Changes.MenuKeys.IsValueName(value.Name) && (value.Text is null) != (value.Bytes is null)
        && value.Text is null or { Length: <= Changes.MenuKeys.LongestValue / sizeof(char) } && (value.Text is null || value.Type is RegistryValueType.Text or RegistryValueType.ExpandableText or RegistryValueType.Texts)
        && Changes.MenuKeys.IsPlain(new RegistryValue(value.Type, value.Bytes ?? []));

    private static bool AreDistinct<T, TKey>(IReadOnlyList<T> all, Func<T, TKey> key) => all.DistinctBy(key).Count() == all.Count;
}
