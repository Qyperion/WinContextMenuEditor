using Microsoft.Win32;

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Infrastructure.Windows;

public sealed partial class WindowsShell : IShell
{
    private const string RegistryEditorState = @"Software\Microsoft\Windows\CurrentVersion\Applets\Regedit";
    private const int CancelledByUser = 1223;
    private const int AssociationsChanged = 0x08000000; // SHCNE_ASSOCCHANGED

    private static readonly string WindowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    /// <remarks>The editor takes no key as an argument: it opens at the one it was closed at.</remarks>
    public void OpenRegistryEditor(RegistryLocation key)
    {
        ArgumentNullException.ThrowIfNull(key);

        try
        {
            using var state = Registry.CurrentUser.CreateSubKey(RegistryEditorState);
            state.SetValue("LastKey", key.FullName);
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or SecurityException)
        {
            throw new IOException(exception.Message, exception);
        }

        // A second window: the first, if there is one, would only come to the front and stay at its key.
        Start(new ProcessStartInfo(Path.Combine(WindowsFolder, "regedit.exe"), "/m") { UseShellExecute = true });
    }

    public void ShowInFolder(string file)
    {
        // Explorer opens some other folder when the file is gone.
        if (!File.Exists(file))
            throw new FileNotFoundException(message: null, file);

        Start(new ProcessStartInfo(Path.Combine(WindowsFolder, "explorer.exe"), $"/select,\"{file}\""));
    }

    public void OpenFolder(string folder)
    {
        if (!Directory.Exists(folder))
            throw new FileNotFoundException(message: null, folder);

        Start(new ProcessStartInfo(Path.Combine(WindowsFolder, "explorer.exe"), $"\"{folder}\""));
    }

    public unsafe void ShowProperties(string file)
    {
        fixed (char* verb = "properties", path = file)
        {
            var request = new ShellRequest
            {
                Size = sizeof(ShellRequest),
                Mask = ShellRequest.InvokeByItem | ShellRequest.NoMessages,
                Verb = verb,
                File = path,
                Show = ShellRequest.ShowNormal,
            };
            if (!ShellExecuteExW(ref request))
                throw new IOException(new Win32Exception().Message);
        }
    }

    public void OpenLink(Uri link)
    {
        ArgumentNullException.ThrowIfNull(link);

        Start(new ProcessStartInfo(link.AbsoluteUri) { UseShellExecute = true });
    }

    public unsafe string? PickIcon(nint window, string current)
    {
        const int longestPath = 1024;

        var (file, index) = current.LastIndexOf(',') is > 0 and var comma && int.TryParse(current.AsSpan(comma + 1), CultureInfo.InvariantCulture, out var number)
            ? (current[..comma], number)
            : (current, 0);
        if (file.Length is 0 or >= longestPath)
            file = @"%SystemRoot%\System32\imageres.dll";

        Span<char> path = stackalloc char[longestPath];
        path.Clear();
        file.CopyTo(path);
        fixed (char* start = path)
        {
            if (PickIconDlg(window, start, longestPath, ref index) == 0)
                return null;
        }

        return string.Create(CultureInfo.InvariantCulture, $"{path[..path.IndexOf('\0')]},{index}");
    }

    public void AnnounceMenusChanged() => SHChangeNotify(AssociationsChanged, 0, 0, 0);

    public void RestartExplorer() => ExplorerRestart.Run();

    private static void Start(ProcessStartInfo start)
    {
        try
        {
            Process.Start(start)?.Dispose();
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == CancelledByUser)
        {
            // The user answered no to the question for administrator rights: nothing went wrong.
        }
        catch (Win32Exception exception)
        {
            throw new IOException(exception.Message, exception);
        }
    }

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial void SHChangeNotify(int change, uint flags, nint first, nint second);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static unsafe partial int PickIconDlg(nint window, char* path, uint length, ref int index);

    [LibraryImport("shell32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShellExecuteExW(ref ShellRequest request);

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct ShellRequest
    {
        public const uint InvokeByItem = 0x0000000C;
        public const uint NoMessages = 0x00000400;
        public const int ShowNormal = 1;

        public int Size;
        public uint Mask;
        public nint Window;
        public char* Verb;
        public char* File;
        public char* Parameters;
        public char* Directory;
        public int Show;
        public nint Instance;
        public nint ItemList;
        public char* Class;
        public nint ClassKey;
        public uint HotKey;
        public nint Icon;
        public nint Process;
    }
}
