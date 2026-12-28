using AwesomeAssertions;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Commands;

public class CommandReaderTests
{
    private const string Verb = @"HKLM\Software\Classes\*\shell\Tool";
    private const string Store = $@"HKLM\{RegistryLocation.CommandStore}";

    private static readonly CommandKey Key = new(MenuPlace.AllFiles, new RegistryLocation(Hive.LocalMachine, @"Software\Classes\*\shell\Tool"));

    private readonly FakeSystem _system = new FakeSystem().WithFile(@"C:\tool.exe");

    private CommandReader Reader => new(_system.Registry, _system, _system);

    [Fact]
    public void Command_IsReadWithAllItsSettings()
    {
        // Arrange
        _system.WithText("@tool.dll,-1", "Open with &Tool");
        _system.Registry.Add(Verb, ("MUIVerb", "@tool.dll,-1"), ("Icon", "tool.ico,2"), ("position", "bottom"), ("Extended", ""), ("HasLUAShield", ""), ("OnlyInBrowserWindow", ""),
                ("NoWorkingDirectory", ""), ("NeverDefault", ""), ("ShowAsDisabledIfHidden", ""), ("MultiSelectModel", "player"), ("AppliesTo", "System.Size:>0"))
            .Add($@"{Verb}\command", ("", @"C:\tool.exe /x"));

        // Act
        var command = Reader.Read([Key])!;

        // Assert
        command.Settings.Should().Be(new CommandSettings
        {
            Name = "Open with &Tool",
            Line = new CommandLine(@"C:\tool.exe", "/x"),
            Icon = "tool.ico,2",
            Position = CommandPosition.Bottom,
            SelectionLimit = SelectionLimit.None,
            NeedsShift = true,
            HasShield = true,
            IsOnlyInExplorer = true,
            KeepsWorkingFolder = true,
            IsNeverDefault = true,
            IsGrayWhenUnavailable = true,
        });
        (command.Condition, command.IsSubmenu, command.IsRunByCode).Should().Be(("System.Size:>0", false, false));
    }

    [Theory]
    [InlineData("ExplorerCommandHandler", null, true, true)]
    [InlineData(null, "DelegateExecute", true, false)]
    [InlineData(null, null, false, false)]
    public void CommandOfAClass_HasNoProgramToChange(string? value, string? commandValue, bool isRunByCode, bool isNamedByCode)
    {
        // Arrange
        _system.Registry.Add(Verb, value is null ? [] : [(value, "{…}")]).Add($@"{Verb}\command", commandValue is null ? [] : [(commandValue, "{…}")]);

        // Act
        var command = Reader.Read([Key])!;

        // Assert
        (command.IsRunByCode, command.IsNamedByCode).Should().Be((isRunByCode, isNamedByCode));
        command.Settings.Name.Should().Be("Tool");
    }

    [Fact]
    public void CommandThatIsGone_IsNull()
    {
        // Act & Assert
        Reader.Read([Key]).Should().BeNull();
        Reader.ReadSubmenu(Key).Should().BeNull();
    }

    [Fact]
    public void ValueOfTheUser_IsChangedWhereWindowsTakesItFrom()
    {
        // Arrange
        const string ofUser = @"HKCU\Software\Classes\*\shell\Tool";
        _system.Registry.Add(Verb, ("MUIVerb", "Old"), ("Extended", ""), ("Icon", "a.ico")).Add(ofUser, ("MUIVerb", "Mine"), ("Extended", ""));
        var before = Reader.Read([Key])!.Settings;

        // Act
        var plan = new CommandPlanner(_system.Registry).Edit([Key], before, before with { Name = "New", NeedsShift = false, Icon = "b.ico" });

        // Assert
        plan.Writes.Cast<RegistryWrite>().Select(write => write.Key.Hive).Should().Equal(Hive.CurrentUser, Hive.LocalMachine, Hive.CurrentUser, Hive.LocalMachine);
        plan.Subject.Should().Be("New");
    }

    [Fact]
    public void Limit_CountsWhatIsInside_ButNoLines_AndNothingThatIsOff()
    {
        // Arrange
        _system.Registry.Add(Verb, ("SubCommands", "")).Add($@"{Verb}\shell\a").Add($@"{Verb}\shell\b", ("CommandFlags", 8)).Add($@"{Verb}\shell\c", ("SubCommands", ""))
            .Add($@"{Verb}\shell\c\shell\x").Add($@"{Verb}\shell\c\shell\y", ("SubCommands", "Windows.copy;|;Windows.paste;Windows.off"))
            .Add($@"{Verb}\shell\d", ("HideBasedOnVelocityId", 0x639bc8), ("SubCommands", "")).Add($@"{Verb}\shell\d\shell\z").Add($@"{Store}\Windows.off", ("HideBasedOnVelocityId", 0x639bc8));

        // Act
        var count = Reader.CountEntries(Key);

        // Assert
        count.Should().Be(6);
    }

    [Theory]
    [InlineData("HideBasedOnVelocityId", 0x639bc8, false)]
    [InlineData("HideBasedOnVelocityId", 1, true)]
    [InlineData("LegacyDisable", "", true)]
    [InlineData("ProgrammaticAccessOnly", "", true)]
    [InlineData("TurnedOff", "", true)]
    public void EntryOfASubmenu_IsTurnedOffByOneMarkOnly(string name, object value, bool isOn)
    {
        // Arrange
        _system.Registry.Add(Verb, ("SubCommands", "")).Add($@"{Verb}\shell\a", (name, value));

        // Act
        var submenu = Reader.ReadSubmenu(Key)!;

        // Assert
        submenu.Entries.Single().IsOn.Should().Be(isOn, "Windows heeds the others only outside of a submenu");
    }

