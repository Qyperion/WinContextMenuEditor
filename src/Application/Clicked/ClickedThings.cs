using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Clicked;

/// <summary>Finds out what is at a path, as far as the menu depends on it.</summary>
public sealed class ClickedThings(IFiles files, IShortcuts shortcuts)
{
    private const string Library = ".library-ms";
    private const string Shortcut = ".lnk";

    private const string FolderSettings = "desktop.ini";

    // Seen on the menus of folders with each of the names in use: "Photos", "PhotoAlbum" and "VideoAlbum" bring nothing.
    private static readonly Dictionary<string, string> KindsOfFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Documents"] = "Directory.Document",
        ["Pictures"] = "Directory.Image",
        ["Videos"] = "Directory.Video",
        ["Music"] = "Directory.Audio",
        ["MusicAlbum"] = "Directory.Audio",
        ["MusicArtist"] = "Directory.Audio",
    };

    /// <summary>Asks the disk. It may take as long as a server takes to answer: not for the thread of a window.</summary>
    /// <returns>Null when there is nothing at the path.</returns>
    public ClickedThing? Look(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var thing = LookAt(path);
        if (thing is not { Kind: ClickedKind.File } || !HasExtension(path, Shortcut) || files.ReadSmall(path) is not { } bytes || shortcuts.Read(bytes) is not { IsFile: true, Target: var target })
            return thing;

        // Windows shows the commands for a target that is gone too. It goes by the name then.
        return thing with { LeadsTo = LookAt(target) ?? ByName(target) };
    }

    /// <summary>Tells what it can by the path alone.</summary>
    /// <param name="isFolder">Null when nobody knows. Files without an extension are rare.</param>
    public static ClickedThing ByName(string path, bool? isFolder = null)
    {
        ArgumentNullException.ThrowIfNull(path);

        var extension = ExtensionOf(path);
        return Path.GetPathRoot(path) == path || (isFolder ?? extension is null)
            ? new ClickedThing(path, IsDrive(path) ? ClickedKind.Drive : ClickedKind.Folder, Type: null, IsGuessed: true)
            : FileAt(path) with { IsGuessed = true };
    }

    private ClickedThing? LookAt(string path) => files.AttributesOf(path) switch
    {
        null => null,
        { } attributes when !attributes.HasFlag(FileAttributes.Directory) => FileAt(path),
        _ when IsDrive(path) => new ClickedThing(path, ClickedKind.Drive, Type: null),
        _ => new ClickedThing(path, ClickedKind.Folder, KindOfFolder(path)),
    };

    private static ClickedThing FileAt(string path) => HasExtension(path, Library)
        ? new ClickedThing(path, ClickedKind.Library, Type: null)
        : new ClickedThing(path, ClickedKind.File, ExtensionOf(path) is { } extension ? new FileType(extension) : FileType.Unknown);

    /// <summary>Explorer keeps in the settings of a folder how it is shown. Unlike an icon, that counts without a mark on the folder.</summary>
    private FileType? KindOfFolder(string path)
    {
        const string setting = "FolderType=";

        if (files.ReadSmall(Path.Combine(path, FolderSettings)) is not { } bytes)
            return null;

        using var reader = new StreamReader(new MemoryStream(bytes));
        var type = reader.ReadToEnd().Split(['\r', '\n']).Select(line => line.Trim()).FirstOrDefault(line => line.StartsWith(setting, StringComparison.OrdinalIgnoreCase));
        return type is not null && KindsOfFolders.TryGetValue(type[setting.Length..].Trim(), out var kind) ? new FileType(kind) : null;
    }

    private static bool IsDrive(string path) => path is [_, ':'] or [_, ':', '\\'];

    /// <returns>Null for what Windows takes for no extension, such as one with a space in it.</returns>
    private static string? ExtensionOf(string path) => Path.GetExtension(path) is { Length: > 1 } extension && FileFilter.IsExtension(extension) ? extension : null;

    private static bool HasExtension(string path, string extension) => path.EndsWith(extension, StringComparison.OrdinalIgnoreCase);
}
