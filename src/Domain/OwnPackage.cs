namespace WinContextMenuEditor.Domain;

/// <summary>The package of this app, by which Windows lets the user's commands into the modern menu. The manifest and the library in
/// it (<c>src/ExplorerCommand</c>) go by the same names.</summary>
public static class OwnPackage
{
    public const string Name = "WinContextMenuEditor";

    /// <summary>The class that Windows asks for the commands.</summary>
    public static readonly Guid Class = new("2F3C5B1E-6B0D-4E0C-9D5A-7A1C64B0E8D2");

    public const string Library = "WinContextMenuEditor.ExplorerCommand.dll";

    /// <summary>The places a package can have commands for. The desktop is not named in the manifest: Windows takes the commands for
    /// the background of folders there too, and would show those of both.</summary>
    public static IReadOnlyList<MenuPlace> Places { get; } =
        [MenuPlace.AllFiles, MenuPlace.Directory, MenuPlace.DirectoryBackground, MenuPlace.DesktopBackground, MenuPlace.Drive];

    /// <summary>True for the package of this app, whoever has signed it: the rest of a family name goes by that.</summary>
    public static bool IsFamily(string familyName) => familyName.StartsWith($"{Name}_", StringComparison.OrdinalIgnoreCase);
}
