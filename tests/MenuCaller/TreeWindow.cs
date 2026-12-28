using System.Runtime.InteropServices;

namespace WinContextMenuEditor.MenuCaller;

/// <summary>A window like the tree beside a folder.</summary>
internal static partial class TreeWindow
{
    private const nint MessageOnly = -3; // HWND_MESSAGE

    public static unsafe nint Open()
    {
        fixed (char* name = "NamespaceTreeControl")
        {
            var tree = new WindowClass { Procedure = NativeLibrary.GetExport(NativeLibrary.Load("user32.dll"), "DefWindowProcW"), Name = name };
            _ = RegisterClassW(ref tree);
            return CreateWindowExW(0, name, null, 0, 0, 0, 0, 0, MessageOnly, 0, 0, 0);
        }
    }

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial ushort RegisterClassW(ref WindowClass windowClass);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static unsafe partial nint CreateWindowExW(
        uint extendedStyle, char* className, char* title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct WindowClass
    {
        public uint Style;
        public nint Procedure;
        public int ClassExtra, WindowExtra;
        public nint Instance, Icon, Cursor, Background;
        public char* MenuName;
        public char* Name;
    }
}
