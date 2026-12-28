namespace WinContextMenuEditor.Domain;

/// <summary>What a right click lands on, by the name of its key under <c>Software\Classes</c>. Packages name the places of
/// their commands the same way, so both menus share these.</summary>
public sealed record MenuPlace(string ClassKey)
{
    public static readonly MenuPlace AllFiles = new("*");
    public static readonly MenuPlace AllObjects = new("AllFilesystemObjects");
    public static readonly MenuPlace Directory = new("Directory");
    public static readonly MenuPlace Folder = new("Folder");
    public static readonly MenuPlace DirectoryBackground = new(@"Directory\Background");
    public static readonly MenuPlace DesktopBackground = new("DesktopBackground");
    public static readonly MenuPlace Drive = new("Drive");
    public static readonly MenuPlace ThisPC = new(@"CLSID\{20D04FE0-3AEA-1069-A2D8-08002B30309D}");
    public static readonly MenuPlace RecycleBin = new(@"CLSID\{645FF040-5081-101B-9F08-00AA002F954E}");
    public static readonly MenuPlace LibraryFolder = new("LibraryFolder");
    public static readonly MenuPlace LibraryBackground = new(@"LibraryFolder\Background");
    public static readonly MenuPlace UserLibraryFolder = new("UserLibraryFolder");

    /// <summary>The places that exist on every computer, unlike those of single file types.</summary>
    public static IReadOnlyList<MenuPlace> Common { get; } =
    [
        AllFiles, AllObjects, Directory, Folder, DirectoryBackground, DesktopBackground,
        Drive, ThisPC, RecycleBin, LibraryFolder, LibraryBackground, UserLibraryFolder,
    ];

    /// <summary>What Windows calls a class of files, in its own language; null where it has no name for it, and for every other place. It is only for reading: the key
    /// alone tells one place from another.</summary>
    public string? Name { get; init; }

    /// <summary>True for a place such as <c>.bmp</c>, which is about files or folders of one type.</summary>
    public bool IsFileType => !Common.Contains(this);

    public bool IsKindOfFolder => FileType.Of(this)?.IsKindOfFolder is true;

    /// <summary>True for the empty space inside of something, where nothing is clicked.</summary>
    public bool IsBackground => this == DirectoryBackground || this == DesktopBackground || this == LibraryBackground;

    /// <summary>True where the clicked path may be that of a whole drive, which ends with a backslash.</summary>
    public bool MayBeRoot => this == Drive || this == Folder || this == DirectoryBackground;

    /// <summary>True where a file may have been clicked.</summary>
    public bool MayBeFile => this == AllFiles || this == AllObjects || (IsFileType && !IsKindOfFolder);

    public bool Equals(MenuPlace? other) => other is not null && string.Equals(ClassKey, other.ClassKey, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(ClassKey);
}
