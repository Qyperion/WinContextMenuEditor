namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>Tells a file that is gone from one that merely cannot be seen at the moment.</summary>
internal static class Absence
{
    private const int MostLinks = 8;

    private static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    /// <summary>The libraries of drivers lie in the folder of Windows, but are not its own.</summary>
    private static readonly string Drivers = Path.Combine(Environment.SystemDirectory, "DriverStore");

    private static readonly string[] ProgramFolders =
        [Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)];

    /// <summary>True only when the file is certainly not there: its path is followed from the root of a drive that is built in and can be read,
    /// and at some point there is nothing.</summary>
    /// <param name="factsOf">What is known of the drive with a root.</param>
    public static bool IsGone(string path, Func<string, DriveFacts> factsOf)
    {
        try
        {
            return Path.IsPathFullyQualified(path) && IsGone(Path.GetFullPath(path), factsOf, links: 0);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>True for a place where Windows puts what is its own: what it has registered there and not installed was left behind by nobody.</summary>
    public static bool IsOfWindows(string path) =>
        (IsIn(path, Windows) && !IsIn(path, Drivers))
        || IsIn(path, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft", "Windows Defender"))
        || Array.Exists(ProgramFolders, folder => folder.Length > 0 && IsIn(path, folder) && path[(folder.Length + 1)..].Split('\\')[0] is var name
            && (name.StartsWith("Windows ", StringComparison.OrdinalIgnoreCase) || Is(name, "WindowsPowerShell") || Is(name, "Internet Explorer")));

    private static bool IsGone(string path, Func<string, DriveFacts> factsOf, int links)
    {
        // A path of another kind leads to another computer or past the letters of the drives. Another disk may have the letter now, or a server.
        if (links > MostLinks || Path.GetPathRoot(path) is not [_, ':', '\\'] root || !factsOf(root).IsBuiltIn)
            return false;

        try
        {
            _ = File.GetAttributes(root);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        var names = path[root.Length..].Split('\\', StringSplitOptions.RemoveEmptyEntries);
        var at = root;
        for (var index = 0; index < names.Length; index++)
        {
            at = Path.Combine(at, names[index]);
            try
            {
                // What it leads to may be on a drive that is not connected. Of a folder that stands for a whole drive nobody tells which one that is.
                if (File.GetAttributes(at).HasFlag(FileAttributes.ReparsePoint))
                {
                    return Directory.ResolveLinkTarget(at, returnFinalTarget: false) is { FullName: var target }
                        && IsGone(Path.Combine([target, .. names[(index + 1)..]]), factsOf, links + 1);
                }
            }
            catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
            {
                return true;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }

        return false;
    }

    private static bool IsIn(string path, string folder) => path.StartsWith($@"{folder}\", StringComparison.OrdinalIgnoreCase);

    private static bool Is(string name, string other) => string.Equals(name, other, StringComparison.OrdinalIgnoreCase);
}
