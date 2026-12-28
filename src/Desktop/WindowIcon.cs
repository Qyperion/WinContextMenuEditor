using Microsoft.UI;
using Microsoft.UI.Windowing;

using System.Runtime.InteropServices;

namespace WinContextMenuEditor.Desktop;

/// <summary>Gives a window the icon of the program. Without it WinUI shows one of its own in the title, on the taskbar and under Alt+Tab.</summary>
internal static partial class WindowIcon
{
    private const nint OfProgram = 32512; // the number the compiler gives it
    private const uint Icon = 1; // IMAGE_ICON
    private const int LargeWidth = 11; // SM_CXICON
    private const int SmallWidth = 49; // SM_CXSMICON

    /// <summary>To be called once for a window: it needs the icons for as long as it is there.</summary>
    public static void Set(AppWindow window)
    {
        var dpi = GetDpiForWindow(Win32Interop.GetWindowFromWindowId(window.Id));
        if (Load(SmallWidth, dpi) is { } small)
            window.SetTitleBarIcon(small);
        if (Load(LargeWidth, dpi) is { } large)
            window.SetTaskbarIcon(large);
    }

    private static IconId? Load(int width, uint dpi)
    {
        var size = GetSystemMetricsForDpi(width, dpi);
        return LoadImageW(GetModuleHandleW(0), OfProgram, Icon, size, size, 0) is var icon and not 0 ? Win32Interop.GetIconIdFromIcon(icon) : null;
    }

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetDpiForWindow(nint window);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetSystemMetricsForDpi(int index, uint dpi);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint LoadImageW(nint module, nint name, uint type, int width, int height, uint flags);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetModuleHandleW(nint name);
}
