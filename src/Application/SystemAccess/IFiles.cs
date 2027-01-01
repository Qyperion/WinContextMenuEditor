using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.SystemAccess;

public interface IFiles
{
    /// <summary>Finds a file the way Windows does for a command: environment variables are expanded, a bare name is looked for in
    /// the system folders, in <c>PATH</c> and among the programs registered by their names, and the extension of a program may be left out.</summary>
    /// <returns>The full path, or null when there is no such file.</returns>
    string? Find(string name);

    /// <summary>Tells what became of a file that <see cref="Find"/> does not find.</summary>
    /// <param name="name">As for <see cref="Find"/>.</param>
    MissingFile WhyMissing(string name);

    /// <param name="path">A full path.</param>
    bool IsFolder(string path);

    /// <returns>Null when there is neither a file nor a folder at the path, or this user may not see it.</returns>
    FileAttributes? AttributesOf(string path);

    /// <summary>The bytes of a file such as a shortcut.</summary>
    /// <returns>Null when there is no such file, when it is no small one, or when this user may not read it.</returns>
    byte[]? ReadSmall(string path);

    /// <param name="folder">A full path.</param>
    /// <param name="extension">With the dot.</param>
    /// <returns>The full paths of the files in the folder itself; empty when there is no such folder, or this user may not see it.</returns>
    IReadOnlyList<string> FilesIn(string folder, string extension);

    /// <returns>What the file tells of itself; null when it has no version information.</returns>
    FileDetails? Describe(string path);

    /// <param name="path">A full path of a library.</param>
    LibraryFit FitOf(string path);

    /// <summary>True for a drive that stands for a folder on another computer. That one is not asked: it may be off.</summary>
    bool IsNetworkDrive(char letter);
}

public enum MissingFile
{
    /// <summary>The place where it should be can be looked at, and it is not there.</summary>
    Gone,

    /// <summary>It may be there: the drive or the server is not connected, or this user may not look.</summary>
    OutOfReach,

    /// <summary>It should be in a folder of Windows itself, which registers more than it installs.</summary>
    OfWindows,
}

public sealed record FileDetails(string? Product, string? Company, string? Description);
