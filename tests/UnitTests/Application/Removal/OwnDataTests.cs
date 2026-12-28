using AwesomeAssertions;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Application.Removal;
using WinContextMenuEditor.Application.Settings;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Removal;

public class OwnDataTests
{
    private const string Other = @"HKCU\Software\Classes\*\shell\Tool";

    private static readonly CommandSettings Command = new() { Name = "Mine", Line = new CommandLine(@"C:\tool.exe", "\"%1\"") };

    private readonly FakeSystem _system = new();
    private readonly FakeChangeLog _log = new();
    private readonly FakeSeenMenus _seen = new() { Kept = new SeenMenus(default, [], []) };
    private readonly FakeSettings _settings = new();
    private readonly FakeAppIcons _appIcons = new();
    private readonly FakePackage _package = new();
    private readonly FakeWatchIcon _icon = new();

    public OwnDataTests()
    {
        // Windows has these; in the hive of the user most places have no key.
        foreach (var place in MenuPlace.Common.Append(new MenuPlace(FileType.Associations)))
            Registry.Add($@"HKLM\{RegistryLocation.Classes}\{place.ClassKey}");
        Registry.Add(@"HKCU\Software\Classes").Add(Other, ("", "Tool")).Add(NewFileOrder.Key.ToString(), ("Classes", RegistryValue.OfTexts([".txt"])));
        _settings.Save(new UserSettings { IsCompact = true });
        _settings.SavePlace(new WindowPlace(10, 20, 800, 600, IsMaximized: false));
        _appIcons.Keep(new AppPicture("Paint_abc!App", new ImageIcon("paint.png")));
    }

    private FakeRegistry Registry => _system.Registry;

    private OwnData Data => DataWith(new ChangeWriter(Registry));

    [Fact]
    public void EverythingTheAppMade_IsGone_ToTheByte()
    {
        // Arrange
        var before = WithoutListOfNew(Registry.Snapshot);
        MakeEverything();

        // Act
        var plan = Data.Plan(ofAllUsers: true);
        var isAllowed = MenuKeys.Allow(Registry, [.. plan.Writes.OfType<RegistryWrite>().Where(write => write.IsOfMachine)]);
        Data.Remove(plan);

        // Assert
        plan.Items.Select(item => item.Name).Should().BeEquivalentTo("Both", "Of a type", "For all", "Submenu", "Notes");
        isAllowed.Should().BeTrue("the helper has to agree");
        WithoutListOfNew(Registry.Snapshot).Should().Be(before);
        NewFileOrder.Read(Registry).IsKept.Should().BeFalse("Windows writes the list anew from now on");
        _log.Count.Should().Be(0);
        _seen.Kept.Should().BeNull();
        _icon.State.Should().Be(WatchIconState.Off);
        (_settings.Saved, _settings.Place).Should().Be((null, null));
        _appIcons.Kept.Should().BeEmpty();
        _package.State.Should().Be(MenuPackageState.NotRegistered);
    }

    [Fact]
    public void WithoutTheHistory_OnlyEmptyFoldersStay()
    {
        // Arrange
        MakeEverything();
        _log.Clear();

        // Act
        Data.Remove(Data.Plan(ofAllUsers: true));

        // Assert
        Registry.Snapshot.Should().NotContain(OwnCommand.KeyPrefix).And.NotContain("WCME").And.NotContain(@"Software\WinContextMenuEditor").And.NotContain("(D;;DC;;;WD)");
        _system.ReadCatalog().OwnCommands.Should().BeEmpty();
    }

    [Fact]
    public void CommandsOfAllUsers_Stay_WhenTheUserLeavesThem()
    {
        // Arrange
        MakeEverything();
        var plan = Data.Plan(ofAllUsers: false);

        // Act
        DataWith(new Declining()).Remove(plan);

        // Assert
        plan.NeedsAdministrator.Should().BeFalse();
        _system.ReadCatalog().OwnCommands.Select(own => own.Name).Should().Equal("For all");
    }

