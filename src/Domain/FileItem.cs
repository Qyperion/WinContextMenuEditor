namespace WinContextMenuEditor.Domain;

/// <summary>An item of a menu that is a file in a folder of the user.</summary>
public abstract record FileItem : MenuItem
{
    public required MenuFile File { get; init; }

    /// <summary>What a shortcut leads to: a file, or the name of an app of the Store. Empty for any other file.</summary>
    public string Target { get; init; } = "";

    public string Arguments { get; init; } = "";

    /// <summary>The icon as the shortcut names it; empty when it is that of the target.</summary>
    public string StoredIcon { get; init; } = "";

    /// <summary>True for a shortcut to a file, whose settings can be changed.</summary>
    public bool IsShortcutToFile { get; init; }

    public override IReadOnlyList<MenuPlace> Places => [];
}

/// <summary>An item of "Send to". Beside shortcuts there are files that only by their extension tell what to do.</summary>
public sealed record SendToItem : FileItem
{
    public override string Id => File.ToString();
}

/// <summary>An item of the menu under Win+X.</summary>
public sealed record WinXItem : FileItem
{
    /// <summary>What the name of a file ends with that is turned off: Windows takes only shortcuts.</summary>
    public const string Off = ".off";

    /// <summary>The name of the file without its number, which is the same wherever in the menu the item is moved. Several files of one
    /// name are told apart by a number after it.</summary>
    public required string Label { get; init; }

    public override string Id => $@"{File.Folder}\{Label}";

    public string Group => File.Group ?? "";

    /// <summary>True for a shortcut that Windows itself put there. It gives those their names, whatever is written beside them.</summary>
    public bool IsOfWindows { get; init; }

    /// <summary>The path of the file when it is turned on.</summary>
    public string ActivePath => File.Path.EndsWith(Off, StringComparison.OrdinalIgnoreCase) ? File.Path[..^Off.Length] : File.Path;
}
