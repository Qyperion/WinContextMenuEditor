using System.Text;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Names;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.UnitTests.TestSupport;

/// <summary>A made-up computer: only what a test puts into it exists.</summary>
internal sealed class FakeSystem : ITextResources, IFiles, IPackages, IFileTypes, IWindowsFeatures
{
    private const string SystemFolder = @"C:\Windows\System32";

    private readonly Dictionary<string, FileDetails?> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, MissingFile> _missing = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _texts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (FileAttributes Attributes, string Text)> _onDisk = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<(InstalledPackage Package, string? Manifest)> _packages = [];
    private readonly Dictionary<string, (string? Program, string? Kind)> _types = new(StringComparer.OrdinalIgnoreCase);

    public FakeSystem() => Files = new FakeMenuFiles(Registry);

    public FakeRegistry Registry { get; } = new();

    /// <summary>The files of the menus.</summary>
    public FakeMenuFiles Files { get; }

    public FakeShortcuts Shortcuts { get; } = new();

    /// <summary>The files that were looked for, and the texts that were loaded from one.</summary>
    public List<string> Asked { get; } = [];

    /// <summary>The letter of a drive that stands for a folder on another computer.</summary>
    public char? NetworkDrive { get; set; }

    public bool HasNoPackageList { get; set; }

    /// <summary>The parts of Windows that are switched on, by their numbers.</summary>
    public HashSet<int> FeaturesOn { get; } = [];

    /// <summary>The libraries that are for another processor than this Windows.</summary>
    public Dictionary<string, LibraryFit> Fits { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The regions that Windows knows.</summary>
    public Dictionary<int, string> Regions { get; } = [];

    /// <summary>What the window would call an item in the place of a name that says nothing. It has a name for each, but a test that is not about that is not to meet them.</summary>
    public Func<string, string?> TextOf { get; set; } = _ => null;

    public MenuCatalogReader Reader => new(Registry, this, this, this, this, this, Files, Shortcuts, new ItemNames(this, TextOf));

    public MenuCatalog ReadCatalog(CatalogScope? scope = null) => Reader.Read(scope);

    public ChangePlanner PlannerOf(MenuCatalog catalog) => new(Registry, Files, Shortcuts, this, catalog);

    public FakeSystem WithFile(string path, FileDetails? details = null)
    {
        _files[path] = details;
        return this;
    }

    public FakeSystem WithoutFile(string path)
    {
        _files.Remove(path);
        return this;
    }

    /// <summary>A file that is not found for another reason than that it is gone.</summary>
    public FakeSystem WithMissing(string path, MissingFile why)
    {
        _missing[path] = why;
        return this;
    }

    public FakeSystem WithText(string reference, string text)
    {
        _texts[reference] = text;
        return this;
    }

    /// <summary>A file or a folder the user may look at the menu of.</summary>
    public FakeSystem WithOnDisk(string path, FileAttributes attributes = FileAttributes.Archive, string text = "")
    {
        _onDisk[path] = (attributes, text);
        return this;
    }

    public FakeSystem WithoutOnDisk(string path)
    {
        _onDisk.Remove(path);
        return this;
    }

    /// <param name="program">The class of the program that opens the files; null for none.</param>
    /// <param name="kind">The kind whose items their menu has.</param>
    public FakeSystem WithFileType(string extension, string? program = null, string? kind = null)
    {
        _types[extension] = (program, kind);
        return this;
    }

    /// <param name="manifest">Null when it is gone.</param>
    public FakeSystem WithPackage(InstalledPackage package, string? manifest)
    {
        _packages.Add((package, manifest));
        return this;
    }

    public FakeSystem WithoutPackage(string fullName)
    {
        _packages.RemoveAll(entry => entry.Package.FullName == fullName);
        return this;
    }

    string? ITextResources.Load(string reference)
    {
        Asked.Add(reference);
        return _texts.GetValueOrDefault(reference);
    }

    string? IFiles.Find(string name)
    {
        Asked.Add(name);
        return new[] { name, $@"{SystemFolder}\{name}", $"{name}.exe", $"{name}.bat" }.FirstOrDefault(_files.ContainsKey);
    }

    MissingFile IFiles.WhyMissing(string name) => _missing.GetValueOrDefault(name, MissingFile.Gone);

    bool IFiles.IsFolder(string path) => path.EndsWith('\\');

    FileAttributes? IFiles.AttributesOf(string path) => _onDisk.TryGetValue(path, out var found) ? found.Attributes : null;

    byte[]? IFiles.ReadSmall(string path) => _onDisk.TryGetValue(path, out var found) ? Encoding.UTF8.GetBytes(found.Text) : null;

    IReadOnlyList<string> IFiles.FilesIn(string folder, string extension) =>
        [.. _onDisk.Keys.Where(path => string.Equals(Path.GetDirectoryName(path), folder, StringComparison.OrdinalIgnoreCase) && path.EndsWith(extension, StringComparison.OrdinalIgnoreCase))];

    FileDetails? IFiles.Describe(string path) => _files.GetValueOrDefault(path);

    LibraryFit IFiles.FitOf(string path) => Fits.GetValueOrDefault(path);

    bool IFiles.IsNetworkDrive(char letter) => char.ToUpperInvariant(letter) == NetworkDrive;

    string? IFileTypes.ClassOf(string extension) => _types.GetValueOrDefault(extension).Program;

    string? IFileTypes.KindOf(string extension) => _types.GetValueOrDefault(extension).Kind;

    bool IWindowsFeatures.IsOn(int feature) => FeaturesOn.Contains(feature);

    string? IWindowsFeatures.LettersOfRegion(int number) => Regions.GetValueOrDefault(number);

    IReadOnlyList<InstalledPackage> IPackages.OfCurrentUser() =>
        HasNoPackageList ? throw new IOException("The service is off.") : [.. _packages.Select(entry => entry.Package)];

    string? IPackages.FindPicture(InstalledPackage package, string name, bool isOnLight) =>
        new[] { isOnLight ? "light-" + name : name, name }.Select(file => $@"{package.InstallPath}\{file}").FirstOrDefault(_files.ContainsKey);

    Stream? IPackages.OpenManifest(InstalledPackage package) =>
        _packages.Single(entry => entry.Package == package).Manifest is { } manifest ? new MemoryStream(Encoding.UTF8.GetBytes(manifest)) : null;
}
