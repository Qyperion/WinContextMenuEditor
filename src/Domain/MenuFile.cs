namespace WinContextMenuEditor.Domain;

/// <summary>The folders of the user whose files are the items of a menu.</summary>
public enum MenuFolder
{
    SendTo,
    WinX,
}

/// <summary>A file in one of these folders, or in the menu under Win+X a group: a folder of files.</summary>
/// <param name="Path">The path from the folder of the menu.</param>
public sealed record MenuFile(MenuFolder Folder, string Path)
{
    /// <summary>The names of the files in the user's language, as Windows keeps them beside the files.</summary>
    public const string Names = "desktop.ini";

    public string Name => Path[(Path.LastIndexOf('\\') + 1)..];

    /// <summary>The group the file is in; null for a file right in the folder of the menu.</summary>
    public string? Group => Path.IndexOf('\\', StringComparison.Ordinal) is > 0 and var end ? Path[..end] : null;

    /// <summary>The file of this name beside this one.</summary>
    public MenuFile Beside(string name) => this with { Path = Group is { } group ? $@"{group}\{name}" : name };

    public override string ToString() => $@"{Folder}\{Path}";
}
