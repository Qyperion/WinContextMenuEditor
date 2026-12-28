using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Infrastructure.Windows.Looks;

/// <summary>The pictures beside the items of a classic menu.</summary>
internal static unsafe partial class MenuBitmaps
{
    /// <summary>The numbers below it are no pictures but names of those Windows has itself.</summary>
    private const nint LastOfWindows = 11; // HBMMENU_POPUP_MINIMIZE

    private const int Largest = 256;

    public static IconPixels? Read(nint bitmap)
    {
        Bitmap info;
        if (bitmap is >= -1 and <= LastOfWindows || GetObjectW(bitmap, sizeof(Bitmap), &info) == 0 || info.Width is <= 0 or > Largest || info.Height is 0 or > Largest or < -Largest)
            return null;

        var (width, height) = (info.Width, Math.Abs(info.Height));
        var pixels = new byte[width * height * 4];
        var header = new BitmapHeader { Size = sizeof(BitmapHeader), Width = width, Height = -height, Planes = 1, BitCount = 32 };
        var screen = GetDC(0);
        try
        {
            fixed (byte* start = pixels)
            {
                if (GetDIBits(screen, bitmap, 0, (uint)height, start, &header, 0) != height)
                    return null;
            }
        }
        finally
        {
            _ = ReleaseDC(0, screen);
        }

        // Without a value for the opacity it is one of the old kind, and none of it is transparent.
        if (!pixels.Where((_, index) => index % 4 == 3).Any(opacity => opacity != 0))
        {
            for (var index = 3; index < pixels.Length; index += 4)
                pixels[index] = byte.MaxValue;
        }

        return new IconPixels(width, height, pixels);
    }

    [LibraryImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetObjectW(nint handle, int size, void* information);

    [LibraryImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetDIBits(nint context, nint bitmap, uint start, uint lines, byte* bits, BitmapHeader* info, uint usage);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetDC(nint window);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int ReleaseDC(nint window, nint context);

    /// <summary>BITMAP</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Bitmap
    {
        public int Type;
        public int Width;
        public int Height;
        public int WidthBytes;
        public short Planes;
        public short BitsPixel;
        public nint Bits;
    }

    /// <summary>BITMAPINFOHEADER</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapHeader
    {
        public int Size;
        public int Width;
        public int Height;
        public short Planes;
        public short BitCount;
        public int Compression;
        public int SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public int ColorsUsed;
        public int ColorsImportant;
    }
}
