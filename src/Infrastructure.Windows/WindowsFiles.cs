using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Infrastructure.Windows;

public sealed partial class WindowsFiles : IFiles
{
    private const long Small = 1024 * 1024;
    private const int LongestDevice = 1024;

    /// <summary>What Windows adds to the path of a program that has none, in this order. It was seen on the menu to start all of these.</summary>
    private static readonly string[] Extensions = [".pif", ".com", ".exe", ".bat", ".cmd"];

    private static readonly string[] SearchedFolders =
    [
        Environment.SystemDirectory,
        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        .. (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
    ];

    private readonly IRegistry _registry;
    private readonly Func<string, DriveFacts> _factsOf;

    public WindowsFiles()
        : this(new WindowsRegistry(), DriveFacts.Of)
    {
    }

    /// <param name="registry">Where programs are registered by their names.</param>
    /// <param name="factsOf">What is known of the drive with a root.</param>
    internal WindowsFiles(IRegistry registry, Func<string, DriveFacts> factsOf) => (_registry, _factsOf) = (registry, factsOf);

    public string? Find(string name)
    {
        var expanded = Environment.ExpandEnvironmentVariables(name).Trim();
        if (expanded.Length == 0)
            return null;

        // A path relative to a folder is relative to nothing here: the working folder of this process means nothing to Windows.
        if (Path.IsPathFullyQualified(expanded))
            return Existing(expanded);

        return IsBareName(expanded)
            ? SearchedFolders.Select(folder => Existing(Path.Combine(folder, expanded))).FirstOrDefault(path => path is not null)
                ?? (AppPathOf(expanded) is { } registered ? Existing(registered) : null)
            : null;
    }

    public MissingFile WhyMissing(string name)
    {
        var expanded = Environment.ExpandEnvironmentVariables(name).Trim();
        if (IsBareName(expanded))
        {
            return AppPathOf(expanded) is { } registered ? WhyMissing(registered)
                : SearchedFolders.All(folder => Absence.IsGone(Path.Combine(folder, expanded), _factsOf)) ? MissingFile.Gone
                : MissingFile.OutOfReach;
        }

        return !Absence.IsGone(expanded, _factsOf) ? MissingFile.OutOfReach : Absence.IsOfWindows(expanded) ? MissingFile.OfWindows : MissingFile.Gone;
    }

    public bool IsFolder(string path) => Path.IsPathFullyQualified(path) && Directory.Exists(path);

    public FileAttributes? AttributesOf(string path)
    {
        // What is not there has no attributes, and no error either.
        const FileAttributes nothing = (FileAttributes)(-1);

        try
        {
            return new FileInfo(path).Attributes is var attributes && attributes is nothing ? null : attributes;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }
    }

    public byte[]? ReadSmall(string path)
    {
        try
        {
            return new FileInfo(path) is { Exists: true, Length: <= Small } ? File.ReadAllBytes(path) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }
    }

    public IReadOnlyList<string> FilesIn(string folder, string extension)
    {
        try
        {
            return Directory.Exists(folder) ? Directory.EnumerateFiles(folder).Where(file => Path.GetExtension(file).Equals(extension, StringComparison.OrdinalIgnoreCase)).Order(StringComparer.OrdinalIgnoreCase).ToList() : [];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            return [];
        }
    }

    public FileDetails? Describe(string path)
    {
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            var details = new FileDetails(TextOf(info.ProductName), TextOf(info.CompanyName), TextOf(info.FileDescription));
            return details is { Product: null, Company: null, Description: null } ? null : details;
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    public LibraryFit FitOf(string path) => Processors.FitOf(path, RuntimeInformation.OSArchitecture);

    private static bool IsBareName(string name) => name.Length > 0 && Path.GetFileName(name) == name;

    /// <summary>Where a program says it is. Windows looks there for the program of a command after all folders.</summary>
    /// <returns>Null when nothing of the name is registered.</returns>
    private string? AppPathOf(string name)
    {
        var path = new[] { Hive.CurrentUser, Hive.LocalMachine }
            .Select(hive => _registry.Read(new RegistryLocation(hive, $@"Software\Microsoft\Windows\CurrentVersion\App Paths\{(Path.HasExtension(name) ? name : $"{name}.exe")}"))?.Values.GetValueOrDefault("")?.Text)
            .FirstOrDefault(path => !string.IsNullOrWhiteSpace(path));
        return path is null ? null : Environment.ExpandEnvironmentVariables(path).Trim().Trim('"') is var file && Path.IsPathFullyQualified(file) ? file : null;
    }

    public bool IsNetworkDrive(char letter)
    {
        // Every other way to tell the kind of a drive may ask the drive itself.
        var device = new char[LongestDevice];
        return QueryDosDeviceW($"{letter}:", device, (uint)device.Length) > 0 && IsOnNetwork(new string(device, 0, Array.IndexOf(device, '\0')));
    }

    /// <param name="device">What Windows has a letter for, such as <c>\Device\HarddiskVolume3</c>, or <c>\Device\LanmanRedirector\;Z:…\server\folder</c>: all
    /// that lead to other computers name the drive in this way behind a semicolon.</param>
    internal static bool IsOnNetwork(string device) =>
        device.Contains(@"\;", StringComparison.Ordinal) || device.StartsWith(@"\??\UNC\", StringComparison.OrdinalIgnoreCase) || device.StartsWith(@"\Device\Mup\", StringComparison.OrdinalIgnoreCase);

    private static string? Existing(string path) =>
        File.Exists(path) ? Path.GetFullPath(path)
        : !Path.HasExtension(path) && Array.Find(Extensions, extension => File.Exists(path + extension)) is { } extension ? Path.GetFullPath(path + extension)
        : null;

    private static string? TextOf(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint QueryDosDeviceW(string name, [Out] char[] device, uint length);
}
