using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Commands;

public class OwnCommandTests
{
    private static readonly CommandSettings Settings = new() { Name = "My &tool", Line = new CommandLine(@"C:\tool.exe", "\"%1\"") };

    private readonly FakeSystem _system = new();

    public OwnCommandTests()
    {
        _system.Registry.Add(@"HKCU\Software\Classes").Add(@"HKLM\Software\Classes\*\shell\Other", ("", "Other"));
        Make(new CommandPlanner(_system.Registry).Add(new CommandDraft(Settings), [MenuPlace.AllFiles, MenuPlace.Drive], Hive.CurrentUser, OwnCommand.KeyPrefix + "Tool"));
    }

    private MenuCatalog Catalog => _system.ReadCatalog();

    [Fact]
    public void CommandInTwoPlaces_IsOneOfTheUser()
    {
        // Act
        var page = CatalogPage.OfOwn(Catalog, hidesTurnedOff: false);

        // Assert
        var item = page.Groups.Single().Items.Should().ContainSingle().Subject;
        item.Name.Should().Be("My tool");
        item.Places.Should().Equal(MenuPlace.AllFiles, MenuPlace.Drive);
        item.Targets.Should().Equal(ClickTarget.Files, ClickTarget.Drives);
        item.NeedsAdministrator.Should().BeFalse();
        Catalog.Items.OfType<ShellVerb>().Where(verb => verb.IsOwn).Should().HaveCount(2).And.AllSatisfy(verb => Catalog.WholeOf(verb).Should().BeOfType<OwnCommand>());
        Catalog.WholeOf(Catalog.Items.Single(found => found.Name == "Other")).Should().BeOfType<ShellVerb>();
    }

    [Fact]
    public void EachPlace_GetsTheLineThatWorksThere()
    {
        // Act
        var lines = Catalog.OwnCommands.Single().Parts.Select(part => ((ShellVerb)part).Command);

        // Assert
        lines.Should().Equal("\"C:\\tool.exe\" \"%1\"", "\"C:\\tool.exe\" \"%1\\.\"");
    }

    [Fact]
    public void CommandThatIsOffInOnePlace_IsOn_AndTurnedOffAsAWhole()
    {
        // Arrange
        Make(_system.PlannerOf(Catalog).TurnOff([Catalog.OwnCommands.Single().Parts[0]], "My tool"));
        var item = Catalog.OwnCommands.Single();
        item.State.Should().Be(MenuItemState.Enabled);

        // Act
        Make(_system.PlannerOf(Catalog).TurnOff([item], item.Name));

        // Assert
        Catalog.OwnCommands.Single().State.Should().Be(MenuItemState.Disabled);
        Make(_system.PlannerOf(Catalog).TurnOn([Catalog.OwnCommands.Single()], item.Name));
        Catalog.OwnCommands.Single().Parts.Should().AllSatisfy(part => part.State.Should().Be(MenuItemState.Enabled));
    }

    /// <summary>Whoever switches a command twice in a row does it in a list that is still the old one.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CommandSwitchedInAnOlderList_IsPlannedForAsItIsNow(bool isOfPart)
    {
        // Arrange
        Make(_system.PlannerOf(Catalog).TurnOff([Catalog.OwnCommands.Single()], "My tool"));
        MenuItem old = isOfPart ? Catalog.OwnCommands.Single().Parts[0] : Catalog.OwnCommands.Single();
        Make(_system.PlannerOf(Catalog).TurnOn([Catalog.OwnCommands.Single()], "My tool"));
        var catalog = Catalog;

        // Act
        var now = catalog.WholeOf(catalog.Find(old)!);
        Make(_system.PlannerOf(catalog).TurnOff([now], now.Name));

        // Assert
        old.State.Should().Be(MenuItemState.Disabled);
        Catalog.OwnCommands.Single().State.Should().Be(MenuItemState.Disabled);
    }

