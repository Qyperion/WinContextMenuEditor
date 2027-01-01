using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Copies;

/// <summary>Finds nothing on other computers. Windows signs in to a server as soon as a file on it is asked for, so a copy that somebody sent
/// could learn who opens it, and more, before anything of it is restored.</summary>
/// <param name="andDrives">True to find nothing on the drives either that stand for a folder on another computer. The user is signed in to that one,
/// but while it is off, whoever asks for a file waits.</param>
internal sealed class WithoutNetwork(IFiles files, ITextResources texts, bool andDrives = false) : IFiles, ITextResources
{
    /// <summary>True once there was a file it did not look for.</summary>
    public bool HasLeftOut { get; private set; }

    /// <summary>True for a path that may begin with the name of a server, or of a device. A single backslash is enough: it starts
    /// <c>\??\UNC\server</c> as well, and no path that Windows looks for on this computer alone. So may an address of a file, and a name of the shell,
    /// but for that of an installed app.</summary>
    /// <param name="path">Also a reference to a text, such as <c>@library,-1</c> or <c>@{file?name}</c>.</param>
    public static bool IsOnNetwork(string path)
    {
        var start = StartOf(path);
        return start is ['\\' or '/', ..] or [':', ':', ..] || start.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
            || (start.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) && !start.StartsWith(InstalledApp.ById, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>True for a full path that begins with the letter of a drive. Whoever hands a path to the shell needs one: besides paths it takes addresses
    /// and names of its own, and there are more of those that lead to a server than anybody can list.</summary>
    public static bool IsOnDrive(string path) => Environment.ExpandEnvironmentVariables(path) is [var letter, ':', '\\', ..] && char.IsAsciiLetter(letter);

    public string? Find(string name)
    {
        if (!IsElsewhere(name))
            return files.Find(name);

        HasLeftOut = true;
        return null;
    }

    public MissingFile WhyMissing(string name) => IsElsewhere(name) ? MissingFile.OutOfReach : files.WhyMissing(name);

    public bool IsFolder(string path) => !IsElsewhere(path) && files.IsFolder(path);

    public FileAttributes? AttributesOf(string path) => IsElsewhere(path) ? null : files.AttributesOf(path);

    public byte[]? ReadSmall(string path) => IsElsewhere(path) ? null : files.ReadSmall(path);

    public IReadOnlyList<string> FilesIn(string folder, string extension) => IsElsewhere(folder) ? [] : files.FilesIn(folder, extension);

    public FileDetails? Describe(string path) => IsElsewhere(path) ? null : files.Describe(path);

    public LibraryFit FitOf(string path) => IsElsewhere(path) ? LibraryFit.Fits : files.FitOf(path);

    public bool IsNetworkDrive(char letter) => files.IsNetworkDrive(letter);

    public string? Load(string reference) => IsElsewhere(reference) ? null : texts.Load(reference);

    private bool IsElsewhere(string path) => IsOnNetwork(path) || (andDrives && StartOf(path) is [var letter, ':', ..] && files.IsNetworkDrive(letter));

    /// <summary>The path from its first letter on.</summary>
    private static string StartOf(string path)
    {
        var text = Environment.ExpandEnvironmentVariables(path);
        var start = 0;
        while (start < text.Length && (char.IsWhiteSpace(text[start]) || text[start] is '"' or '@' or '{'))
            start++;
        return text[start..];
    }
}