    /// <summary>An extension that was turned off for all users leaves a folder with nothing in it once it is on again.</summary>
    [Fact]
    public void EmptyFolderOfAllUsers_IsNoReasonToAskForRights()
    {
        // Arrange
        Registry.Add($@"HKLM\{RegistryLocation.Classes}\*\shellex\ContextMenuHandlers\Menu", ("", "{ABCDEF01-2222-3333-4444-555555555555}"));
        Runner.Make(_system.PlannerOf(_system.ReadCatalog()).ForSeveral(ChangeKind.TurnOffForAllUsers, [Menu()]));
        Runner.Make(_system.PlannerOf(_system.ReadCatalog()).ForSeveral(ChangeKind.TurnOn, [Menu()]));

        // Act
        var without = Data.Plan(ofAllUsers: true);
        MakeEverything();
        var with = Data.Plan(ofAllUsers: true);

        // Assert
        Registry.Read(new RegistryLocation(Hive.LocalMachine, $@"{RegistryLocation.Classes}\*\shellex\-ContextMenuHandlers")).Should().NotBeNull();
        (without.Items.Count, without.NeedsAdministrator).Should().Be((0, false));
        with.Writes.Should().Contain(write => write.Place.EndsWith("-ContextMenuHandlers"), "the helper is asked in any case, for the command of all users");

        MenuItem Menu() => _system.ReadCatalog().Items.Single(item => item is ShellExtension { Key.Name: "Menu" });
    }

    [Fact]
    public void WhatTheUserTurnedOff_StaysOff_AndTheRestOfTheMenusStays()
    {
        // Arrange
        Runner.Make(_system.PlannerOf(_system.ReadCatalog()).TurnOff([_system.ReadCatalog().Items.Single(item => item.Name == "Tool")], "Tool"));
        MakeEverything();

        // Act
        Data.Remove(Data.Plan(ofAllUsers: true));

        // Assert
        _system.ReadCatalog().Items.Single(item => item.Name == "Tool").State.Should().Be(MenuItemState.Disabled);
    }

    [Fact]
    public void CommandGoesWithTheApp_ThoughADoubleClickDoesWhatItDidWithoutIt()
    {
        // Arrange
        var place = new FileType("Directory.Image").OwnPlace;
        Runner.Make(_system.PlannerOf(_system.ReadCatalog()).Commands.Add(new CommandDraft(Command), [place], Hive.CurrentUser, OwnCommand.KeyPrefix + "Mine"));

        // Another program has come since. As long as the first command by name is told never to be that of a double-click, the kind has none.
        Registry.Add($@"HKCU\Software\Classes\{place.ClassKey}\shell\Xray\command", ("", "xray.exe"));

        // Act
        Data.Remove(Data.Plan(ofAllUsers: true));

        // Assert
        Registry.Snapshot.Should().NotContain(OwnCommand.KeyPrefix).And.Contain("Xray");
        _settings.Saved.Should().BeNull();
    }

    [Fact]
    public void LockOfAnotherProgram_Stays()
    {
        // Arrange
        const string rights = "D:(D;;KA;;;WD)(A;;KA;;;SY)";
        Registry.WithRights(NewFileOrder.Key.ToString(), rights);

        // Act
        Data.Remove(Data.Plan(ofAllUsers: true));

        // Assert
        Registry.ReadRights(NewFileOrder.Key).Should().Be(rights);
    }

    [Fact]
    public void NothingIsLost_WhenTheUserGivesNoRights()
    {
        // Arrange
        MakeEverything();
        var (before, changes) = (Registry.Snapshot, _log.Count);
        var data = DataWith(new Declining());

        // Act
        var remove = () => data.Remove(data.Plan(ofAllUsers: true));

        // Assert
        remove.Should().Throw<HelperException>().Which.Failure.Should().Be(HelperFailure.Declined);
        Registry.Snapshot.Should().Be(before);
        _log.Count.Should().Be(changes);
        _settings.Saved.Should().NotBeNull();
        _appIcons.Kept.Should().ContainSingle();
        _package.State.Should().Be(MenuPackageState.Registered);
    }

    [Fact]
    public void HistoryStays_UntilThePackageIsGone()
    {
        // Arrange
        MakeEverything();
        var before = Registry.Snapshot;
        _package.IsStuck = true;

        // Act
        var remove = () => Data.Remove(Data.Plan(ofAllUsers: true));

        // Assert
        remove.Should().Throw<IOException>();
        Runner.Run(Runner.Plan(_log.Read().Changes[0]));
        Registry.Snapshot.Should().Be(before, "what was deleted can still be undone");

        _package.IsStuck = false;
        Data.Remove(Data.Plan(ofAllUsers: true));
        _log.Count.Should().Be(0);
    }

