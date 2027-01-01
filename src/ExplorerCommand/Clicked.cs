using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows.Com;

using IServiceProvider = WinContextMenuEditor.Infrastructure.Windows.Com.IServiceProvider;

namespace WinContextMenuEditor.ExplorerCommand;

/// <summary>Finds out what the menu is opened for. Nothing here asks a disk: the shell has the paths and the attributes in the items it
/// hands over.</summary>
internal static partial class Clicked
{
    private const uint FileSystemPath = 0x80058000; // SIGDN_FILESYSPATH
    private const uint IsFolder = 0x20000000; // SFGAO_FOLDER
    private const uint IsStream = 0x00400000; // SFGAO_STREAM, which an archive has as well: it is a file all the same, also when it is open like a folder

    private const string Untold = "?"; // no window class is called so

    private static readonly Guid View = typeof(IFolderView).GUID;
    private static readonly Guid TopLevelBrowser = new("4C96BE40-915C-11CF-99D3-00AA004AE837");

    /// <summary>How long a menu may wait for the paths of its items. They come from another process, one at a time.</summary>
    private static readonly TimeSpan LongestLook = TimeSpan.FromMilliseconds(40);

    /// <param name="items">What Explorer gives; 0 for the empty space of a folder while the menu is being opened. Another program may give an array with nothing
    /// in it.</param>
    /// <param name="isWhole">True to take all items however long it takes.</param>
    /// <param name="isSpace">True when the menu was opened for an empty space: once a command is chosen, Explorer gives the folder in
    /// its place.</param>
    /// <returns>Null when something is not on a disk, such as "This PC" or what is in an archive.</returns>
    public static Selection? Find(nint items, nint site, bool isWhole, bool isSpace)
    {
        if (items == 0)
            return SpaceOf(site);

        return ComCalls.Ask<IShellItemArray, Selection>(items, array =>
        {
            if (array.GetCount(out var count) != ComCalls.Ok)
                return null;
            if (count == 0)
                return SpaceOf(site);

            List<SelectedItem> found = [];
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (var index = 0u; index < count && (isWhole || index == 0 || clock.Elapsed < LongestLook); index++)
            {
                if (array.GetItemAt(index, out var item) != ComCalls.Ok || ComCalls.Take<IShellItem, SelectedItem?>(item, Read) is not { } read)
                    return null;

                found.Add(read);
            }

            return isSpace && found is [var only] ? SpaceOf(only, site) : new Selection(found, (int)count) { IsOnDesktop = IsOfDesktop(site) };
        });
    }

    /// <summary>The window that what Windows asks and tells belongs to, once a command is chosen.</summary>
    /// <returns>0 when nobody tells it.</returns>
    public static nint WindowOf(nint site) =>
        ComCalls.Ask<IOleWindow, nint>(site, owner => owner.GetWindow(out var window) == ComCalls.Ok ? window : 0) is not 0 and var found ? found : TopWindowOf(site);

    /// <summary>True for the classic menu. Windows puts the commands of packages into it as well, but there the user has commands of
    /// their own for it.</summary>
    /// <param name="isAskedInItsOrder">True when the menu wanted to know anything else before the state.</param>
    public static bool IsInClassicMenu(nint site, bool isAskedInItsOrder)
    {
        // The site of the modern menu does not know that question at all. That of the tree beside a folder tells its window in either menu, and those of the classic menu in newer versions
        // of Windows and of the file manager Files know the question and refuse to answer it. There only the order of the questions is not the same.
        var window = ComCalls.Ask<IOleWindow, string>(site, owner => owner.GetWindow(out var handle) == ComCalls.Ok ? ClassOf(handle) : Untold);
        return window is not null && (isAskedInItsOrder || window is not ("NamespaceTreeControl" or Untold));
    }

    private static SelectedItem? Read(IShellItem item) =>
        PathOf(item) is { } path && item.GetAttributes(IsFolder | IsStream, out var attributes) >= 0
            ? new SelectedItem(path, Selection.PlaceOf(path, isFolder: (attributes & (IsFolder | IsStream)) == IsFolder))
            : null;

    private static string? PathOf(IShellItem item) => item.GetDisplayName(FileSystemPath, out var name) == ComCalls.Ok ? ComCalls.TakeText(name) : null;

    /// <summary>The empty space of the folder that is open.</summary>
    private static Selection? SpaceOf(nint site) => ComCalls.Ask<IServiceProvider, SelectedItem?>(site, services =>
        services.QueryService(View, View, out var view) != ComCalls.Ok ? null : ComCalls.Take<IFolderView, SelectedItem?>(view, shown =>
            shown.GetFolder(typeof(IShellItem).GUID, out var folder) != ComCalls.Ok ? null : ComCalls.Take<IShellItem, SelectedItem?>(folder, Read)))
                is { } folder ? SpaceOf(folder, site) : null;

    /// <returns>Null for an archive: it can be open too, but it is no folder a program could work in.</returns>
    private static Selection? SpaceOf(SelectedItem folder, nint site)
    {
        if (folder.Place == MenuPlace.AllFiles)
            return null;

        var isOnDesktop = IsOfDesktop(site);
        return new Selection(new[] { folder with { Place = isOnDesktop ? MenuPlace.DesktopBackground : MenuPlace.DirectoryBackground } }, 1) { IsOnDesktop = isOnDesktop };
    }

    /// <summary>The desktop is told from a window with the folder of the desktop by the window it is in.</summary>
    private static bool IsOfDesktop(nint site) => TopWindowOf(site) is not 0 and var window && ClassOf(window) is "Progman" or "WorkerW";

    private static nint TopWindowOf(nint site) => ComCalls.Ask<IServiceProvider, nint>(site, services =>
        services.QueryService(TopLevelBrowser, typeof(IOleWindow).GUID, out var browser) != ComCalls.Ok ? 0 : ComCalls.Take<IOleWindow, nint>(browser, window =>
            window.GetWindow(out var handle) == ComCalls.Ok ? handle : 0));

    private static string ClassOf(nint window)
    {
        var name = new char[64];
        return new string(name, 0, GetClassNameW(window, name, name.Length));
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetClassNameW(nint window, [Out] char[] name, int length);
}
