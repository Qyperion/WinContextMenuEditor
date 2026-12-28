using System.ComponentModel;
using System.Runtime.InteropServices;

using WinContextMenuEditor.Infrastructure.Windows.Watching;

namespace WinContextMenuEditor.Elevation;

/// <summary>Hears when Windows or an installer wants the helper to end. Whoever installs a newer version has every program closed that holds the files of the app, and
/// none at all when one of them has no window to be asked by.</summary>
/// <remarks>Windows lets no program with fewer rights send such a message.</remarks>
internal static partial class EndRequests
{
    /// <summary>What others find the window by.</summary>
    public const string WindowName = "WinContextMenuEditor.Elevation";

    private const uint AskToEnd = 0x0011; // WM_QUERYENDSESSION
    private const uint End = 0x0016; // WM_ENDSESSION

    /// <summary>Listens on a thread of its own.</summary>
    /// <param name="end">Ends the process. It may take as long as a change that is under way.</param>
    public static void Listen(Action end) => new Thread(() => Run(end)) { IsBackground = true, Name = WindowName }.Start();

    private static void Run(Action end)
    {
        try
        {
            using var window = new MessageWindow(WindowName, hearsAll: true, (message, first, _) =>
            {
                if (message is End && first != 0)
                    end();
                return message is AskToEnd ? 1 : null;
            });
            while (GetMessageW(out var message, 0, 0, 0) > 0)
                DispatchMessageW(in message);
        }
        catch (Win32Exception)
        {
            // The helper does its work without a window as well.
        }
    }

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetMessageW(out Message message, nint window, uint first, uint last);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint DispatchMessageW(in Message message);

    /// <summary>MSG</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Id;
        public nint First;
        public nint Second;
        public uint Time;
        public int X;
        public int Y;
    }
}