    [Theory]
    [InlineData(CommandMenus.Classic, true)]
    [InlineData(CommandMenus.Modern, true)]
    [InlineData(CommandMenus.Both, true)]
    [InlineData(CommandMenus.Both, false)]
    public void CommandOfAnAdministrator_SaysSo_InWhicheverMenuItIs(CommandMenus menus, bool asAdministrator)
    {
        // Arrange
        var settings = Settings with { Name = "Rights", Line = Settings.Line with { AsAdministrator = asAdministrator } };

        // Act
        Make(new CommandPlanner(_system.Registry).Add(new CommandDraft(settings), [MenuPlace.AllFiles], Hive.CurrentUser, OwnCommand.KeyPrefix + "Rights", menus));

        // Assert
        var command = Catalog.OwnCommands.Single(own => own.Name == "Rights");
        command.AsAdministrator.Should().Be(asAdministrator);
        command.Parts.Should().AllSatisfy(part => part.AsAdministrator.Should().Be(asAdministrator));
    }

    [Fact]
    public void CommandOfTheModernMenu_IsTurnedOffAndOnAgain()
    {
        // Arrange
        Make(new CommandPlanner(_system.Registry).Add(new CommandDraft(Settings with { Name = "Modern" }), [MenuPlace.AllFiles], Hive.CurrentUser, OwnCommand.KeyPrefix + "Modern", CommandMenus.Modern));
        var before = _system.Registry.Snapshot;

        // Act
        Make(_system.PlannerOf(Catalog).TurnOff([Verb()], "Modern"));
        var off = Verb().State;
        Make(_system.PlannerOf(Catalog).TurnOn([Verb()], "Modern"));

        // Assert
        off.Should().Be(MenuItemState.Disabled);
        Verb().State.Should().Be(MenuItemState.Enabled);
        _system.Registry.Snapshot.Should().Be(before);

        ModernVerb Verb() => Catalog.Items.OfType<ModernVerb>().Single();
    }

    [Fact]
    public void AnotherPlace_GetsTheWholeCommand_WithItsOwnLine()
    {
        // Arrange
        var part = (ShellVerb)Catalog.OwnCommands.Single().Parts[0];
        _system.Registry.Add(part.Key.ToString(), ("Unknown", 7));
        var keys = CommandKey.Of(Catalog.OwnCommands.Single().Parts);

        // Act
        Make(new CommandPlanner(_system.Registry).Edit(keys, Settings, Settings, [MenuPlace.DirectoryBackground]));

        // Assert
        var moved = Catalog.OwnCommands.Single().Parts.Should().ContainSingle().Subject.Should().BeOfType<ShellVerb>().Subject;
        moved.Place.Should().Be(MenuPlace.DirectoryBackground);
        moved.Key.Name.Should().Be(part.Key.Name, "it is the same command");
        moved.Command.Should().Be("\"C:\\tool.exe\" \"%V\\.\"");
        _system.Registry.Read(moved.Key)!.Values["Unknown"].Should().Be(RegistryValue.OfNumber(7));
    }

