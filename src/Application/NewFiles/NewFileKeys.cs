using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.NewFiles;

/// <summary>Where Windows looks for the items of "New", as seen on the submenu made of temporary keys: for an extension in its key by the
/// name of its class first, and right in the key of the extension after that.</summary>
internal static class NewFileKeys
{
    public const string Folder = "Folder";

    public const string Template = "ShellNew";

    /// <summary>Windows does not look there. All programs of this kind put there what is turned off.</summary>
    public const string Aside = "-ShellNew";

    public const string Copy = "FileName";
    public const string Bytes = "Data";
    public const string Empty = "NullFile";
    public const string Command = "Command";
    public const string Directory = "Directory";
    public const string Handler = "Handler";
    public const string Icon = "IconPath";

    /// <summary>A text of a library. A text of its own is left alone here, and one that is not found hides the item.</summary>
    public const string MenuText = "MenuText";

    public const string TypeName = "FriendlyTypeName";

    public const string Position = "Config";
    public const string AboveLine = "BeforeSeparator";

    // Without one of these a key makes no item. The first there is decides what the file has in it.
    private static readonly string[] Contents = [Copy, Bytes, Empty, Directory, Command, Handler];

    /// <summary>These are above the line whatever their keys say.</summary>
    private static readonly string[] AlwaysAbove = [Folder, ".lnk", ".library-ms"];

    /// <summary>The paths of the keys for an extension, that which comes first at the start.</summary>
    /// <param name="name"><see cref="Template"/> or <see cref="Aside"/>.</param>
    public static IEnumerable<string> PathsOf(string extension, string? itsClass, string name)
    {
        var root = $@"{RegistryLocation.Classes}\{extension}";
        return string.IsNullOrEmpty(itsClass) ? [$@"{root}\{name}"] : [$@"{root}\{itsClass}\{name}", $@"{root}\{name}"];
    }

    public static bool MakesAnItem(MergedKey key) => Array.Exists(Contents, key.Has);

    public static bool MakesAnItem(RegistryKeyContent? key) => key is not null && Array.Exists(Contents, key.Values.ContainsKey);

    /// <summary>True when "New" has an item for the extension, as far as its keys tell.</summary>
    public static bool IsShown(IRegistry registry, string extension) =>
        MergedKey.Read(registry, $@"{RegistryLocation.Classes}\{extension}").Text("") is { Length: > 0 } itsClass
        && PathsOf(extension, itsClass, Template).Any(path => MakesAnItem(MergedKey.Read(registry, path)));

    public static bool IsAlwaysAbove(string extension) => AlwaysAbove.Contains(extension, StringComparer.OrdinalIgnoreCase);

    /// <summary>The keys of the path that are there, that of the user first. One that may not be read is among them: the item is not turned
    /// off without it.</summary>
    public static IEnumerable<RegistryLocation> There(IRegistry registry, string path) =>
        new[] { Hive.CurrentUser, Hive.LocalMachine }.Select(hive => new RegistryLocation(hive, path)).Where(key => IsThere(registry, key));

    /// <summary>The same key where Windows looks, or where it does not.</summary>
    public static RegistryLocation Named(this RegistryLocation key, string name) => key.Parent?.Child(name) ?? key;

    private static bool IsThere(IRegistry registry, RegistryLocation key)
    {
        try
        {
            return registry.Read(key) is not null;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }
}
