using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Browsing;

/// <summary>What the user clicks with the right button.</summary>
public enum ClickTarget
{
    Files,
    Folders,
    FolderBackground,
    Desktop,
    Drives,
    ThisPC,
    RecycleBin,
    Libraries,

    /// <summary>Nothing is clicked: something is dragged with the right button.</summary>
    Dragging,
}

public static class ClickTargets
{
    extension(ClickTarget target)
    {
        /// <summary>Windows puts a menu together from several places, so one item may be in the menus of several targets: a drive
        /// has its own commands and those of all folders.</summary>
        public bool Shows(MenuItem item)
        {
            ArgumentNullException.ThrowIfNull(item);

            var isOfDragging = item.Menu is MenuKind.Dragging;
            if (isOfDragging || target is ClickTarget.Dragging)
                return isOfDragging && target is ClickTarget.Dragging;

            return item.Places.Any(place => target.Shows(place));
        }

        /// <summary>True when what is registered for the place is in the menu of the target.</summary>
        public bool Shows(MenuPlace place)
        {
            ArgumentNullException.ThrowIfNull(place);

            return PlacesOf(target).Contains(place) || (place.IsFileType && target == (place.IsKindOfFolder ? ClickTarget.Folders : ClickTarget.Files));
        }

        /// <summary>The place that is about this target and nothing else.</summary>
        public MenuPlace MainPlace => PlacesOf(target)[0];
    }

    private static MenuPlace[] PlacesOf(ClickTarget target) => target switch
    {
        ClickTarget.Files => [MenuPlace.AllFiles, MenuPlace.AllObjects],
        ClickTarget.Folders => [MenuPlace.Directory, MenuPlace.Folder, MenuPlace.AllObjects],
        ClickTarget.FolderBackground => [MenuPlace.DirectoryBackground],
        ClickTarget.Desktop => [MenuPlace.DesktopBackground, MenuPlace.DirectoryBackground],
        ClickTarget.Drives => [MenuPlace.Drive, MenuPlace.Folder],
        ClickTarget.ThisPC => [MenuPlace.ThisPC, MenuPlace.Folder],
        ClickTarget.RecycleBin => [MenuPlace.RecycleBin, MenuPlace.Folder],
        ClickTarget.Dragging => [MenuPlace.Directory],
        ClickTarget.Libraries => [MenuPlace.LibraryFolder, MenuPlace.UserLibraryFolder, MenuPlace.LibraryBackground, MenuPlace.Folder],
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, message: null),
    };
}