    [Theory]
    [InlineData("edit")]
    [InlineData("turn off")]
    public void CommandDeletedWhileItWasOnTheScreen_DoesNotComeBack(string action)
    {
        // Arrange
        var catalog = Catalog;
        var command = catalog.OwnCommands.Single();
        var ofOthers = new WriteList(_system.Registry);
        ofOthers.Delete(((ShellVerb)command.Parts[1]).Key);
        new ChangeWriter(_system.Registry).Write(ofOthers.Writes);
        var before = _system.Registry.Snapshot;
        var planner = _system.PlannerOf(catalog);

        // Act
        var plan = () => action is "edit"
            ? planner.Commands.Edit(CommandKey.Of(command.Parts), Settings, Settings with { Name = "Renamed" })
            : planner.TurnOff([command.Parts[1]], command.Name);

        // Assert
        if (action is "edit")
            plan.Should().Throw<ChangeConflictException>().Which.Place.Should().Be(((ShellVerb)command.Parts[1]).Key.ToString());
        else
            plan().Writes.Should().BeEmpty();
        _system.Registry.Snapshot.Should().Be(before);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EntryThatIsAnotherOneByNow_IsLeftAlone(bool isList)
    {
        // Arrange
        var submenu = AddSubmenu(isList ? null : "", "010.A", "020.B", "030.C");
        if (isList)
            _system.Registry.Add(submenu[0].Location.ToString(), ("SubCommands", "010.A;020.B;030.C"));
        var planner = new CommandPlanner(_system.Registry);
        Make(planner.DeleteEntry(submenu, 0, "010.A", "A"));
        var before = _system.Registry.Snapshot;

        // Act
        var delete = () => planner.DeleteEntry(submenu, 1, "020.B", "B");
        var move = () => planner.MoveEntry(submenu, 2, 1, "030.C", "C");

        // Assert
        delete.Should().Throw<ChangeConflictException>("C is there now");
        move.Should().Throw<ChangeConflictException>("nothing is there any more");
        _system.Registry.Snapshot.Should().Be(before);
    }

    [Fact]
    public void EntryAtAnotherPlaceOfTheSecondMenu_IsFoundByItsName()
    {
        // Arrange
        var submenu = AddSubmenu("", "010.A", "020.B", "030.C");
        _system.Registry.Add($@"{submenu[1].Location}\shell\005.Other", ("MUIVerb", "Other"));

        // Act
        Make(new CommandPlanner(_system.Registry).DeleteEntry(submenu, 1, "020.B", "B"));

        // Assert
        EntriesOf(submenu[0]).Should().Equal("010.A", "030.C");
        EntriesOf(submenu[1]).Should().Equal("005.Other", "010.A", "030.C");

        IEnumerable<string> EntriesOf(CommandKey key) => new CommandReader(_system.Registry, _system, _system).ReadSubmenu(key)!.Entries.Select(entry => entry.KeyName);
    }

    [Fact]
    public void ReadyMadeCommands_KeepTheirRules()
    {
        // Assert
        ReadyMade.All.SelectMany(item => item.Entries.Append(item.Command)).Select(entry => entry.Id).Should().OnlyHaveUniqueItems();
        ReadyMade.All.Should().AllSatisfy(item =>
        {
            item.Places.Should().NotBeEmpty();
            item.Entries.Count.Should().BeLessThanOrEqualTo(CommandReader.MostEntries);
            foreach (var settings in item.Entries.Append(item.Command).Where(entry => entry.StoreName is null).Select(entry => entry.Settings))
            {
                new CommandRules(new FakeSystem()).Check(settings, settings with { Line = settings.Line with { Arguments = "" } }, hasProgram: true, item.Places, choosesPlaces: true).Should().BeEmpty();
                settings.Line.Program.Should().Match(program => program.Length == 0 || program.StartsWith('%'), "a bare name could be another program");
                StartedBy(settings.Line).Should().AllSatisfy(program => program.Should().StartWith("%", "it is looked for in the folder that was clicked first"));
            }
        });

        // What cmd starts one after another, and what the console of Windows opens.
        static IEnumerable<string> StartedBy(CommandLine line) => Path.GetFileName(line.Program) switch
        {
            "cmd.exe" => line.Arguments[3..].Split('&', StringSplitOptions.TrimEntries).Select(command => command.Split(' ')).Select(words => words[0] is "start" ? words[1] : words[0]).Where(program => program is not "pushd"),
            "mmc.exe" => [line.Arguments],
            _ => [],
        };
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Terminal_IsOfferedWhereItIs(bool isThere)
    {
        // Arrange
        var terminal = ReadyMade.All.First(item => item.Id == "TerminalHere");
        _system.WithFile(terminal.Command.Settings.Line.Program);
        if (isThere)
            _system.WithFile(@"%LOCALAPPDATA%\Microsoft\WindowsApps\wt.exe");

        // Act
        var isAvailable = terminal.IsAvailable(_system, _system.Registry);

        // Assert
        isAvailable.Should().Be(isThere, "the script that starts it is run by another program");
    }

    /// <summary>A submenu in two places.</summary>
    private CommandKey[] AddSubmenu(string? subCommands, params string[] entries)
    {
        CommandKey[] keys = [.. new[] { MenuPlace.AllFiles, MenuPlace.Directory }.Select(place => CommandPlanner.KeyIn(place, Hive.CurrentUser, OwnCommand.KeyPrefix + "Menu"))];
        foreach (var key in keys)
        {
            _system.Registry.Add(key.Location.ToString(), ("SubCommands", subCommands ?? string.Join(';', entries)));
            foreach (var entry in subCommands is null ? [] : entries)
                _system.Registry.Add($@"{key.Location}\shell\{entry}", ("MUIVerb", entry));
        }

        return keys;
    }

    private void Make(ChangePlan plan) => new ChangeWriter(_system.Registry).Write(plan.Writes);
}
