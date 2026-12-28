using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.ModernMenu;

/// <param name="Place">A file, a folder or a drive; for the empty space, whose space it is.</param>
public readonly record struct SelectedItem(string Path, MenuPlace Place);

/// <summary>What the menu is opened for.</summary>
/// <param name="Items">The folder itself when its empty space was clicked. Of many items a menu looks at the first ones only, so as
/// not to be waited for.</param>
/// <param name="Count">How many there are.</param>
public sealed record Selection(IReadOnlyList<SelectedItem> Items, int Count)
{
    public bool IsBackground => Items is [{ Place.IsBackground: true }];

    /// <summary>True for the desktop itself and for what lies on it.</summary>
    public bool IsOnDesktop { get; init; }

    public static MenuPlace PlaceOf(string path, bool isFolder)
    {
        ArgumentNullException.ThrowIfNull(path);

        return !isFolder ? MenuPlace.AllFiles : path is [_, ':', '\\'] ? MenuPlace.Drive : MenuPlace.Directory;
    }
}
