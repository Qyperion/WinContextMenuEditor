using AwesomeAssertions;

using System.Diagnostics;
using System.Text.RegularExpressions;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Infrastructure.Windows;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>The commands the app brings, on the Windows the tests run on.</summary>
public partial class ReadyMadeTests
{
    private readonly WindowsFiles _files = new();
    private readonly WindowsRegistry _registry = new();

    [Fact]
    public void EveryCommand_IsAvailable_ButForTheTerminal()
    {
        // Act
        var missing = ReadyMade.All.Where(item => !item.IsAvailable(_files, _registry)).Select(item => item.Id);

        // Assert
        missing.Where(id => !id.StartsWith("TerminalHere", StringComparison.Ordinal)).Should().BeEmpty("not every Windows has the terminal, but the rest is a part of it");
    }

    [Fact]
    public void WhatTheCommandsName_IsThere()
    {
        // Arrange
        var entries = ReadyMade.All.SelectMany(item => item.Entries.Append(item.Command)).Where(entry => entry.StoreName is null).ToList();
        var reader = new CommandReader(_registry, new TextResources(), _files);

        // Act
        var missing = entries.SelectMany(entry => FilesIn(entry.Settings.Line).Where(file => _files.Find(file) is null).Select(file => $"{entry.Id}: {file}"));
        var withoutIcon = entries.Where(entry => entry.Settings.Icon.Length > 0 && reader.FindIcon(entry.Settings.Icon) is null).Select(entry => $"{entry.Id}: {entry.Settings.Icon}");

        // Assert
        missing.Should().BeEmpty();
        withoutIcon.Should().BeEmpty();
        entries.SelectMany(entry => FilesIn(entry.Settings.Line)).Should().Contain(file => file.EndsWith(".msc", StringComparison.Ordinal)).And.Contain(file => file.EndsWith("taskkill.exe", StringComparison.Ordinal));

        // The program itself, and those that another one is told to open.
        static IEnumerable<string> FilesIn(CommandLine line) => SystemFile().Matches($"{line.Program} {line.Arguments}").Select(match => match.Value);
    }

    /// <summary>Only read by PowerShell, and not run: a script that it cannot read would do nothing, without a word.</summary>
    [Fact]
    public async Task Scripts_AreReadByPowerShell()
    {
        // Arrange
        var scripts = ReadyMade.All.SelectMany(item => item.Entries.Append(item.Command)).Where(entry => entry.Settings.Line.Program.EndsWith("powershell.exe", StringComparison.Ordinal))
            .Select(entry => (entry.Id, Script: StartPreview.Split(entry.Settings.Line.Arguments).SkipWhile(argument => argument != "-Command").ElementAt(1))).ToList();
        const string reader = "$errors=$null; [void][Management.Automation.Language.Parser]::ParseInput([Console]::In.ReadToEnd(),[ref]$null,[ref]$errors); $errors | ForEach-Object { $_.Message }";

        foreach (var (id, script) in scripts)
        {
            // Act
            using var powerShell = Process.Start(new ProcessStartInfo("powershell.exe", ["-NoProfile", "-NonInteractive", "-Command", reader])
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
            })!;
            await powerShell.StandardInput.WriteAsync(script);
            powerShell.StandardInput.Close();

            // Assert
            (await powerShell.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken)).Should().BeEmpty("of {0}", id);
            script.Should().NotContain("\"");
        }

        scripts.Should().HaveCountGreaterThan(10);
    }

    [GeneratedRegex(@"%SystemRoot%\\[\w.\\]+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SystemFile();
}
