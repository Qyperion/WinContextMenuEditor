using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.SystemAccess;

/// <summary>What the app asks of the programs of Windows. Each method fails with an <see cref="IOException"/> when Windows refuses, or
/// a <see cref="FileNotFoundException"/> when the file or folder is gone.</summary>
public interface IShell
{
    void OpenRegistryEditor(RegistryLocation key);

    /// <summary>Opens the folder of the file with the file selected.</summary>
    void ShowInFolder(string file);

    void OpenFolder(string folder);

    /// <summary>To be called from the thread of a window.</summary>
    void ShowProperties(string file);

    void OpenLink(Uri link);

    /// <summary>Lets the user choose an icon in the dialog of Windows. To be called from the thread of the window.</summary>
    /// <param name="window">The window the dialog lies over.</param>
    /// <param name="current">The icon to start from, as <c>file,index</c>; empty for the icons of Windows.</param>
    /// <returns>The chosen icon in the same form; null when the user chose none.</returns>
    string? PickIcon(nint window, string current);

    /// <summary>Tells Explorer to read the menus anew.</summary>
    void AnnounceMenusChanged();

    /// <summary>Ends Explorer and starts it again. Its open windows close.</summary>
    void RestartExplorer();
}
