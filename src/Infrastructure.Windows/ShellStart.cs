using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.ModernMenu;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>Starts what a command of the user starts, the same way for the modern menu and for a trial of it.</summary>
public static partial class ShellStart
{
    private const uint WaitUntilStarted = 0x00000100; // SEE_MASK_NOASYNC: the process this runs in may end right after it
    private const uint TellProcess = 0x00000040; // SEE_MASK_NOCLOSEPROCESS
    private const uint NoMessage = 0x00000400; // SEE_MASK_FLAG_NO_UI

    /// <summary>Starts them one after another. The first that does not start is the last: Windows tells the user why, once.</summary>
    /// <param name="window">What Windows says and asks is shown before it. Without one a question may be left behind another window.</param>
    public static void All(IEnumerable<Launch> launches, nint window)
    {
        ArgumentNullException.ThrowIfNull(launches);

        foreach (var launch in launches)
        {
            if (!TryStart(launch, window, WaitUntilStarted, out _, out _))
                return;
        }
    }

    /// <summary>Starts one without a word to the user.</summary>
    /// <param name="process">To be closed by the caller; 0 when Windows has handed it to a program that was there, or does not tell.</param>
    /// <returns>The error of Windows; 0 when it was started.</returns>
    internal static int Quietly(Launch launch, nint window, out nint process) =>
        TryStart(launch, window, WaitUntilStarted | TellProcess | NoMessage, out process, out var error) ? 0 : error;

    private static unsafe bool TryStart(Launch command, nint window, uint mask, out nint process, out int error)
    {
        // Of a batch file that is gone cmd would tell in a window that closes at once. Asked for the file itself, Windows tells the user.
        var launch = Path.IsPathFullyQualified(command.Program) && !File.Exists(command.Program) ? command : command.AsStarted;
        fixed (char* program = launch.Program, arguments = launch.Arguments, folder = launch.Folder, verb = launch.AsAdministrator ? "runas" : null)
        {
            var info = new ShellExecuteInfo
            {
                Size = sizeof(ShellExecuteInfo),
                Mask = mask,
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
            var isStarted = ShellExecuteExW(ref info);
            (process, error) = (info.Process, isStarted ? 0 : Marshal.GetLastPInvokeError());
            return isStarted;
        }
    }

    [LibraryImport("shell32.dll", SetLastError = true)]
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
