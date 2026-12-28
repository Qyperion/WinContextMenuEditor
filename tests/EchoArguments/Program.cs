using System.Runtime.InteropServices;

using WinContextMenuEditor.EchoArguments;

// Written aside first: whoever waits for the file must not read a part of it.
var starts = Path.Combine(AppContext.BaseDirectory, "starts");
var file = Directory.Exists(starts)
    // Of several programs each tells of itself, and where it was started too.
    ? Path.Combine(starts, $"{DateTime.UtcNow.Ticks:x16}-{Environment.ProcessId}.txt")
    : Path.Combine(AppContext.BaseDirectory, "arguments.txt");
if (args is ["--window"])
    args = [.. args, $"{Window.Asked}"];
if (args is [.., "--rights"])
    args = [.. args, $"{Environment.IsPrivilegedProcess}", Environment.GetEnvironmentVariable("WINCONTEXTMENUEDITOR_TEST") ?? ""];
File.WriteAllLines(file + ".new", Directory.Exists(starts) ? [Environment.CurrentDirectory, .. args] : args);
File.Move(file + ".new", file, overwrite: true);

namespace WinContextMenuEditor.EchoArguments
{
    internal static partial class Window
    {
        private const int UsesShow = 1; // STARTF_USESHOWWINDOW
        private const int Usual = 1; // SW_SHOWNORMAL

        /// <summary>How whoever started this program wants its window to look.</summary>
        public static int Asked
        {
            get
            {
                GetStartupInfoW(out var info);
                return (info.Flags & UsesShow) != 0 ? info.Show : Usual;
            }
        }

        [LibraryImport("kernel32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static partial void GetStartupInfoW(out StartupInfo info);

        [StructLayout(LayoutKind.Sequential)]
        private struct StartupInfo
        {
            public int Size;
            public nint Reserved;
            public nint Desktop;
            public nint Title;
            public int X;
            public int Y;
            public int Width;
            public int Height;
            public int Columns;
            public int Rows;
            public int Fill;
            public int Flags;
            public short Show;
            public short MoreSize;
            public nint More;
            public nint Input;
            public nint Output;
            public nint Error;
        }
    }
}
