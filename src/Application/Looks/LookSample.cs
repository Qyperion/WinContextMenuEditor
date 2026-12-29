using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Looks;

public enum LookSampleKind
{
    /// <summary>A small file of a type. It has nothing in it but a few words.</summary>
    File,
    Shortcut,

    /// <summary>The program of this app.</summary>
    Program,

    /// <summary>An empty folder.</summary>
    Folder,

    /// <summary>The empty space on the desktop of the user.</summary>
    Desktop,

    /// <summary>The drive Windows is on.</summary>
    Drive,

    /// <summary>A library of the user.</summary>
    Library,
    ThisPC,
    RecycleBin,
}

/// <summary>Something harmless to right-click, for as long as the user has named nothing.</summary>
/// <param name="Extension">That of a file, with its dot; empty for a file without one and for anything else.</param>
public sealed record LookSample(LookSampleKind Kind, string Extension = "")
{
    public static readonly LookSample Text = new(LookSampleKind.File, ".txt");

    /// <returns>Null when there is nothing to stand for that place: a program may name its files by a class that does not tell their type.</returns>
    public static LookSample? Of(MenuPlace place)
    {
        ArgumentNullException.ThrowIfNull(place);

        if (place == MenuPlace.AllFiles || place == MenuPlace.AllObjects)
            return Text;
        if (place == MenuPlace.Directory || place == MenuPlace.Folder || place == MenuPlace.DirectoryBackground)
            return new LookSample(LookSampleKind.Folder);
        if (place == MenuPlace.DesktopBackground)
            return new LookSample(LookSampleKind.Desktop);
        if (place == MenuPlace.Drive)
            return new LookSample(LookSampleKind.Drive);
        if (place == MenuPlace.ThisPC)
            return new LookSample(LookSampleKind.ThisPC);
        if (place == MenuPlace.RecycleBin)
            return new LookSample(LookSampleKind.RecycleBin);
        if (!place.IsFileType)
            return new LookSample(LookSampleKind.Library);

        // Packages name an extension as a place of its own.
        return (place.ClassKey.StartsWith('.') ? new FileType(place.ClassKey) : FileType.Of(place)) is { } type ? Of(type) : null;
    }

    /// <returns>Null when there is nothing to stand for that type.</returns>
    public static LookSample? Of(FileType type)
    {
        ArgumentNullException.ThrowIfNull(type);

        return type.Key.ToUpperInvariant() switch
        {
            _ when type.IsKindOfFolder => new LookSample(LookSampleKind.Folder),
            ".LNK" or "LNKFILE" => new LookSample(LookSampleKind.Shortcut),
            ".EXE" or "EXEFILE" => new LookSample(LookSampleKind.Program),
            // The name of a key may have what leads out of a folder in it.
            ['.', ..] when FileFilter.IsExtension(type.Key) => new LookSample(LookSampleKind.File, type.Key.ToLowerInvariant()),
            "UNKNOWN" => new LookSample(LookSampleKind.File),
            "TEXT" => Text,
            "DOCUMENT" => new LookSample(LookSampleKind.File, ".docx"),
            "IMAGE" => new LookSample(LookSampleKind.File, ".png"),
            "VIDEO" => new LookSample(LookSampleKind.File, ".mp4"),
            "AUDIO" => new LookSample(LookSampleKind.File, ".mp3"),
            "COMPRESSED" => new LookSample(LookSampleKind.File, ".zip"),
            "SYSTEM" => new LookSample(LookSampleKind.File, ".dll"),
            _ => null,
        };
    }
}

public interface ILookSamples
{
    /// <summary>Has such a thing there for a look. A file or a folder that is made for it is gone when the result is disposed.</summary>
    /// <returns>Null when this computer has none.</returns>
    /// <exception cref="IOException">It could not be made.</exception>
    ISampleThing? Make(LookSample sample);

    /// <summary>The same for something a program is let loose on: only what is made for it, and gone with it. A program is a copy of a small one of Windows.</summary>
    /// <returns>Null for what cannot be made, such as a drive.</returns>
    /// <exception cref="IOException">It could not be made.</exception>
    ISampleThing? MakeToSpare(LookSample sample);
}

public interface ISampleThing : IDisposable
{
    /// <summary>See <see cref="LookRequest"/>.</summary>
    string Path { get; }
}
