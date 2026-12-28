using System.Diagnostics;
using System.Text.RegularExpressions;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>A small program in a folder of its own that tells which arguments it got.</summary>
internal sealed partial class ArgumentsProgram : IDisposable
{
    private const string FileName = "WinContextMenuEditor.EchoArguments";

    // PowerShell was seen to take longer than 20 seconds on a server that builds.
    private static readonly TimeSpan TimeToStart = TimeSpan.FromMinutes(2);

    private readonly string _folder;

    /// <param name="folder">The name of the folder, for what a path may have in it.</param>
    public ArgumentsProgram(string folder)
    {
        _folder = Path.Combine(Path.GetTempPath(), $"WinContextMenuEditor.Tests.{Guid.NewGuid():N}", folder);
        Directory.CreateDirectory(_folder);
        foreach (var extension in new[] { ".exe", ".dll", ".runtimeconfig.json" })
            File.Copy(Path.Combine(AppContext.BaseDirectory, FileName + extension), Path.Combine(_folder, FileName + extension));
    }

    public string ExecutablePath => Path.Combine(_folder, FileName + ".exe");

    /// <summary>Starts a command as Explorer does, for a path that was clicked in a folder.</summary>
    public async Task<string[]> RunAsync(RegistryValue command, MenuPlace place, string clicked, string folder)
    {
        File.Delete(Path.Combine(_folder, "arguments.txt"));
        Start(command, place, clicked, folder, _folder);
        return await ReadAsync(command.Text);
    }

    /// <summary>What it got once it was started.</summary>
    /// <param name="line">What has started it.</param>
    public async Task<string[]> ReadAsync(string? line)
    {
        var output = Path.Combine(_folder, "arguments.txt");
        for (var watch = Stopwatch.StartNew(); !File.Exists(output); await Task.Delay(20))
        {
            if (watch.Elapsed > TimeToStart)
                throw new TimeoutException($"Nothing came of {line}");
        }

        return await LinesOfAsync(output);
    }

    /// <summary>The same, for <see cref="StartsOfAsync"/>.</summary>
    /// <param name="startsIn">The folder Explorer starts it in.</param>
    public static void Start(RegistryValue command, MenuPlace place, string clicked, string folder, string startsIn)
    {
        // The rights are the business of Windows, and it would ask the person at the computer for them.
        var line = FilledIn(command, place, clicked, folder).Replace("-Verb RunAs ", "", StringComparison.Ordinal).Replace(".Verb='RunAs'", ".Verb=''", StringComparison.Ordinal);
        if (line.Contains("RunAs", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Windows would ask for permission to start {line}");

        var end = line.IndexOf('"', 1);
        using var process = Process.Start(new ProcessStartInfo(line[1..end], line[(end + 1)..]) { CreateNoWindow = true, WorkingDirectory = startsIn })!;
    }

    /// <summary>What the programs of a menu were started with, in the order they began.</summary>
    /// <param name="choose">Chooses the command.</param>
    /// <returns>For each the folder it was started in, and its arguments.</returns>
    public async Task<List<(string Folder, string[] Arguments)>> StartsOfAsync(int count, Func<Task> choose)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_folder, "starts")).FullName;
        await choose();
        for (var watch = Stopwatch.StartNew(); Directory.GetFiles(folder, "*.txt").Length < count; await Task.Delay(20))
        {
            if (watch.Elapsed > TimeToStart)
                throw new TimeoutException($"{Directory.GetFiles(folder, "*.txt").Length} of {count} programs were started.");
        }

        List<(string, string[])> starts = [];
        foreach (var file in Directory.GetFiles(folder, "*.txt").Order(StringComparer.Ordinal))
            starts.Add(await LinesOfAsync(file) is [var startedIn, .. var arguments] ? (startedIn, arguments) : throw new InvalidOperationException($"{file} is empty."));
        return starts;
    }

    /// <summary>The program holds the file for a moment after it gave it its name, and whoever does not share that is refused.</summary>
    private static async Task<string[]> LinesOfAsync(string file)
    {
        using var reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        List<string> lines = [];
        while (await reader.ReadLineAsync() is { } line)
            lines.Add(line);
        return [.. lines];
    }

    public void Dispose() => TemporaryFolder.Delete(Path.GetDirectoryName(_folder)!);

    /// <summary>Does what the shell of Windows 11 was seen to do with a command, build 26100: variables first and only in an
    /// expandable text, then its own names, and the percent sign of everything else is dropped. The program is found before
    /// that.</summary>
    private static string FilledIn(RegistryValue command, MenuPlace place, string clicked, string folder)
    {
        var text = command.Text ?? "";
        if (command.Type is RegistryValueType.ExpandableText)
            text = Environment.ExpandEnvironmentVariables(text);

        var end = text.IndexOf('"', 1) + 1;
        return text[..end] + Percent().Replace(text[end..], match => char.ToUpperInvariant(match.Value[1]) switch
        {
            '%' => "%",
            '0' or '1' or 'L' or 'D' when place.IsBackground => throw new InvalidOperationException($"Windows starts nothing for {match.Value} in the background."),
            '0' or '1' or 'L' or 'D' or 'V' => clicked,
            'W' => folder,
            (>= '2' and <= '9') or '*' or 'U' => "",
            'S' => "1", // the look of a usual window
            'H' => "0", // no shortcut key
            var other => $"{other}",
        });
    }

    [GeneratedRegex("%.", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Percent();
}
