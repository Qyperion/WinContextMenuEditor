using AwesomeAssertions;

using System.ComponentModel;
using System.Runtime.CompilerServices;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>A command that is tried in the form gets what the real menus give it: a trial that did something else would be worse than none.</summary>
public sealed class TriedCommandTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(1);

    private readonly TemporaryRegistry _registry = new();
    private readonly ArgumentsProgram _fromMenu = new("From the menu [1]");
    private readonly ArgumentsProgram _fromForm = new("From the form [1]");
    private readonly string _folder = Directory.CreateTempSubdirectory("WinContextMenuEditor.Tests. a & b.").FullName;

    public TriedCommandTests() => _registry.Write(new RegistryLocation(Hive.CurrentUser, RegistryLocation.Classes));

    public void Dispose()
    {
        _registry.Dispose();
        _fromMenu.Dispose();
        _fromForm.Dispose();
        TemporaryFolder.Delete(_folder);
    }

    [Theory]
    [InlineData(CommandMenus.Modern, "Q&A.txt", "\"%V\" \"%FileName%\" \"%BaseName%\" \"%Extension%\" \"--in=%W\"")]
    [InlineData(CommandMenus.Modern, "it's $(calc) `x` 100% %TEMP% [1] #a;^.txt", "\"%V\" 50% \"%SystemDrive%\"")]
    [InlineData(CommandMenus.Classic, "Q&A.txt", "\"%V\" \"%1\" \"--in=%W\\\"")]
    [InlineData(CommandMenus.Classic, "it's $(calc) `x` 100% [1] #a;^.txt", "\"%V\" 50% \"%SystemDrive%\"")]
    public async Task Program_GetsTheSameAsFromTheMenu(CommandMenus menus, string name, string arguments)
    {
        // Arrange
        var file = Path.Combine(_folder, name);
        await File.WriteAllTextAsync(file, "x", TestContext.Current.CancellationToken);

        // Act
        var expected = await _fromMenu.StartsOfAsync(1, () => ChooseAsync(menus, _fromMenu.ExecutablePath, arguments, file));
        var outcome = new StrongBox<StartOutcome?>(null);
        var tried = await _fromForm.StartsOfAsync(1, async () => outcome.Value = await TryAsync(menus, _fromForm.ExecutablePath, arguments, file));

        // Assert
        tried.Single().Arguments.Should().Equal(expected.Single().Arguments);
        tried.Single().Folder.Should().BeEquivalentTo(expected.Single().Folder);
        outcome.Value.Should().Be(new StartOutcome(IsRefused: false, ExitCode: 0));
    }

    /// <summary>The Command Prompt reads the line of a batch file once more.</summary>
    [Theory]
    [InlineData(CommandMenus.Modern)]
    [InlineData(CommandMenus.Classic)]
    public async Task BatchFile_GetsTheSameAsFromTheMenu(CommandMenus menus)
    {
        // Arrange
        var file = Path.Combine(_folder, "Q&A 100%.txt");
        await File.WriteAllTextAsync(file, "x", TestContext.Current.CancellationToken);

        // Act
        var expected = await _fromMenu.StartsOfAsync(1, () => ChooseAsync(menus, BatchOf(_fromMenu), "\"%V\" end", file));
        var tried = await _fromForm.StartsOfAsync(1, () => TryAsync(menus, BatchOf(_fromForm), "\"%V\" end", file));

        // Assert
        tried.Single().Arguments.Should().Equal(expected.Single().Arguments).And.StartWith(file);

        static string BatchOf(ArgumentsProgram program)
        {
            var batch = Path.ChangeExtension(program.ExecutablePath, ".bat");
            File.WriteAllText(batch, $"@\"{program.ExecutablePath}\" %1 %2\r\n");
            return batch;
        }
    }

    [Fact]
    public async Task ProgramThatIsNotThere_IsToldWithTheReasonOfWindows()
    {
        // Act
        var start = () => TryAsync(CommandMenus.Modern, Path.Combine(_folder, "gone.exe"), "", _folder);

        // Assert
        (await start.Should().ThrowAsync<IOException>()).WithInnerException<Win32Exception>().Which.NativeErrorCode.Should().Be(2);
    }

    [Theory]
    [InlineData("/c exit 7", 7)]
    [InlineData("/c ping -n 30 127.0.0.1 >nul", null)]
    public async Task EndOfTheProgram_IsToldWhenItComesSoon(string arguments, int? expected)
    {
        // Arrange
        var command = new CommandLine(Path.Combine(Environment.SystemDirectory, "cmd.exe"), arguments, Window: CommandWindow.Hidden);
        var launches = Trial.Of(new CommandSettings { Name = "Tool", Line = command }, MenuPlace.Directory, CommandMenus.Modern, [_folder]);

        // Act
        var outcome = await new Starter().StartAsync(launches, window: 0, expected is null ? TimeSpan.FromSeconds(1) : Patience);

        // Assert
        outcome.Should().Be(new StartOutcome(IsRefused: false, expected));
    }

    private static CommandSettings SettingsOf(string program, string arguments) =>
        new() { Name = "Tool", Line = new CommandLine(program, arguments, Window: CommandLine.IsProgram(program) && program.EndsWith(".bat", StringComparison.Ordinal) ? CommandWindow.Hidden : CommandWindow.Usual) };

    private static Task<StartOutcome> TryAsync(CommandMenus menus, string program, string arguments, string clicked) =>
        new Starter().StartAsync(Trial.Of(SettingsOf(program, arguments), MenuPlace.AllFiles, menus, [clicked]), window: 0, Patience);

    private async Task ChooseAsync(CommandMenus menus, string program, string arguments, string clicked)
    {
        var draft = new CommandDraft(SettingsOf(program, arguments));
        new ChangeWriter(_registry).Write(new CommandPlanner(_registry).Add(draft, [MenuPlace.AllFiles], Hive.CurrentUser, CommandPlanner.NewKeyName(draft), menus).Writes);
        if (menus is CommandMenus.Modern)
            await OpenedMenu.ForAsync(_registry, "Tool", isClassic: false, isInTree: false, ("file", clicked));
        else
            ClassicMenu.StartUnseen(_registry, clicked, "Tool", MenuPlace.AllFiles);
    }
}
