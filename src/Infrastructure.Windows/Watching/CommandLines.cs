using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WinContextMenuEditor.Infrastructure.Windows.Watching;

/// <summary>Tells what a process was started with, which is all that sets the icon apart from the window.</summary>
internal static unsafe partial class CommandLines
{
    private const int CommandLine = 60; // ProcessCommandLineInformation

    /// <returns>Null when it cannot be told.</returns>
    /// <exception cref="InvalidOperationException">The process has ended.</exception>
    /// <exception cref="System.ComponentModel.Win32Exception">This process has no rights over it.</exception>
    public static string? Of(Process process)
    {
        _ = NtQueryInformationProcess(process.Handle, CommandLine, null, 0, out var length);
        if (length <= sizeof(Text))
            return null;

        var buffer = new byte[length];
        fixed (byte* start = buffer)
        {
            return NtQueryInformationProcess(process.Handle, CommandLine, start, length, out _) == 0 && (Text*)start is var text
                ? new string(text->Start, 0, text->Length / sizeof(char)).TrimEnd()
                : null;
        }
    }

    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int NtQueryInformationProcess(nint process, int kind, void* information, int length, out int needed);

    /// <summary>UNICODE_STRING</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Text
    {
        public ushort Length;
        public ushort Room;
        public char* Start;
    }
}
