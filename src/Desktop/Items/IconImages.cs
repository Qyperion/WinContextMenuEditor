using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

using System.Runtime.InteropServices.WindowsRuntime;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>Turns the icons of items into images. Many items share one icon, so each is loaded once.</summary>
internal sealed class IconImages(IModuleIcons icons)
{
    private readonly Dictionary<(IconSource Source, int Size, bool IsOnLight), Task<ImageSource?>> _images = [];

    /// <summary>Call it in the thread of the window; the files are read outside of it.</summary>
    /// <param name="size">In pixels of the screen, so that nothing is scaled when it is shown.</param>
    /// <returns>Null when there is no such icon.</returns>
    public Task<ImageSource?> LoadAsync(IconSource source, int size, bool isOnLight)
    {
        if (!_images.TryGetValue((source, size, isOnLight), out var image))
            _images[(source, size, isOnLight)] = image = Load(source, size, isOnLight);

        return image;
    }

    private async Task<ImageSource?> Load(IconSource source, int size, bool isOnLight)
    {
        if (source is ImageIcon picture)
            return new BitmapImage { DecodePixelWidth = size, UriSource = new Uri((isOnLight ? picture.FileOnLight : null) ?? picture.File) };

        return source is ModuleIcon module && await Task.Run(() => icons.Load((isOnLight ? null : module.OnDark) ?? module, size)) is { } pixels ? Of(pixels) : null;
    }

    public static ImageSource Of(IconPixels pixels)
    {
        var image = new WriteableBitmap(pixels.Width, pixels.Height);
        pixels.Bgra.CopyTo(image.PixelBuffer);
        return image;
    }
}
