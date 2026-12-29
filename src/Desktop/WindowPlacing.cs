using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

using System.Drawing;
using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.Settings;

using Windows.Graphics;

using WinRT;

namespace WinContextMenuEditor.Desktop;

/// <summary>Opens the window where it was closed.</summary>
internal static unsafe partial class WindowPlacing
{
    private const uint RestoresToMaximized = 2; // WPF_RESTORETOMAXIMIZED
    private const double Unit = 96;

    private static readonly Size AtFirst = new(1200, 1010);
    private static readonly Size Smallest = new(480, 400);

    /// <summary>To be called before the window is shown: afterwards it would move before the eyes.</summary>
    /// <param name="place">Null to leave the place to Windows.</param>
    [DynamicWindowsRuntimeCast(typeof(OverlappedPresenter))]
    public static void Put(AppWindow window, WindowPlace? place)
    {
        if (place is not null)
        {
            var bounds = place.On(ScreensFrom(window), Smallest);
            window.Move(new PointInt32(bounds.Left, bounds.Top));

            // On its way to a screen of another scale Windows has changed the size.
            window.Resize(new SizeInt32(bounds.Width, bounds.Height));
        }

        // The content knows the scale of its screen only once it is shown.
        var scale = ScaleOf(window);
        if (place is null)
        {
            var room = DisplayArea.GetFromWindowId(window.Id, DisplayAreaFallback.Nearest).WorkArea;
            window.Resize(new SizeInt32(Math.Min((int)(AtFirst.Width * scale), room.Width), Math.Min((int)(AtFirst.Height * scale), room.Height)));
        }

        if (window.Presenter is OverlappedPresenter presenter)
            (presenter.PreferredMinimumWidth, presenter.PreferredMinimumHeight) = ((int)(Smallest.Width * scale), (int)(Smallest.Height * scale));
    }

    [DynamicWindowsRuntimeCast(typeof(OverlappedPresenter))]
    public static void Show(Window window, WindowPlace? place)
    {
        if (place is { IsMaximized: true } && window.AppWindow.Presenter is OverlappedPresenter presenter)
            presenter.Maximize();
        window.Activate();
    }

    public static WindowPlace Of(AppWindow window)
    {
        var placement = new Placement { Length = sizeof(Placement) };
        GetWindowPlacement(Win32Interop.GetWindowFromWindowId(window.Id), ref placement);
        var isMaximized = placement.State is WindowState.Maximized || (placement.State is WindowState.Minimized && (placement.Flags & RestoresToMaximized) != 0);

        // One that is snapped to an edge comes back there, and not where it was before.
        var bounds = isMaximized || placement.State is WindowState.Minimized
            ? OnScreen(Rectangle.FromLTRB(placement.Left, placement.Top, placement.Right, placement.Bottom))
            : new Rectangle(window.Position.X, window.Position.Y, window.Size.Width, window.Size.Height);
        return WindowPlace.Of(bounds, ScaleOf(window), isMaximized);
    }

    /// <summary>Windows counts what a window goes back to from where the taskbar leaves room, and everything else from the edge of the screen.</summary>
    private static Rectangle OnScreen(Rectangle bounds)
    {
        var area = DisplayArea.GetFromRect(new RectInt32(bounds.X, bounds.Y, bounds.Width, bounds.Height), DisplayAreaFallback.Nearest);
        bounds.Offset(area.WorkArea.X - area.OuterBounds.X, area.WorkArea.Y - area.OuterBounds.Y);
        return bounds;
    }

    private static List<Screen> ScreensFrom(AppWindow window)
    {
        List<DisplayArea> areas = [DisplayArea.GetFromWindowId(window.Id, DisplayAreaFallback.Nearest)];
        var all = DisplayArea.FindAll();
        for (var i = 0; i < all.Count; i++) // its enumerator fails
        {
            if (all[i].DisplayId.Value != areas[0].DisplayId.Value)
                areas.Add(all[i]);
        }

        return areas.ConvertAll(area => new Screen(
            new Rectangle(area.WorkArea.X, area.WorkArea.Y, area.WorkArea.Width, area.WorkArea.Height),
            GetDpiForMonitor(Win32Interop.GetMonitorFromDisplayId(area.DisplayId), 0, out var dpi, out _) == 0 ? dpi / Unit : ScaleOf(window)));
    }

    private static double ScaleOf(AppWindow window) => GetDpiForWindow(Win32Interop.GetWindowFromWindowId(window.Id)) / Unit;

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetDpiForWindow(nint window);

    [LibraryImport("shcore.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetDpiForMonitor(nint monitor, int kind, out uint x, out uint y);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowPlacement(nint window, ref Placement placement);

    private enum WindowState : uint
    {
        Normal = 1, // SW_SHOWNORMAL
        Minimized = 2,
        Maximized = 3,
    }

    /// <summary>WINDOWPLACEMENT</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Placement
    {
        public int Length;
        public uint Flags;
        public WindowState State;
        public int MinimizedX;
        public int MinimizedY;
        public int MaximizedX;
        public int MaximizedY;
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
