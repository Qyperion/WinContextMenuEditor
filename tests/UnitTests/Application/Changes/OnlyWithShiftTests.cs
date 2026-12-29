using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Changes;

/// <summary>Commands of the classic menu that the user has shown only while Shift is held down. That the value counts in a key of the user over one of all users, for a command
/// that a class makes as well, was measured on the real menus of Windows 26H2, and so was what becomes of such a key once the command is gone.</summary>
public class OnlyWithShiftTests
{
    private const string Classes = @"Software\Classes";
    private const string Verb = $@"{Classes}\*\shell\Tool";
    private const string ClassId = "{ABCDEF01-2222-3333-4444-555555555555}";

    private readonly FakeSystem _system = new();
    private readonly FakeChangeLog _log = new();

    public OnlyWithShiftTests() => _system.WithFile(@"C:\tool.exe", new FileDetails("Tool", "Tool Makers", "Tool")).WithFile(@"C:\tool.dll", new FileDetails("Tool", "Tool Makers", "Tool"))
        .WithFileType(".exe", "exefile").WithFileType(".made", "Made")
        .Registry.Add($@"HKCU\{Classes}").Add($@"HKLM\{Classes}\CLSID\{ClassId}\InprocServer32", ("", @"C:\tool.dll"))
        .Add($@"HKLM\{Classes}\.exe", ("", "exefile")).Add($@"HKLM\{Classes}\.made", ("", "Made"))
        .Add($@"HKLM\{Classes}\Directory\shell", ("", "none")).Add($@"HKLM\{Classes}\Folder\shell\open\command", ("", @"C:\tool.exe"));

    private FakeRegistry Registry => _system.Registry;

    private ChangeRunner Runner => new(Registry, _system.Files, new ChangeWriter(Registry, _system.Files), new ChangeWriter(Registry), _log, TimeProvider.System);

    [Theory]
    [InlineData("HKLM", @"*\shell\Tool")]
    [InlineData("HKLM", @"exefile\shell\Tool")]
    [InlineData("HKLM", @"Directory\shell\Tool")]
    [InlineData("HKCU", @"*\shell\Tool")]
    [InlineData("HKLM and HKCU", @"*\shell\Tool")]
    public void Command_IsShownToTheUserOnlyWithShift_AndAlwaysAgainExactlyAsItWas(string hives, string key)
    {
        // Arrange
        AddVerb("HKLM", @"exefile\shell\open");
        foreach (var hive in hives.Split(" and "))
            AddVerb(hive, key);
        var (before, items) = (Registry.Snapshot, Tools());

        // Act
        var plan = Planner().ForSeveral(ChangeKind.ShowOnlyWithShift, items);
        Runner.Make(plan);
        var rare = Tools();
        var back = Planner().ForSeveral(ChangeKind.ShowAlways, rare);
        Runner.Make(back);

        // Assert
        items.Should().AllSatisfy(item => (item.CanBeShownOnlyWithShift, item.CanBeShownAlways).Should().Be((true, false)));
        (plan.NeedsAdministrator, back.NeedsAdministrator).Should().Be((false, false));
        plan.Writes.OfType<ValueWrite>().Should().ContainSingle().Which.Key.Should().Be(new RegistryLocation(Hive.CurrentUser, $@"{Classes}\{key}"));
        rare.Should().HaveCount(items.Count).And.AllSatisfy(item => (((ShellVerb)item).NeedsShift, item.State, item.CanBeShownOnlyWithShift, item.CanBeShownAlways, ((ShellVerb)item).IsOnlyMark)
            .Should().Be((true, MenuItemState.Enabled, false, true, false)));
        Registry.Snapshot.Should().Be(before);
    }

    [Theory]
    [InlineData("extension")]
    [InlineData("command of this app")]
    [InlineData("command that is off")]
    [InlineData("command that its program shows only with Shift")]
    [InlineData("what a double-click does")]
    public void WhatDecidesForItself_IsLeftAlone(string which)
    {
        // Arrange
        switch (which)
        {
            case "extension":
                Registry.Add($@"HKLM\{Classes}\*\shellex\ContextMenuHandlers\Tool", ("", ClassId));
                break;
            case "command of this app":
                AddVerb("HKCU", $@"*\shell\{OwnCommand.KeyPrefix}Tool");
                break;
            case "what a double-click does":
                AddVerb("HKLM", @"Made\shell\open");
                break;
            default:
                AddVerb("HKLM");
                Registry.Add($@"HKLM\{Verb}", (which is "command that is off" ? "LegacyDisable" : "Extended", ""));
                break;
        }

        var item = Read().AllItems.Last(item => item.RegisteredIn is { Name: "Tool" or $"{OwnCommand.KeyPrefix}Tool" or "open", Path: not $@"{Classes}\Folder\shell\open" });

        // Act
        var plans = new[] { ChangeKind.ShowOnlyWithShift, ChangeKind.ShowAlways }.Select(kind => Planner().ForSeveral(kind, [item]));

        // Assert
        (item.CanBeShownOnlyWithShift, item.CanBeShownAlways).Should().Be((false, false));
        plans.Should().AllSatisfy(plan => plan.Writes.Should().BeEmpty());
    }

    [Fact]
    public void OfSeveral_ThoseThatCannotBeChanged_AreNamed()
    {
        // Arrange
        AddVerb("HKLM");
        Registry.Add($@"HKLM\{Classes}\*\shellex\ContextMenuHandlers\Tool", ("", ClassId));

        // Act
        var plan = Planner().ForSeveral(ChangeKind.ShowOnlyWithShift, Tools());

        // Assert
        plan.Items.Should().ContainSingle().Which.Should().BeOfType<ShellVerb>();
        plan.LeftAlone.Should().ContainSingle().Which.Should().BeOfType<ShellExtension>();
    }

