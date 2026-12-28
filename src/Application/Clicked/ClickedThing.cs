using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Clicked;

public enum ClickedKind
{
    File,
    Folder,
    Drive,
    Library,
}

/// <summary>A single thing on a disk that the user wants to see the menu of.</summary>
/// <param name="Type">The type whose items the menu has beside those of all things of this sort; null when it has none.</param>
/// <param name="LeadsTo">What a shortcut leads to: Windows adds the commands for that. Null for anything else.</param>
/// <param name="IsGuessed">True when only the path was asked, and not the disk.</param>
public sealed record ClickedThing(string Path, ClickedKind Kind, FileType? Type, ClickedThing? LeadsTo = null, bool IsGuessed = false)
{
    /// <summary>As Explorer shows it, but always with the extension.</summary>
    public string Name => System.IO.Path.GetFileName(Path) is { Length: > 0 } name ? name : Path;
}
