using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.ModernMenu;

namespace WinContextMenuEditor.ExplorerCommand;

internal static partial class Programs
{
    private const uint WaitUntilStarted = 0x00000100; // SEE_MASK_NOASYNC: the process this runs in may end right after it

    /// <summary>Starts them one after another. The first that does not start is the last: Windows tells the user why, once.</summary>
    /// <param name="window">What Windows says and asks is shown before it. Without one a question may be left behind another window.</param>
    public static unsafe void Start(IEnumerable<Launch> launches, nint window)
    {
        foreach (var command in launches)
        {
            // Of a batch file that is gone cmd would tell in a window that closes at once. Asked for the file itself, Windows tells the user.
            var launch = Path.IsPathFullyQualified(command.Program) && !File.Exists(command.Program) ? command : command.AsStarted;
            fixed (char* program = launch.Program, arguments = launch.Arguments, folder = launch.Folder, verb = launch.AsAdministrator ? "runas" : null)
            {
                var info = new ShellExecuteInfo
                {
                    Size = sizeof(ShellExecuteInfo),
                    Mask = WaitUntilStarted,
                    Window = window,
                    Verb = verb,
                    File = program,
                    Parameters = arguments,
                    Directory = folder,
                    Show = launch.Window switch
                    {
                        CommandWindow.Hidden => 0, // SW_HIDE
                        CommandWindow.Minimized => 2, // SW_SHOWMINIMIZED
                        CommandWindow.Maximized => 3, // SW_SHOWMAXIMIZED
                        _ => 1, // SW_SHOWNORMAL
                    },
                };
                if (!ShellExecuteExW(ref info))
                    return;
            }
        }
    }

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShellExecuteExW(ref ShellExecuteInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct ShellExecuteInfo
    {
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
