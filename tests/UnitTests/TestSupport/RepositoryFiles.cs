namespace WinContextMenuEditor.UnitTests.TestSupport;

internal static class RepositoryFiles
{
    private static readonly Lazy<string> RootDirectory = new(FindRoot);

    public static string PathOf(params string[] parts) => Path.Combine([RootDirectory.Value, .. parts]);

    /// <summary>The project's own files with the extension, by their path from the project's folder.</summary>
    public static IReadOnlyDictionary<string, string> SourcesOf(string project, string extension)
    {
        var folder = PathOf("src", project);
        return Directory.EnumerateFiles(folder, "*" + extension, SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(folder, path).Replace('\\', '/'))
            .Where(path => path.Split('/')[0] is not ("bin" or "obj"))
            .ToDictionary(path => path, path => File.ReadAllText(Path.Combine(folder, path)), StringComparer.Ordinal);
    }

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "WinContextMenuEditor.slnx")))
                return directory.FullName;
        }

        throw new InvalidOperationException($"WinContextMenuEditor.slnx not found above {AppContext.BaseDirectory}.");
    }
}
