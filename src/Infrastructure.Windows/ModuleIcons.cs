using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Infrastructure.Windows;

public sealed partial class ModuleIcons : IModuleIcons
{
    public IconPixels? Load(ModuleIcon icon, int size)
    {
        ArgumentNullException.ThrowIfNull(icon);

        if (PrivateExtractIconsW(icon.File, icon.Index, size, size, out var handle, out _, 1, 0) != 1 || handle == 0)
            return null;

        try
        {
            return PixelsOf(handle, size);
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    private static IconPixels? PixelsOf(nint icon, int size)
    {
        if (!GetIconInfo(icon, out var info))
            return null;

        var screen = GetDC(0);
        try
        {
            // An icon without colors keeps both of its masks in one bitmap; Windows 11 has no menu that shows one.
            if (info.Color == 0 || BitsOf(screen, info.Color, size) is not { } pixels)
                return null;

            if (!HasOpacity(pixels) && BitsOf(screen, info.Mask, size) is { } mask)
                TakeOpacityFrom(mask, pixels);

            MultiplyByOpacity(pixels);
            return new IconPixels(size, size, pixels);
        }
        finally
        {
            _ = ReleaseDC(0, screen);
            DeleteObject(info.Color);
            DeleteObject(info.Mask);
        }
    }

    private static byte[]? BitsOf(nint screen, nint bitmap, int size)
    {
        var header = new BitmapInfoHeader
        {
            Size = Marshal.SizeOf<BitmapInfoHeader>(),
            Width = size,
            Height = -size, // rows from the top
            Planes = 1,
            BitCount = 32,
        };
        var pixels = new byte[size * size * 4];
        return GetDIBits(screen, bitmap, 0, (uint)size, pixels, ref header, 0) == size ? pixels : null;
    }

    private static bool HasOpacity(byte[] pixels)
    {
        for (var i = 3; i < pixels.Length; i += 4)
        {
            if (pixels[i] != 0)
                return true;
        }

        return false;
    }

    /// <summary>An icon of the old kind has no opacity of its own: its mask is black where the icon shows.</summary>
    private static void TakeOpacityFrom(byte[] mask, byte[] pixels)
    {
        for (var i = 0; i < pixels.Length; i += 4)
            pixels[i + 3] = mask[i] == 0 ? byte.MaxValue : (byte)0;
    }

    private static void MultiplyByOpacity(byte[] pixels)
    {
        for (var i = 0; i < pixels.Length; i += 4)
        {
            var opacity = pixels[i + 3];
            pixels[i] = (byte)(pixels[i] * opacity / byte.MaxValue);
            pixels[i + 1] = (byte)(pixels[i + 1] * opacity / byte.MaxValue);
            pixels[i + 2] = (byte)(pixels[i + 2] * opacity / byte.MaxValue);
        }
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint PrivateExtractIconsW(string file, int index, int width, int height, out nint icon, out uint id, uint count, uint flags);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetIconInfo(nint icon, out IconInfo info);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint icon);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetDC(nint window);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int ReleaseDC(nint window, nint context);

    [LibraryImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetDIBits(nint context, nint bitmap, uint start, uint lines, [Out] byte[] bits, ref BitmapInfoHeader info, uint usage);

    [LibraryImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(nint handle);

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo
    {
        public int IsIcon;
        public int HotspotX;
        public int HotspotY;
        public nint Mask;
        public nint Color;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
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
