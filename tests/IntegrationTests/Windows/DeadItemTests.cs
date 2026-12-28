using AwesomeAssertions;

using Microsoft.Win32;

using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>For tests that change what the whole process has, such as its variables: no other runs meanwhile.</summary>
[CollectionDefinition(nameof(AloneInTheProcess), DisableParallelization = true)]
public sealed class AloneInTheProcess;

/// <summary>What Windows does with a command whose class or program is not there: it decides what counts as left behind.</summary>
[Collection(nameof(AloneInTheProcess))]
public sealed class DeadItemTests : IDisposable
{
    private const string NoClass = "{ABCDEF01-2222-3333-4444-555555555555}";

    private static readonly string File = Path.Combine(Environment.SystemDirectory, "notepad.exe");
    private static readonly RegistryLocation Verb = new(Hive.CurrentUser, @"Software\Classes\*\shell\Tool");

    private readonly TemporaryRegistry _registry = new();
    private readonly ArgumentsProgram _program = new("Tool");

    public DeadItemTests() => _registry.Write(Verb, ("", "Tool", RegistryValueKind.String));

    private string Menu => ClassicMenu.Of(_registry, File, MenuPlace.AllFiles);

    public void Dispose()
    {
        _registry.Dispose();
        _program.Dispose();
    }

    [Theory]
    [InlineData("", "ExplorerCommandHandler")]
    [InlineData("", "CommandStateHandler")]
    public void CommandWhoseClassHasASay_IsNotShownWithoutIt(string key, string value)
    {
        // Arrange
        WriteCommand($"\"{_program.ExecutablePath}\" \"%1\"");
        _registry.Write(new RegistryLocation(Hive.CurrentUser, @"Software\Classes\*\shell\Other"), ("", "Other", RegistryValueKind.String));
        _registry.Write(new RegistryLocation(Hive.CurrentUser, @"Software\Classes\*\shell\Other\command"), ("", "cmd.exe", RegistryValueKind.String));
        var before = Menu;

        // Act
        _registry.Write(key.Length == 0 ? Verb : Verb.Child(key), (value, NoClass, RegistryValueKind.String));

        // Assert
        before.Should().Be("Other Tool");
        Menu.Should().Be("Other");
    }

    [Fact]
    public void CommandForAClassThatIsGone_IsShown_AndStartsNothing_WhateverItsCommandLine()
    {
        // Arrange
        WriteCommand($"\"{_program.ExecutablePath}\" \"%1\"");
        _registry.Write(Verb.Child("command"), ("DelegateExecute", NoClass, RegistryValueKind.String));

        // Act
        var isStarted = ClassicMenu.ChooseFirst(_registry, File, "Tool", MenuPlace.AllFiles);

        // Assert
        isStarted.Should().BeFalse();
    }

    [Theory]
    [InlineData("command", "", @"""C:\no such folder\gone.exe"" ""%1""", true)]
    [InlineData("command", "DelegateExecute", NoClass, true)]
    [InlineData("DropTarget", "CLSID", NoClass, true)]
    [InlineData("", "ExplorerCommandHandler", NoClass, false)]
    [InlineData("", "CommandStateHandler", NoClass, false)]
    public void SubmenuWithSomethingToRunOfItsOwn_IsShownWithoutIt(string key, string value, string data, bool isShown)
    {
        // Arrange
        _registry.DeleteValue(Verb, ""); // with a text there the submenu is empty
        _registry.Write(Verb, ("MUIVerb", "Tool", RegistryValueKind.String), ("SubCommands", "", RegistryValueKind.String));
        _registry.Write(Verb.Child(@"shell\In"), ("MUIVerb", "In", RegistryValueKind.String));
        _registry.Write(Verb.Child(@"shell\In\command"), ("", "cmd.exe", RegistryValueKind.String));
        var before = Menu;

        // Act
        _registry.Write(key.Length == 0 ? Verb : Verb.Child(key), (value, data, RegistryValueKind.String));
        var item = Menus.ReaderOf(_registry).Read().Items.Single();

        // Assert
        before.Should().Be("Tool(In)");
        (Menu == before).Should().Be(isShown);
        item.Problems.Should().HaveCount(isShown ? 0 : 1, "the app sees it as Windows does");
    }

    [Fact]
    public async Task CommandWhoseDropTargetIsGone_StartsItsProgram()
    {
        // Arrange
        WriteCommand($"\"{_program.ExecutablePath}\" \"%1\"");
        _registry.Write(Verb.Child("DropTarget"), ("CLSID", NoClass, RegistryValueKind.String));

        // Act
        var starts = await _program.StartsOfAsync(1, () => Task.FromResult(ClassicMenu.ChooseFirst(_registry, File, "Tool", MenuPlace.AllFiles)));

        // Assert
        starts.Single().Arguments.Should().ContainSingle().Which.Should().BeEquivalentTo(File);
    }

    [Theory]
    [InlineData("powershell.exe", true)] // registered under App Paths by Windows itself
    [InlineData("no such program.exe", false)]
    public void ProgramOfABareName_IsLookedForAmongThoseRegisteredByTheirNames(string program, bool isFound)
    {
        // Arrange
        WriteCommand($"\"{program}\" -NoProfile -WindowStyle Hidden -Command exit");
        var path = Environment.GetEnvironmentVariable("PATH");
        Environment.SetEnvironmentVariable("PATH", Environment.SystemDirectory);
        try
        {
            // Act
            var isStarted = ClassicMenu.ChooseFirst(_registry, File, "Tool", MenuPlace.AllFiles);

            // Assert
            isStarted.Should().Be(isFound);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", path);
        }
    }

    [Theory]
    [InlineData(".pif", "pif com exe bat cmd")]
    [InlineData(".com", "com exe bat cmd")]
    [InlineData(".exe", "exe bat cmd")]
    [InlineData(".bat", "bat cmd")]
    [InlineData(".cmd", "cmd")]
    [InlineData(null, "lnk dll vbs ps1")]
    public void ProgramWithoutItsExtension_IsTheFirstThatWindowsKnows(string? started, string there)
    {
        // Arrange
        using var folder = new TemporaryFolder();
        foreach (var extension in there.Split(' '))
        {
            // An empty one that Windows finds is the end of it: nothing is started, and what comes next is not tried.
            var path = folder.PathOf($"tool.{extension}");
            if ($".{extension}" == started && extension is not ("bat" or "cmd"))
                System.IO.File.Copy(Path.Combine(Environment.SystemDirectory, "whoami.exe"), path);
            else
                System.IO.File.WriteAllText(path, $".{extension}" == started ? "@exit" : "");
        }

        WriteCommand($"\"{folder.PathOf("tool")}\"");

        // Act
        var isStarted = ClassicMenu.ChooseFirst(_registry, File, "Tool", MenuPlace.AllFiles);
        var found = new WindowsFiles().Find(folder.PathOf("tool"));

        // Assert
        isStarted.Should().Be(started is not null);
        Path.GetExtension(found).Should().Be(started);
    }

    private void WriteCommand(string line) => _registry.Write(Verb.Child("command"), ("", line, RegistryValueKind.String));
}
