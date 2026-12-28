using System.Buffers.Binary;

using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <param name="path">The folder of the icons.</param>
public sealed class AppIcons(string path) : IAppIcons
{
    private const int HeadLength = 22;
    private const int Largest = 256;

    private static ReadOnlySpan<byte> StartOfPng => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0d, 0x0a, 0x1a, 0x0a];

    /// <summary>The folder of this app in the profile of the user.</summary>
    public static AppIcons OfUser { get; } = new(Path.Combine(AppFolder.OfUser, "icons"));

    public KeptIcon? Keep(AppPicture picture)
    {
        ArgumentNullException.ThrowIfNull(picture);

        try
        {
            var (onLight, onDark) = (File.ReadAllBytes(picture.Image.FileOnLight ?? picture.Image.File), File.ReadAllBytes(picture.Image.File));
            return IconOf(onLight) is { } icon && IconOf(onDark) is { } other
                ? new KeptIcon(Write(picture.Id, icon), onDark.AsSpan().SequenceEqual(onLight) ? "" : Write($"{picture.Id}-dark", other))
                : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public bool IsMissing(string icon) =>
        string.Equals(Path.GetDirectoryName(icon), path, StringComparison.OrdinalIgnoreCase) && !File.Exists(Path.Combine(path, Path.GetFileName(icon).Split(',')[0]));

    public void Clear()
    {
        if (!Directory.Exists(path))
            return;

        foreach (var file in Directory.GetFiles(path, "*.ico"))
            File.Delete(file);
        AppFolder.DeleteEmpty(path);
    }

    /// <summary>Puts the head of an icon file before a PNG picture. Windows makes the sizes it needs of it.</summary>
    /// <returns>Null for another kind of picture, and for one that is larger than an icon.</returns>
    private static byte[]? IconOf(ReadOnlySpan<byte> picture)
    {
        if (picture.Length <= 24 || !picture.StartsWith(StartOfPng))
            return null;

        var (width, height) = (BinaryPrimitives.ReadInt32BigEndian(picture[16..]), BinaryPrimitives.ReadInt32BigEndian(picture[20..]));
        if (width is < 1 or > Largest || height is < 1 or > Largest)
            return null;

        var icon = new byte[HeadLength + picture.Length];
        var head = icon.AsSpan(0, HeadLength);
        head[2] = 1; // icons, and not cursors
        head[4] = 1; // a single one
        (head[6], head[7]) = ((byte)width, (byte)height); // 0 stands for 256
        head[10] = 1; // plane
        head[12] = 32; // bits
        BinaryPrimitives.WriteInt32LittleEndian(head[14..], picture.Length);
        head[18] = HeadLength; // where the picture begins
        picture.CopyTo(icon.AsSpan(HeadLength));
        return icon;
    }

    private string Write(string name, byte[] icon)
    {
        var file = Path.Combine(path, $"{name}.ico");
        Directory.CreateDirectory(path);
        File.WriteAllBytes(file, icon);
        return file;
    }
}