    /// <summary>Seen on the real menu: of an entry that a class makes the mark alone hides nothing.</summary>
    [Theory]
    [InlineData("{ABCDEF01-2222-3333-4444-555555555555}", true)]
    [InlineData("-{ABCDEF01-2222-3333-4444-555555555555}", false)]
    [InlineData("", false)]
    public void EntryThatAClassMakes_IsOff_OnlyWithoutThatClass(string handler, bool isOn)
    {
        // Arrange
        _system.Registry.Add(Verb, ("SubCommands", "")).Add($@"{Verb}\shell\a", ("ExplorerCommandHandler", handler), ("HideBasedOnVelocityId", 0x639bc8));

        // Act & Assert
        Reader.ReadSubmenu(Key)!.Entries.Single().IsOn.Should().Be(isOn);
    }

    [Theory]
    [InlineData(@"C:\my tools\show.bat", "\"%V\" \"%FileName%\" --тест", false, CommandWindow.Usual)]
    [InlineData(@"C:\100% mine\tool.exe", "/c copy \"%V\" & ping", false, CommandWindow.Hidden)]
    [InlineData(@"C:\tool.exe", "", true, CommandWindow.Usual)]
    [InlineData(@"C:\tool.exe", "\"%V\"", false, CommandWindow.Usual)]
    public void EntryOfASubmenu_TellsWhatTheUserWrote_AndNotWhatStartsIt(string program, string arguments, bool asAdministrator, CommandWindow window)
    {
        // Arrange
        var stored = new CommandLine(program, arguments, asAdministrator, window).For(MenuPlace.AllFiles).Text!;
        _system.Registry.Add(Verb, ("SubCommands", "")).Add($@"{Verb}\shell\a\command", ("", stored));

        // Act
        var submenu = Reader.ReadSubmenu(Key)!;

        // Assert
        submenu.Entries.Single().Command.Should().Be($"\"{program}\" {arguments}".Trim());
    }

    [Fact]
    public void EntryOfAList_IsACommandOfWindows_AndStaysAsItIs()
    {
        // Arrange
        _system.Registry.Add(Verb, ("SubCommands", "Windows.copy;Windows.paste")).Add($@"{Store}\Windows.copy", ("HideBasedOnVelocityId", 0x639bc8));

        // Act
        var plan = new CommandPlanner(_system.Registry).SwitchEntry([Key], 1, "Windows.paste", "Paste", isOn: false);

        // Assert
        Reader.ReadSubmenu(Key)!.Entries.Select(entry => entry.IsOn).Should().Equal(false, true);
        plan.Writes.Should().BeEmpty();
    }

    [Fact]
    public void SubmenuThatLeadsToItself_IsCountedOnce()
    {
        // Arrange
        _system.Registry.Add(Verb, ("ExtendedSubCommandsKey", @"*\shell\Tool")).Add($@"{Verb}\shell\Again", ("ExtendedSubCommandsKey", @"*\shell\Tool"));

        // Act
        var count = Reader.CountEntries(Key);

        // Assert
        count.Should().Be(1);
    }

    [Fact]
    public void StoreOfWindows_GivesTheCommandsWithAText()
    {
        // Arrange
        _system.WithText("@shell32.dll,-1", "&Копіювати");
        _system.Registry.Add($@"{Store}\Windows.copy", ("MUIVerb", "@shell32.dll,-1"), ("Description", "Copies.")).Add($@"{Store}\Windows.navpane").Add($@"{Store}\Windows.old", ("MUIVerb", "Old"), ("HideBasedOnVelocityId", 0x639bc8));

        // Act
        var commands = Reader.StoreCommands();

        // Assert
        commands.Should().Equal(new StoreCommand("Windows.copy", "Копіювати", "Copies.", Icon: null));
    }

    /// <summary>The menu asks the class for the text and nothing else, as the real one of Windows showed. The name is for this app.</summary>
    [Fact]
    public void CopyOfAStoredCommand_WhoseClassGivesTheText_HasANameToo()
    {
        // Arrange
        _system.Registry.Add($@"{Store}\Windows.CopyToMenu", ("ExplorerCommandHandler", "{…}"), ("Icon", "x.dll")).Add(Verb, ("SubCommands", ""));

        // Act
        var plan = new CommandPlanner(_system.Registry).AddEntry([Key], new StoreCommandDraft("Windows.CopyToMenu", "Copy to & more"), 0);
        new ChangeWriter(_system.Registry).Write(plan.Writes);

        // Assert
        Reader.ReadSubmenu(Key)!.Entries.Should().ContainSingle().Which.Name.Should().Be("Copy to & more");
    }

    [Fact]
    public void CopyOfAStoredCommand_LeavesTheRightsOfWindowsBehind()
    {
        // Arrange
        _system.Registry.Add($@"{Store}\Windows.copy", ("MUIVerb", "Copy"), ("CanonicalName", "{…}")).WithRights($@"{Store}\Windows.copy", "O:TI");
        _system.Registry.Add(Verb, ("SubCommands", ""));

        // Act
        var plan = new CommandPlanner(_system.Registry).AddEntry([Key], new StoreCommandDraft("Windows.copy", "Copy"), 0);

        // Assert
        var copy = plan.Writes.OfType<WinContextMenuEditor.Application.Changes.KeyWrite>().Last();
        copy.Key.Name.Should().Be("010.Windows.copy");
        copy.After!.Rights.Should().BeNull();
        copy.After.Values.Should().HaveCount(2);
    }
}
