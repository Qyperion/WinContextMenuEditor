using System.Globalization;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>Finds the file behind an item and the app the file belongs to.</summary>
internal sealed class FileOwners(IFiles files)
{
    // Windows' own files give their product in the language of the user or in English, whichever their resources come in; this
    // part is the same in all of them.
    private const string WindowsProduct = "Microsoft® Windows®";

    // Here lies an empty file for each name that an app of the Store can be started by, in a folder of its package.
    private const string NamesOfStoreApps = @"\Microsoft\WindowsApps";

    private readonly Dictionary<string, FileOwner> _known = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, FileOwner> _missing = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, LibraryFit> _fits = new(StringComparer.OrdinalIgnoreCase);

    public FileOwner OfFile(string name) => files.Find(name) is { } path ? Found(path) : Missing(name);

    /// <summary>Tells of the library behind a class whether Explorer can load it.</summary>
    public LibraryFit FitOf(FileOwner library)
    {
        if (library is not { Problem: null, App.File: { } path })
            return LibraryFit.Fits;

        return _fits.TryGetValue(path, out var known) ? known : _fits[path] = files.FitOf(path);
    }

    /// <summary>The folder of Explorer belongs to nobody but its icon.</summary>
    /// <returns>Null when the path is that of no folder.</returns>
    public ModuleIcon? IconOfFolder(string path) => files.IsFolder(path) && files.Find("imageres.dll") is { } library ? new ModuleIcon(library, 3) : null;

    /// <returns>Null when the command line names no program of its own, such as <c>"%1" %*</c>, and when it opens a link or a folder.</returns>
    public FileOwner? OfCommand(string commandLine)
    {
        // For PowerShell the percent signs in the path of a program are doubled.
        List<string> candidates = CommandLine.WithoutStarter(commandLine) == commandLine ? [.. CommandLine.ProgramsIn(commandLine)] : [CommandLine.Parse(commandLine).Program];
        if (candidates is not [var first, ..] || first is ['%', _] || CommandLine.IsLink(first))
            return null;

        return candidates.Select(files.Find).OfType<string>().FirstOrDefault() is { } path ? Found(path)
            : first.EndsWith('\\') && files.IsFolder(Environment.ExpandEnvironmentVariables(first)) ? null
            : Missing(candidates.Find(Path.HasExtension) ?? first);
    }

    /// <param name="stored"><c>file,index</c>, the index optional.</param>
    /// <returns>Null when there is no such file.</returns>
    public ModuleIcon? IconFrom(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored))
            return null;

        var (file, index) = stored.LastIndexOf(',') is > 0 and var comma && int.TryParse(stored.AsSpan(comma + 1), CultureInfo.InvariantCulture, out var number)
            ? (stored[..comma], number)
            : (stored, 0);

        return files.Find(file.Trim().Trim('"')) is { } path ? new ModuleIcon(path, index) : null;
    }

    /// <param name="onDark">The one for the dark theme, stored in the same way; empty when one serves both.</param>
    /// <returns>Null when there is neither.</returns>
    public ModuleIcon? IconFrom(string? stored, string? onDark) => (IconFrom(stored), IconFrom(onDark)) is ({ } both, var dark) ? both with { OnDark = dark } : IconFrom(onDark);

    private FileOwner Missing(string name)
    {
        if (_missing.TryGetValue(name, out var known))
            return known;

        var why = files.WhyMissing(name);
        return _missing[name] = new FileOwner(
            OwnerApp.Unknown with { Name = why is MissingFile.OfWindows ? OwnerApp.Windows : null, File = name },
            Description: null,
            new ReadProblem(why is MissingFile.OutOfReach ? ReadProblemKind.FileOutOfReach : ReadProblemKind.FileMissing, name));
    }

    private FileOwner Found(string path)
    {
        if (_known.TryGetValue(path, out var known))
            return known;

        var details = files.Describe(path);
        var name = details?.Product?.Contains(WindowsProduct, StringComparison.OrdinalIgnoreCase) is true
            ? OwnerApp.Windows
            : details?.Product ?? details?.Description ?? (IsNameOfStoreApp(path) ? null : Path.GetFileNameWithoutExtension(path));
        return _known[path] = new FileOwner(new OwnerApp(name, details?.Company, path), details?.Description, Problem: null);
    }

    private static bool IsNameOfStoreApp(string path) => Path.GetDirectoryName(Path.GetDirectoryName(path))?.EndsWith(NamesOfStoreApps, StringComparison.OrdinalIgnoreCase) is true;
}

/// <param name="Problem">Why the file tells nothing; null when it was found.</param>
internal sealed record FileOwner(OwnerApp App, string? Description, ReadProblem? Problem)
{
    public ModuleIcon? Icon => Problem is null && App.File is { } file ? new ModuleIcon(file, 0) : null;
}
