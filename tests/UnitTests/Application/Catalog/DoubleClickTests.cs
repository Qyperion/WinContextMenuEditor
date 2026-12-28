using AwesomeAssertions;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Catalog;

public class DoubleClickTests
{
    private const string Shell = @"HKLM\Software\Classes\Made\shell";

    private static readonly (string, object)[] Hidden =
        [("HideBasedOnVelocityId", 0x639bc8), ("CommandFlags", 0x8), ("LegacyDisable", ""), ("ProgrammaticAccessOnly", ""), ("Extended", "")];

    /// <summary>Each line was seen on the menu of Windows; the integration tests ask it again.</summary>
    [Theory]
    [InlineData("open! view", null, "open", "view")]
    [InlineData("add! open", null, "open", "open")]
    [InlineData("add open! view", null, "open", "add")]
    [InlineData("add! view", null, "add", "view")]
    [InlineData("open view!", "view", "view", "open")]
    [InlineData("open view! zoom", "view, zoom", "view", "zoom")]
    [InlineData("open view!", "gone, view", "view", "open")]
    [InlineData("open!", "open", "open", null)]
    [InlineData("open! view", "view, open", "view", "view")]
    [InlineData("add! view", "add", "add", "view")]
    [InlineData("open!", "gone", null, null)]
    [InlineData("open! view!", "view", "view", null)]
    public void DefaultCommand_IsTheOneOfWindows(string commands, string? named, string? plain, string? marked)
    {
        // Act & Assert
        Of(null).Should().Be(plain);
        Of(("HideBasedOnVelocityId", 1)).Should().Be(plain, "that feature hides nothing");
        Of(("CommandFlags", 0x20)).Should().Be(plain);
        foreach (var mark in Hidden)
            Of(mark).Should().Be(marked, mark.Item1);
        Of(("NeverDefault", "")).Should().Be(plain is not null && commands.Split(' ').Contains($"{plain}!") ? null : plain, "Windows looks for no other in the class");

        string? Of((string, object)? mark)
        {
            var registry = new FakeRegistry().Add(Shell, named is null ? [] : [("", named)]);
            foreach (var command in commands.Split(' '))
                registry.Add($@"{Shell}\{command.TrimEnd('!')}", mark is { } given && command.EndsWith('!') ? [given] : []);
            return DoubleClick.OfClass(registry, new RegistryLocation(Hive.CurrentUser, @"Software\Classes\Made\shell"), new RegistryLocation(Hive.LocalMachine, @"Software\Classes\Made\shell"));
        }
    }

    /// <summary>A class makes the command, and Windows asks that one whether it is there. The integration tests ask the menu again.</summary>
    [Theory]
    [InlineData("{ABCDEF01-2222-3333-4444-555555555555}", "", "add")]
    [InlineData("{ABCDEF01-2222-3333-4444-555555555555}", "HideBasedOnVelocityId", "add")]
    [InlineData("{ABCDEF01-2222-3333-4444-555555555555}", "CommandFlags", "add")]
    [InlineData("{ABCDEF01-2222-3333-4444-555555555555}", "LegacyDisable", "view")]
    [InlineData("{ABCDEF01-2222-3333-4444-555555555555}", "ProgrammaticAccessOnly", "view")]
    [InlineData("-{ABCDEF01-2222-3333-4444-555555555555}", "", "add")]
    [InlineData("-{ABCDEF01-2222-3333-4444-555555555555}", "HideBasedOnVelocityId", "view")]
    public void MarkedCommandOfAClass_IsPassedOver_OnlyWhereTheMarkCounts(string handler, string mark, string expected)
    {
        // Arrange
        var registry = new FakeRegistry().Add($@"{Shell}\view").Add($@"{Shell}\add", [("ExplorerCommandHandler", handler), .. Hidden.Where(hidden => hidden.Item1 == mark)]);

        // Act & Assert
        DoubleClick.OfClass(registry, new RegistryLocation(Hive.LocalMachine, @"Software\Classes\Made\shell")).Should().Be(expected);
    }

    [Theory]
    [InlineData("zed", false)] // it would come first by its name
    [InlineData("play", true)]
    [InlineData("open", true)]
    public void OwnCommand_IsNotAdded_WhereADoubleClickWouldDoSomethingElse(string command, bool isAdded)
    {
        // Arrange
        var system = new FakeSystem();
        system.Registry.Add($@"{Shell}\{command}\command", ("", "tool.exe")).Add(@"HKLM\Software\Classes\.made", ("", "Made")).Add(@"HKCU\Software\Classes");
        var before = system.Registry.Snapshot;
        var draft = new CommandDraft(new CommandSettings { Name = "Mine", Line = new CommandLine("notepad.exe", "\"%V\"") });
        var plan = new CommandPlanner(system.Registry).Add(draft, [new MenuPlace("Made")], Hive.CurrentUser, "WinContextMenuEditor.Mine");
        var log = new FakeChangeLog();

        // Act
        var make = () => new ChangeRunner(system.Registry, system.Files, new ChangeWriter(system.Registry, system.Files), new ChangeWriter(system.Registry), log, TimeProvider.System).Make(plan);

        // Assert
        if (isAdded)
        {
            make.Should().NotThrow();
            return;
        }

        make.Should().Throw<DoubleClickException>();
        system.Registry.Snapshot.Should().Be(before);
        log.Read().Changes.Should().BeEmpty();
    }
}
