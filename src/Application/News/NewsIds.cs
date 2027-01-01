using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.OpenWith;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.News;

/// <summary>What ties an item to the same item at another time, whether it is turned on or off and in whichever hive it lies, and a write to
/// the item it is about.</summary>
internal static class NewsIds
{
    private const string Shell = "shell";
    private const string ShellExtensions = "shellex";

    /// <returns>Null for what is no news, whatever becomes of it: the switches of Windows are moved by nobody but the user, here or in its settings.</returns>
    public static string? Of(MenuItem item) => item switch
    {
        WinXItem => item.Id,
        SwitchedCommand => null,
        _ => CopyIds.Of(item),
    };

    /// <summary>The id under which <see cref="Of(ChangeWrite)"/> knows the item. Which of several files of one name under Win+X an item is,
    /// changes with those above it.</summary>
    public static string OfWritesTo(MenuItem item, string id) => item is WinXItem shortcut ? OfShortcut(shortcut.ActivePath) : id;

    /// <summary>Stands for all the items a class is behind.</summary>
    public static string OfClass(Guid classId) => $@"Class\{classId:B}";

    /// <summary>The id of the class behind an item of a package, under which it is known what was done to that: an item that is gone has nothing else that would tell it.</summary>
    /// <returns>Null for the id of anything else.</returns>
    public static string? OfClassIn(string id) => IsOfPackage(id) && ClassIds.Parse(id[(id.LastIndexOf('\\') + 1)..]) is { } classId ? OfClass(classId) : null;

    public static bool IsOfPackage(string id) => AreOfSameMenu(id, CopyIds.OfPackaged(""));

    /// <summary>True for two items of the same kind, wherever in their menus they are.</summary>
    public static bool AreOfSameMenu(string id, string other) => id.AsSpan(0, id.IndexOf('\\') + 1).Equals(other.AsSpan(0, other.IndexOf('\\') + 1), StringComparison.OrdinalIgnoreCase);

    /// <summary>True for two items that are side by side: in the same key, or in the same list.</summary>
    public static bool AreOfSamePlace(string id, string other) => id.AsSpan(0, id.LastIndexOf('\\') + 1).Equals(other.AsSpan(0, other.LastIndexOf('\\') + 1), StringComparison.OrdinalIgnoreCase);

    /// <summary>The items a write is about. A key may be that of two at once: a program that is offered to open files with has its own
    /// items for the files it opens.</summary>
    public static IEnumerable<WrittenItem> Of(ChangeWrite write)
    {
        switch (write)
        {
            case ValueWrite { Key.IsBlockedClasses: true, Name: var name }:
                return ClassIds.Parse(name) is { } classId ? [new WrittenItem(OfClass(classId), IsWhole: false)] : [];
            case FileWrite { File: { Folder: MenuFolder.WinX } file } when FileItemReader.IsItem(file.Name):
                return [new WrittenItem(OfShortcut(FileItemReader.ActivePathOf(file.Path)), IsWhole: true)];
            case FileWrite { File: var file } when FileItemReader.IsItem(file.Name):
                return [new WrittenItem(CopyIds.OfFile(file.Folder, file.Path), IsWhole: true)];
            case RegistryWrite { Key.Path: var path }:
                return OfKey(path);
            default:
                return [];
        }
    }

    private static string OfShortcut(string activePath) => $@"{MenuFolder.WinX}\{FileItemReader.LabelOf(activePath)}";

    private static IEnumerable<WrittenItem> OfKey(string path)
    {
        if (Under(RegistryLocation.ModernCommands.Path) is [var own, .. var inOwn])
            return [new WrittenItem(CopyIds.OfModern(own), inOwn.Length == 0)];

        if (Under(RegistryLocation.CommandStore) is [var command, .. var inCommand])
            return [new WrittenItem(CopyIds.OfStoreCommand(command), inCommand.Length == 0)];

        return Under(RegistryLocation.Classes) is { } names ? OfClasses(names) : [];

        string[]? Under(string folder) => path.StartsWith($@"{folder}\", StringComparison.OrdinalIgnoreCase) ? path[(folder.Length + 1)..].Split('\\') : null;
    }

    private static IEnumerable<WrittenItem> OfClasses(string[] names)
    {
        if (names is [var applications, var program, .. var inProgram] && IsNamed(applications, OpenWithPrograms.Folder))
            yield return new WrittenItem(CopyIds.OfOpenWith(program), inProgram.Length == 0);

        // Right in the key of the extension, or in that of its class there.
        var template = Array.FindIndex(names, name => IsNamed(name, NewFileKeys.Template) || IsNamed(name, NewFileKeys.Aside));
        if (template is 1 or 2)
            yield return new WrittenItem(CopyIds.OfNewFile(names[0]), template == names.Length - 1);

        for (var index = 1; index < names.Length - 1; index++)
        {
            var place = string.Join('\\', names[..index]);
            if (IsNamed(names[index], Shell))
            {
                yield return new WrittenItem(CopyIds.OfClassic(place, Shell, names[index + 1]), index + 2 == names.Length);
                yield break;
            }

            if (IsNamed(names[index], ShellExtensions) && index + 2 < names.Length)
            {
                yield return new WrittenItem(CopyIds.OfClassic(place, $@"{ShellExtensions}\{HandlerFolder.Active(names[index + 1])}", names[index + 2]), index + 3 == names.Length);
                yield break;
            }
        }
    }

    private static bool IsNamed(string name, string wanted) => string.Equals(name, wanted, StringComparison.OrdinalIgnoreCase);
}

/// <param name="IsWhole">True for a write to the key or the file that makes the item, false for one inside of it.</param>
internal readonly record struct WrittenItem(string Id, bool IsWhole);
