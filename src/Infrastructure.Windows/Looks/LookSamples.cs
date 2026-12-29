using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Infrastructure.Windows.Looks;

/// <param name="temporary">The folder for what is made.</param>
/// <param name="libraries">The folder with the libraries of the user.</param>
public sealed partial class LookSamples(IShortcuts shortcuts, string temporary, string libraries) : ILookSamples
{
    private const string FolderPrefix = "WinContextMenuEditor.Look.";
    private const string Name = "Sample";

    /// <summary>It says who the user is, and ends.</summary>
    private const string SmallProgram = "whoami.exe";
    private const string Words = "A sample. It is gone in a moment.";

    /// <summary>By this the shell knows the desktop itself. The path to its folder is another thing to it.</summary>
    private const string Desktop = "shell:Desktop";

    /// <summary>Longer than any look takes.</summary>
    private static readonly TimeSpan Old = TimeSpan.FromMinutes(10);

    public static LookSamples OfUser(IShortcuts shortcuts) =>
        new(shortcuts, Path.GetTempPath(), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Libraries"));

    public ISampleThing? Make(LookSample sample)
    {
        ArgumentNullException.ThrowIfNull(sample);

        try
        {
            return sample.Kind switch
            {
                LookSampleKind.ThisPC => new Thing(NameOf(MenuPlace.ThisPC)),
                LookSampleKind.RecycleBin => new Thing(NameOf(MenuPlace.RecycleBin)),
                LookSampleKind.Desktop => new Thing(Desktop),
                LookSampleKind.Drive => new Thing(Path.GetPathRoot(Environment.SystemDirectory)!), // a full path has one
                LookSampleKind.Program => Environment.ProcessPath is { } program ? new Thing(program) : null,
                LookSampleKind.Library => Library() is { } library ? new Thing(library) : null,
                _ => MakeInFolder(sample),
            };
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new IOException(exception.Message, exception);
        }
    }

    public ISampleThing? MakeToSpare(LookSample sample)
    {
        ArgumentNullException.ThrowIfNull(sample);

        if (sample.Kind is not (LookSampleKind.File or LookSampleKind.Folder or LookSampleKind.Shortcut or LookSampleKind.Program))
            return null;

        try
        {
            return MakeInFolder(sample);
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new IOException(exception.Message, exception);
        }
    }

    private TemporaryThing MakeInFolder(LookSample sample)
    {
        DeleteForgotten();

        var folder = Path.Combine(temporary, $"{FolderPrefix}{Guid.NewGuid():N}");
        var path = Path.Combine(folder, Name + sample.Kind switch { LookSampleKind.Shortcut => ".lnk", LookSampleKind.Program => ".exe", _ => sample.Extension });

        // An extension comes from the name of a key, and anybody may have written that.
        if (!string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), Path.GetFullPath(folder), StringComparison.Ordinal))
            throw new IOException();

        Directory.CreateDirectory(folder);
        if (sample.Kind is LookSampleKind.Folder)
        {
            Directory.CreateDirectory(path);
        }
        else if (sample.Kind is LookSampleKind.Program)
        {
            File.Copy(Path.Combine(Environment.SystemDirectory, SmallProgram), path);
        }
        else if (sample.Kind is LookSampleKind.Shortcut)
        {
            var target = Path.Combine(folder, $"{Name}.txt");
            File.WriteAllText(target, Words);
            File.WriteAllBytes(path, shortcuts.Write(new ShortcutTarget(target, Arguments: "", Icon: ""), old: null, isForWinX: false));
        }
        else
        {
            File.WriteAllText(path, Words);
        }

        return new TemporaryThing(folder, path);
    }

    /// <summary>By this Windows knows a place that is no folder on a disk.</summary>
    private static string NameOf(MenuPlace place) => $"::{place.ClassKey[(place.ClassKey.IndexOf('\\', StringComparison.Ordinal) + 1)..]}";

    private string? Library() => Directory.Exists(libraries) ? Directory.EnumerateFiles(libraries, "*.library-ms").FirstOrDefault() : null;

    /// <summary>A window that was ended in the middle of a look has left its sample.</summary>
    private void DeleteForgotten()
    {
        try
        {
            foreach (var folder in Directory.EnumerateDirectories(temporary, FolderPrefix + "*").Where(folder => DateTime.UtcNow - Directory.GetCreationTimeUtc(folder) > Old))
                TryDelete(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Files can be made where nobody may list them, so this is no reason to make none.
        }
    }

    private static bool TryDelete(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return !Directory.Exists(folder);
        }
    }

    private sealed partial class Thing(string path) : ISampleThing
    {
        public string Path => path;

        public void Dispose()
        {
            // It was there before.
        }
    }

    private sealed partial class TemporaryThing(string folder, string path) : ISampleThing
    {
        private const int MostTries = 20;
        private static readonly TimeSpan TimeBetweenTries = TimeSpan.FromMilliseconds(50);

        public string Path => path;

        /// <summary>A process that has just ended may still hold it. Whatever holds it longer, the next look tries again.</summary>
        public void Dispose()
        {
            for (var tries = 0; tries < MostTries && !TryDelete(folder); tries++)
                Thread.Sleep(TimeBetweenTries);
        }
    }
}
