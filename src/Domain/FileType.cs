namespace WinContextMenuEditor.Domain;

/// <summary>Files or folders of one type, whose menu has items of its own beside those of all files or folders.</summary>
/// <param name="Key">An extension with its dot, a kind such as <c>image</c>, or a class of Windows such as <c>exefile</c>.</param>
public sealed record FileType(string Key)
{
    /// <summary>Where Windows and other programs put what a type has whichever program opens it.</summary>
    public const string Associations = "SystemFileAssociations";

    public static readonly FileType Pictures = new("image");

    public static IReadOnlyList<FileType> KindsOfFiles { get; } =
        [new("text"), new("document"), Pictures, new("video"), new("audio"), new("compressed"), new("system")];

    /// <summary>Folders that Explorer shows in the way of such files.</summary>
    public static IReadOnlyList<FileType> KindsOfFolders { get; } =
        [new("Directory.Document"), new("Directory.Image"), new("Directory.Video"), new("Directory.Audio")];

    public static readonly FileType Shortcuts = new("lnkfile");
    public static readonly FileType AppShortcuts = new("Launcher.ImmersiveApplication");

    /// <summary>Those of the Store that are programs of the desktop: Windows has a class of its own for them.</summary>
    public static readonly FileType DesktopAppShortcuts = new("Launcher.DesktopPackagedApplication");

    public static readonly FileType Programs = new("exefile");
    public static readonly FileType Unknown = new("Unknown");

    public static IReadOnlyList<FileType> Special { get; } = [Shortcuts, AppShortcuts, DesktopAppShortcuts, Programs, Unknown];

    public bool IsExtension => Key.StartsWith('.');

    /// <summary>The one that all of these files have; null where they may have several or none.</summary>
    public string? Extension => IsExtension ? Key : this == Programs ? ".exe" : this == Shortcuts ? ".lnk" : null;

    /// <summary>True for the place by which packages name all of these files.</summary>
    public bool IsNamedBy(MenuPlace place) => Extension is { } extension && place == new MenuPlace(extension);

    public bool IsKindOfFolder => KindsOfFolders.Contains(this);

    /// <summary>The place for a command that is about this type and nothing else.</summary>
    public MenuPlace OwnPlace => new(IsExtension || KindsOfFiles.Contains(this) || IsKindOfFolder ? $@"{Associations}\{Key}" : Key);

    /// <returns>Null for a place that is not named after a type.</returns>
    public static FileType? Of(MenuPlace place)
    {
        ArgumentNullException.ThrowIfNull(place);

        const string start = $@"{Associations}\";
        return place.ClassKey.StartsWith(start, StringComparison.OrdinalIgnoreCase) ? new FileType(place.ClassKey[start.Length..])
            : Special.FirstOrDefault(type => type.OwnPlace == place);
    }

    public bool Equals(FileType? other) => other is not null && string.Equals(Key, other.Key, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Key);
}