    [Fact]
    public void NextTry_GoesOnFromWhereTheFirstOneFailed()
    {
        // Arrange
        var before = WithoutListOfNew(Registry.Snapshot);
        MakeEverything();
        _package.IsStuck = true;
        Data.Invoking(data => data.Remove(data.Plan(ofAllUsers: true))).Should().Throw<IOException>();
        _package.IsStuck = false;

        // Act
        var left = Data.Plan(ofAllUsers: true);
        Data.Remove(left);

        // Assert
        left.Items.Should().BeEmpty("the user sees what there is now");
        WithoutListOfNew(Registry.Snapshot).Should().Be(before);
        (_package.State, _log.Count, _settings.Saved).Should().Be((MenuPackageState.NotRegistered, 0, null));
    }

    [Fact]
    public void NothingIsWritten_WhenTheAppMadeNothing()
    {
        // Arrange
        var before = Registry.Snapshot;

        // Act
        var plan = Data.Plan(ofAllUsers: true);
        Data.Remove(plan);

        // Assert
        plan.Writes.Should().BeEmpty();
        Registry.Snapshot.Should().Be(before);
        _settings.Saved.Should().BeNull();
    }

    private static string WithoutListOfNew(string snapshot) =>
        string.Join('\n', snapshot.Split('\n').Where(line => !line.StartsWith(NewFileOrder.Key.ToString(), StringComparison.Ordinal)));

    private ChangeRunner Runner => RunnerWith(new ChangeWriter(Registry));

    private ChangeRunner RunnerWith(IChangeWriter ofAllUsers) =>
        new(Registry, _system.Files, new ChangeWriter(Registry, _system.Files), ofAllUsers, _log, TimeProvider.System);

    private OwnData DataWith(IChangeWriter ofAllUsers) => new(_system.Reader, Registry, _system.Files, RunnerWith(ofAllUsers), _log, _seen, _settings, _appIcons, _package, _icon);

    /// <summary>Everything of the user's own that lies in the registry, each made as the window makes it.</summary>
    private void MakeEverything()
    {
        Make(planner => planner.Commands.Add(new CommandDraft(Command with { Name = "Both" }), [MenuPlace.AllFiles, MenuPlace.Drive], Hive.CurrentUser, OwnCommand.KeyPrefix + "Both", CommandMenus.Both));
        Make(planner => planner.Commands.Add(new CommandDraft(Command with { Name = "Of a type" }), [new FileType(".txt").OwnPlace], Hive.CurrentUser, OwnCommand.KeyPrefix + "Type"));
        Make(planner => planner.Commands.Add(new CommandDraft(Command with { Name = "For all" }), [MenuPlace.AllFiles, new FileType(".txt").OwnPlace], Hive.LocalMachine, OwnCommand.KeyPrefix + "All"));
        Make(planner => planner.TurnOff([_system.ReadCatalog().OwnCommands.Single(own => own.Name == "For all")], "For all"));
        Make(planner => planner.Commands.Add(
            new SubmenuDraft(Command with { Name = "Submenu" }, [new CommandDraft(Command), new SeparatorDraft()]), [MenuPlace.DirectoryBackground], Hive.CurrentUser, OwnCommand.KeyPrefix + "Submenu", CommandMenus.Modern));
        Make(planner => planner.NewFiles.Add(new NewFileSettings(".wcmenotes", "Notes", Icon: "", Template: null, IsAboveLine: false), _system, nameNow: null));
        Make(planner => planner.NewFiles.KeepOrder(isKept: true));
        Registry.ReadRights(NewFileOrder.Key).Should().Contain("(D;;DC;;;WD)");

        void Make(Func<ChangePlanner, ChangePlan> plan)
        {
            var planned = plan(_system.PlannerOf(_system.ReadCatalog()));
            planned.Writes.Should().NotBeEmpty();
            Runner.Make(planned);
        }
    }

    /// <summary>The user answers no when Windows asks for administrator rights.</summary>
    private sealed class Declining : IChangeWriter
    {
        public void Write(IReadOnlyList<ChangeWrite> writes) => throw new HelperException(HelperFailure.Declined);
    }
}
