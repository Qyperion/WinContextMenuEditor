using System.Diagnostics;
using System.Text;

using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>Menus that are opened in a process of their own: the modern one as the built library shows it, called the way Explorer calls
/// it, and those of Windows itself.</summary>
internal static class OpenedMenu
{
    private static readonly TimeSpan TimeToAnswer = TimeSpan.FromMinutes(1);

    public static string Library => Path.Combine(AppContext.BaseDirectory, "ModernMenu", OwnPackage.Library);

    /// <summary>The program that opens them. It can also be started as the program of the app for looks is.</summary>
    public static string Program => Path.Combine(AppContext.BaseDirectory, "WinContextMenuEditor.MenuCaller.exe");

    /// <param name="start">The title of the line to choose; null to look only.</param>
    /// <param name="isInTree">True for the tree beside a folder.</param>
    /// <param name="clicked">For each what it is and its path: <c>file</c>, <c>folder</c>, <c>space</c>, <c>archive</c> for the space in one that is open, or
    /// <c>desktop</c>.</param>
    /// <returns>The lines, those of the submenu after a tab, each with its icon after a bar.</returns>
    public static Task<string[]> ForAsync(TemporaryRegistry registry, string? start, bool isClassic, bool isInTree, params (string Kind, string Path)[] clicked) =>
        ForAsync(registry, start, [.. isClassic ? ["--classic"] : Array.Empty<string>(), .. isInTree ? ["--tree"] : Array.Empty<string>()], clicked);

    /// <summary>The same with other options of the program that opens it.</summary>
    public static Task<string[]> ForAsync(TemporaryRegistry registry, string? start, string[] options, params (string Kind, string Path)[] clicked) =>
        RunAsync([Library, KeyOf(registry, Hive.CurrentUser), .. options, .. start is null ? [] : new[] { "--start", start }, .. clicked.SelectMany(item => new[] { item.Kind, item.Path })]);

    /// <summary>The classic menu of a file as Windows puts it together from the classes of all users in the registry of the test.</summary>
    /// <returns>The class and the kind Windows finds for the file, and the lines down to the first of Windows' own, the default one with
    /// a star.</returns>
    public static async Task<(string Class, string Kind, List<string> Lines)> OfFileAsync(TemporaryRegistry registry, string path)
    {
        var lines = await RunAsync(["--classic", $@"{KeyOf(registry, Hive.LocalMachine)}\{RegistryLocation.Classes}", path]);
        return (lines[0].Split('|')[0], lines[0].Split('|')[1], [.. lines[1..]]);
    }

    /// <summary>The classic menu of a file or folder as it is on this computer, submenus closed.</summary>
    public static Task<string[]> OfThisComputerAsync(string path) => RunAsync(["--classic", path]);

    /// <summary>The submenu for new files, as Windows puts it together from the classes in one of the hives of the test. The line in it is
    /// an empty text.</summary>
    /// <param name="chosen">The line to choose; null to look only.</param>
    public static Task<string[]> OfNewFilesAsync(TemporaryRegistry registry, Hive classes, string folder, string? chosen = null) =>
        RunAsync(["--new", $@"{KeyOf(registry, classes)}\{RegistryLocation.Classes}", KeyOf(registry, Hive.CurrentUser), folder, .. chosen is null ? [] : new[] { chosen }]);

    /// <summary>The programs Windows offers for an extension, from the classes of the user in the registry of the test: each a name and a
    /// file with a bar between them.</summary>
    public static Task<string[]> OfOpenWithAsync(TemporaryRegistry registry, string extension) =>
        RunAsync(["--open-with", $@"{KeyOf(registry, Hive.CurrentUser)}\{RegistryLocation.Classes}", extension]);

    /// <summary>What the extension of an app adds to the classic menu when it finds the settings of the app in the registry of the test. It has
    /// no others in that process.</summary>
    /// <param name="target">The folder the files are dragged into with the right button; null for a click on them.</param>
    public static Task<string[]> OfExtensionAsync(TemporaryRegistry registry, string library, Guid classId, string? target, params string[] files) =>
        RunAsync(["--extension", library, classId.ToString("B"), KeyOf(registry, Hive.CurrentUser), .. target is null ? [] : new[] { "--into", target }, .. files]);

    /// <summary>What the command of an app shows in the modern menu, with the settings in the registry of the test as well.</summary>
    /// <returns>The lines without their icons, those of the submenu after a tab.</returns>
    public static async Task<string[]> OfCommandAsync(TemporaryRegistry registry, string library, Guid classId, string file) =>
        [.. (await RunAsync([library, KeyOf(registry, Hive.CurrentUser), "--class", classId.ToString("B"), "file", file])).Select(line => line[..line.LastIndexOf(" | ", StringComparison.Ordinal)])];

    /// <summary>What the app finds out about the built library when it asks it as it asks the commands of other packages.</summary>
    /// <param name="path">Something that is there.</param>
    public static async Task<LookAnswer?> LookAsync(TemporaryRegistry registry, MenuPlace place, string path) =>
        LookAnswer.Parse((await RunAsync(["--command", Library, KeyOf(registry, Hive.CurrentUser), place.ClassKey, path])).Single());

    private static string KeyOf(TemporaryRegistry registry, Hive hive) => registry.LocationOf(new RegistryLocation(hive, "Software")).Parent!.Path;

    private static async Task<string[]> RunAsync(IEnumerable<string> arguments)
    {
        var info = new ProcessStartInfo(Program)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments)
            info.ArgumentList.Add(argument);

        using var process = Process.Start(info)!;
        using var limit = new CancellationTokenSource(TimeToAnswer);
        var (output, errors) = (process.StandardOutput.ReadToEndAsync(limit.Token), process.StandardError.ReadToEndAsync(limit.Token));
        await process.WaitForExitAsync(limit.Token);
        return process.ExitCode == 0
            ? (await output).Split(Environment.NewLine)[..^1]
            : throw new InvalidOperationException(await errors);
    }
}