    [Fact]
    public void CommandShownOnlyWithShift_StaysSo_WhenItIsTurnedOffAndOn()
    {
        // Arrange
        AddVerb("HKLM");
        Make(ChangeKind.ShowOnlyWithShift);
        var before = Registry.Snapshot;

        // Act
        Make(ChangeKind.TurnOff);
        var off = Tools().Single();
        Make(ChangeKind.TurnOn);

        // Assert
        (off.State, off.CanBeShownAlways).Should().Be((MenuItemState.Disabled, false));
        Registry.Snapshot.Should().Be(before);
    }

    /// <summary>A double-click passes over a command that is shown only with Shift, as over one that is turned off.</summary>
    [Fact]
    public void CommandWithoutWhichADoubleClickWouldDoSomethingElse_StaysAsItIs()
    {
        // Arrange
        AddVerb("HKLM", @"Made\shell\add");
        Registry.Add($@"HKLM\{Classes}\Made\shell\add", ("NeverDefault", ""));
        AddVerb("HKLM", @"Made\shell\view");
        AddVerb("HKLM", @"SystemFileAssociations\.made\shell\zoom"); // what a double-click does now
        AddVerb("HKLM", @"Directory\shell\Tool");
        Registry.DeleteValue(new RegistryLocation(Hive.LocalMachine, $@"{Classes}\Directory\shell"), "");
        List<MenuItem> items = [.. Read().AllItems.Where(item => item.RegisteredIn is { Name: "add" or "Tool" })];

        // Act
        var plan = Planner().ForSeveral(ChangeKind.ShowOnlyWithShift, items);

        // Assert
        plan.Writes.Should().BeEmpty();
        (plan.LeftAlone.Count, plan.KeepsDoubleClick).Should().Be((2, true));
        foreach (var item in items)
            ((Action)(() => Runner.Make(Planner().ForSeveral(ChangeKind.ShowOnlyWithShift, [item])))).Should().Throw<DoubleClickException>();
    }

    /// <summary>Windows shows what is left by the name of its key, with Shift. So it is one of the things to clear away, but nothing that a program has added.</summary>
    [Fact]
    public void MarkOfACommandThatIsGone_IsALeftover_AndNoNews_AndCountsAgainWhenItComesBack()
    {
        // Arrange
        AddVerb("HKLM");
        var news = new MenuNews(_system.Reader, Registry, _system.Files, _log, new FakeSeenMenus(), TimeProvider.System);
        news.Look(waitsForPrograms: false);
        Make(ChangeKind.ShowOnlyWithShift);

        // Act
        Registry.DeleteKey(new RegistryLocation(Hive.LocalMachine, $@"{Verb}\command"));
        Registry.DeleteKey(new RegistryLocation(Hive.LocalMachine, Verb));
        var gone = news.Look(waitsForPrograms: false);
        var left = gone.Catalog.AllItems.OfType<ShellVerb>().Single(item => item.Key.Name == "Tool");
        AddVerb("HKLM");
        var back = news.Look(waitsForPrograms: false);

        // Assert
        gone.News.Concat(back.News).Should().BeEmpty();
        (left.IsOnlyMark, left.CanBeShownAlways, left.CanBeDeleted).Should().Be((true, false, true));
        CatalogPage.OfLeftovers(gone.Catalog, hasTypes: true).Count.Should().Be(1);
        Tools().Should().ContainSingle().Which.Should().Match<ShellVerb>(item => item.NeedsShift && !item.IsOnlyMark);
    }

    [Fact]
    public void DeletedCommand_TakesTheMarkWithIt()
    {
        // Arrange
        AddVerb("HKLM");
        Make(ChangeKind.ShowOnlyWithShift);

        // Act
        Make(ChangeKind.Delete);

        // Assert
        Registry.Read(new RegistryLocation(Hive.CurrentUser, Verb)).Should().BeNull();
        Tools().Should().BeEmpty();
    }

    /// <summary>The settings of a command are read from both hives, and the user may change another one of them for everybody.</summary>
    [Fact]
    public void EditingACommandOfAllUsers_LeavesTheMarkToTheUserAlone()
    {
        // Arrange
        AddVerb("HKLM");
        Make(ChangeKind.ShowOnlyWithShift);
        var reader = new CommandReader(Registry, _system, _system);
        List<CommandKey> keys = [new(MenuPlace.AllFiles, new RegistryLocation(Hive.LocalMachine, Verb))];
        var settings = reader.Read(keys)!.Settings;

        // Act
        Runner.Make(new CommandPlanner(Registry).Edit(keys, settings, settings with { Position = CommandPosition.Top }));

        // Assert
        settings.NeedsShift.Should().BeTrue();
        Registry.Read(new RegistryLocation(Hive.LocalMachine, Verb))!.Values.Keys.Should().BeEquivalentTo("", "Position");
        Registry.Read(new RegistryLocation(Hive.CurrentUser, Verb))!.Values.Keys.Should().BeEquivalentTo("Extended");
    }

    private void AddVerb(string hive, string key = @"*\shell\Tool") => Registry.Add($@"{hive}\{Classes}\{key}", ("", "Tool")).Add($@"{hive}\{Classes}\{key}\command", ("", @"C:\tool.exe ""%1"""));

    private MenuCatalog Read() => _system.ReadCatalog(new CatalogScope(HasAllTypes: true));

    private List<MenuItem> Tools() => [.. Read().AllItems.Where(item => item.RegisteredIn?.Name == "Tool")];

    private ChangePlanner Planner() => _system.PlannerOf(Read());

    private void Make(ChangeKind kind)
    {
        var plan = Planner().ForSeveral(kind, Tools());
        plan.Writes.Should().NotBeEmpty();
        Runner.Make(plan);
    }
}
