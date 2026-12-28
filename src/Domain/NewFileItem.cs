namespace WinContextMenuEditor.Domain;

public enum NewFileContent
{
    Empty,

    /// <summary>The bytes are in the registry, and are a text.</summary>
    Text,

    /// <summary>The bytes are in the registry, and are no text.</summary>
    Bytes,

    /// <summary>A copy of a file.</summary>
    Copy,
    Folder,

    /// <summary>A program or a library makes the file.</summary>
    Program,
}

/// <summary>What a new file has in it.</summary>
/// <param name="Detail">The text, the path of the file that is copied, or the command line; empty for the rest.</param>
public sealed record NewFileTemplate(NewFileContent Content, string Detail);

/// <summary>An item of the submenu "New", which makes a file of one type.</summary>
public sealed record NewFileItem : MenuItem
{
    /// <summary>The key Windows takes the item from, which in this hive may be made by the user alone.</summary>
    public required RegistryLocation Key { get; init; }

    /// <summary>All the keys that make the item, or would make it once the first of them is gone.</summary>
    public required IReadOnlyList<RegistryLocation> Keys { get; init; }

    /// <summary>The extension with its dot, or <c>Folder</c>.</summary>
    public required string Extension { get; init; }

    /// <summary>The class of the extension, whose name is that of the item.</summary>
    public required string Class { get; init; }

    public required NewFileTemplate Template { get; init; }

    /// <summary>The icon as it is stored in the key of the item; empty when it is that of the class.</summary>
    public string StoredIcon { get; init; } = "";

    /// <summary>True for the items above the line, beside those of Windows itself.</summary>
    public bool IsAboveLine { get; init; }

    /// <summary>True when Windows shows the item of a <see cref="PackagedNewFile"/> in its place, whether this one is on or off.</summary>
    public bool IsTakenByPackage { get; init; }

    /// <summary>One item for all of its keys, whichever of them there are.</summary>
    public override string Id => $@"New\{Extension}";

    public override IReadOnlyList<MenuPlace> Places => [];
}

/// <summary>An item of "New" that a package declares in its manifest. No key has it, and Windows has no switch for it.</summary>
public sealed record PackagedNewFile : MenuItem, IOfPackage
{
    public required InstalledPackage Package { get; init; }

    /// <summary>With its dot.</summary>
    public required string Extension { get; init; }

    public required NewFileTemplate Template { get; init; }

    public override string Id => $@"{Package.FamilyName}\New\{Extension}";

    public override IReadOnlyList<MenuPlace> Places => [];
}
