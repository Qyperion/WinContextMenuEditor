using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Changes;

/// <summary>Many changes of the history undone at once, each of them by itself.</summary>
public class SeveralChangesTests
{
    private const string OfAll = @"HKLM\Software\Classes";
    private const string OfUser = @"HKCU\Software\Classes";
    private const string ClassId = "{ABCDEF01-2222-3333-4444-555555555555}";

    private readonly FakeSystem _system = new();
    private readonly FakeClock _clock = new();
    private readonly FakeChangeLog _log;
    private readonly Helper _ofAllUsers;

    public SeveralChangesTests()
    {
        _log = new FakeChangeLog { Clock = _clock };
        _ofAllUsers = new Helper(new ChangeWriter(Registry));
        _system.WithFile(@"C:\tool.exe").Registry.Add(@"HKCU\Software").Add(@"HKLM\Software").Add(OfUser).Add($@"HKLM\{RegistryLocation.BlockedClasses}");
        foreach (var place in MenuPlace.Common)
            Registry.Add($@"HKLM\{RegistryLocation.Classes}\{place.ClassKey}");
        AddVerb($@"{OfAll}\*", "Shared");
        AddVerb($@"{OfUser}\*", "Mine");
        AddVerb($@"{OfUser}\Directory", "Folder");
        Registry.Add($@"{OfAll}\*\shellex\ContextMenuHandlers\Menu", ("", ClassId));
    }

    private FakeRegistry Registry => _system.Registry;

    private ChangeRunner Runner => new(Registry, _system.Files, new ChangeWriter(Registry, _system.Files), _ofAllUsers, _log, _clock);

    private SeveralChanges Several => new(Runner, Registry, _system.Files, _log);

    [Fact]
    public void ChangeAndAllAfterIt_AreUndoneToTheByte_AndMadeAgain()
    {
        // Arrange
        var first = TurnOff("Mine");
        var before = Registry.Snapshot;
        var second = Make(planner => planner.Commands.Add(new CommandDraft(Command), [MenuPlace.AllFiles], Hive.CurrentUser, OwnCommand.KeyPrefix + "New", CommandMenus.Both));
        var third = TurnOff("Shared");
        var fourth = Make(planner => planner.ForSeveral(ChangeKind.TurnOffForAllUsers, [Item("Menu")]));
        var fifth = Make(planner => planner.ForSeveral(ChangeKind.Delete, [Item("Folder")]));
        var sixth = Make(planner => planner.ForSeveral(ChangeKind.TurnOn, [Item("Shared")]));
        var after = Registry.Snapshot;
        List<int> steps = [];

        // Act
        var plan = Several.PlanSince(second, ofAllUsers: true);
        var planned = Registry.Snapshot;
        var outcome = Several.Run(plan.Changes, steps.Add);
        var undone = Registry.Snapshot;
        var again = Several.Run([.. outcome.Done.Reverse()], _ => { });

        // Assert
        planned.Should().Be(after, "a plan writes nothing");
        plan.Changes.Select(change => change.Id).Should().Equal(sixth.Id, fifth.Id, fourth.Id, third.Id, second.Id);
        (plan.Left.Count, plan.NeedsAdministrator).Should().Be((0, true));
        steps.Should().Equal(0, 1, 2, 3, 4);
        (outcome.Done.Count, outcome.Left.Count, outcome.StoppedBy).Should().Be((5, 0, null));
        outcome.Done.Should().AllSatisfy(change => change.State.Should().Be(ChangeState.Undone));
        undone.Should().Be(before);
        again.Done.Should().HaveCount(5).And.AllSatisfy(change => change.State.Should().Be(ChangeState.Done));
        Registry.Snapshot.Should().Be(after);
        _log.Count.Should().Be(6, "each stays a line of its own");
        _log.Read().Changes.Single(change => change.Id == first.Id).State.Should().Be(ChangeState.Done);
    }

    [Fact]
    public void WhatIsUndoneAlready_IsNoPartOfIt()
    {
        // Arrange
        var before = Registry.Snapshot;
        var first = TurnOff("Mine");
        var second = TurnOff("Shared");
        var third = TurnOff("Folder");
        Runner.Run(Runner.Plan(second));

        // Act
        var plan = Several.PlanSince(first, ofAllUsers: true);
        Several.Run(plan.Changes, _ => { });

        // Assert
        plan.Changes.Select(change => change.Id).Should().Equal(third.Id, first.Id);
        Registry.Snapshot.Should().Be(before);
    }

    /// <summary>It did its work after the newer one, so it has to be undone before that.</summary>
    [Fact]
    public void OlderChangeMadeAgainLater_IsUndoneToo()
    {
        // Arrange
        var older = TurnOff("Mine");
        var undone = Runner.Run(Runner.Plan(older));
        var before = Registry.Snapshot;
        var newer = TurnOff("Shared");
        Runner.Run(Runner.Plan(undone));

        // Act
        var plan = Several.PlanSince(newer, ofAllUsers: true);
        Several.Run(plan.Changes, _ => { });

        // Assert
        plan.Changes.Select(change => change.Id).Should().Equal(older.Id, newer.Id);
        Registry.Snapshot.Should().Be(before);
    }

    [Fact]
    public void WhatSomethingElseHasChangedSince_Stays_AndTheRestIsUndone()
    {
        // Arrange
        var first = TurnOff("Mine");
        var second = Make(planner => planner.ForSeveral(ChangeKind.Delete, [Item("Folder")]));
        AddVerb($@"{OfUser}\Directory", "Folder", @"C:\other.exe");
        var third = TurnOff("Shared");

        // Act
        var plan = Several.PlanSince(first, ofAllUsers: true);
        Several.Run(plan.Changes, _ => { });

        // Assert
        plan.Changes.Select(change => change.Id).Should().Equal(third.Id, first.Id);
        plan.Left.Should().ContainSingle().Which.Should().Be(new LeftChange(second, LeftBecause.ItWasChangedSince));
        Item("Folder").Should().BeOfType<ShellVerb>().Which.Command.Should().Contain("other.exe");
        _system.ReadCatalog().Items.Should().AllSatisfy(item => item.State.Should().Be(MenuItemState.Enabled));
    }

    [Fact]
    public void ChangeOfAnItemThatIsGone_Stays()
    {
        // Arrange
        Registry.Add($@"{OfUser}\*\shell\Mine", ("LegacyDisable", ""));
        var change = Make(planner => planner.ForSeveral(ChangeKind.TurnOn, [Item("Mine")]));
        Registry.DeleteKey(new RegistryLocation(Hive.CurrentUser, $@"{RegistryLocation.Classes}\*\shell\Mine\command"));
        Registry.DeleteKey(new RegistryLocation(Hive.CurrentUser, $@"{RegistryLocation.Classes}\*\shell\Mine"));

        // Act
        var plan = Several.PlanSince(change, ofAllUsers: true);

        // Assert
        plan.Changes.Should().BeEmpty();
        plan.Left.Should().ContainSingle().Which.Because.Should().Be(LeftBecause.NothingIsLeft);
    }

    [Fact]
    public void ChangesForAllUsers_Stay_WhenTheUserLeavesThem()
    {
        // Arrange
        var first = TurnOff("Mine");
        var second = Make(planner => planner.ForSeveral(ChangeKind.TurnOffForAllUsers, [Item("Shared")]));
        _ofAllUsers.Declines = true;

        // Act
        var plan = Several.PlanSince(first, ofAllUsers: false);
        var outcome = Several.Run(plan.Changes, _ => { });

        // Assert
        plan.NeedsAdministrator.Should().BeFalse();
        plan.Left.Should().ContainSingle().Which.Should().Be(new LeftChange(second, LeftBecause.ItIsForAllUsers));
        outcome.Done.Select(change => change.Id).Should().Equal(first.Id);
        Item("Shared").State.Should().Be(MenuItemState.Disabled);
    }

    /// <summary>The rights are asked for before anything is written, though the first of the changes takes none.</summary>
    [Fact]
    public void NothingIsUndone_WhenTheUserGivesNoRights()
    {
        // Arrange
        var first = Make(planner => planner.ForSeveral(ChangeKind.TurnOffForAllUsers, [Item("Shared")]));
        TurnOff("Mine");
        var before = Registry.Snapshot;
        var plan = Several.PlanSince(first, ofAllUsers: true);
        _ofAllUsers.Declines = true;

        // Act
        var run = () => Several.Run(plan.Changes, _ => { });

        // Assert
        run.Should().Throw<HelperException>().Which.Failure.Should().Be(HelperFailure.Declined);
        Registry.Snapshot.Should().Be(before);
        _log.Read().Changes.Should().AllSatisfy(change => change.State.Should().Be(ChangeState.Done));
    }

    [Fact]
    public void HelperThatFailsInTheMiddle_StopsTheRest_AndTheNextTryGoesOnFromThere()
    {
        // Arrange
        var before = Registry.Snapshot;
        var first = TurnOff("Mine");
        var second = Make(planner => planner.ForSeveral(ChangeKind.TurnOffForAllUsers, [Item("Shared")]));
        var third = TurnOff("Folder");
        _ofAllUsers.FailsAt = 3; // after the write itself and the question for the rights

        // Act
        var outcome = Several.Run(Several.PlanSince(first, ofAllUsers: true).Changes, _ => { });
        _ofAllUsers.FailsAt = null;
        var rest = Several.PlanSince(first, ofAllUsers: true);
        Several.Run(rest.Changes, _ => { });

        // Assert
        outcome.Done.Select(change => change.Id).Should().Equal(third.Id);
        outcome.StoppedBy.Should().BeOfType<HelperException>();
        rest.Changes.Select(change => change.Id).Should().Equal(second.Id, first.Id);
        Registry.Snapshot.Should().Be(before);
    }

    [Fact]
    public void ChangeThatCannotBeWritten_IsLeftOut_AndTheNextHasItsTurn()
    {
        // Arrange
        var first = TurnOff("Mine");
        var second = TurnOff("Folder");
        var plan = Several.PlanSince(first, ofAllUsers: true);

        // Act
        var outcome = Several.Run(plan.Changes, index => Registry.FailsAfter = index == 0 ? Registry.ChangeCount : null);

        // Assert
        outcome.Left.Should().ContainSingle().Which.Because.Should().Be(LeftBecause.ItFailed);
        outcome.Left[0].Change.Id.Should().Be(second.Id);
        outcome.Done.Select(change => change.Id).Should().Equal(first.Id);
        outcome.StoppedBy.Should().BeNull();
    }

    [Fact]
    public void WhatWasTurnedOffOrDeleted_ComesBack_AndWhatTheUserMade_IsNoPartOfIt()
    {
        // Arrange
        var before = _system.ReadCatalog().Items.Select(item => (item.Name, item.State)).ToList();
        TurnOff("Mine");
        Make(planner => planner.ForSeveral(ChangeKind.Delete, [Item("Folder")]));
        Make(planner => planner.Block(Item("Menu"), Hive.CurrentUser));
        Make(planner => planner.Commands.Add(new CommandDraft(Command), [MenuPlace.AllFiles], Hive.CurrentUser, OwnCommand.KeyPrefix + "New"));
        Make(planner => planner.TurnOff([_system.ReadCatalog().OwnCommands.Single()], "New"));

        // Act
        var plan = Several.PlanTurnedOff(_system.Reader, ofAllUsers: true);
        Several.Run(plan.Changes, _ => { });

        // Assert
        plan.Changes.Select(change => change.Kind).Should().Equal(ChangeKind.Block, ChangeKind.Delete, ChangeKind.TurnOff);
        plan.Left.Should().BeEmpty();
        var catalog = _system.ReadCatalog();
        catalog.OwnCommands.Single().State.Should().Be(MenuItemState.Disabled);
        catalog.Items.Where(item => item.Name is not "New").Select(item => (item.Name, item.State)).Should().BeEquivalentTo(before);
    }

    /// <summary>The history may stay when the app goes, and then it is all that could still bring the rest back.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChangeOfWhichOnlyAPartComesBack_StaysInTheHistoryAsItWas(bool fails)
    {
        // Arrange
        Make(planner => planner.Commands.Add(new CommandDraft(Command), [MenuPlace.AllFiles], Hive.CurrentUser, OwnCommand.KeyPrefix + "New"));
        var before = Registry.Snapshot;
        var deleted = Make(planner => planner.ForSeveral(ChangeKind.Delete, [Item("Folder"), _system.ReadCatalog().OwnCommands.Single()]));

        // Act
        var plan = Several.PlanTurnedOff(_system.Reader, ofAllUsers: true);
        var outcome = Several.Run(plan.Changes, _ => Registry.FailsAfter = fails ? Registry.ChangeCount : null, plan.Wholes);
        Registry.FailsAfter = null;

        // Assert
        plan.Changes.Should().ContainSingle().Which.Writes.Count.Should().BeLessThan(deleted.Writes.Count);
        (outcome.Done.Count, outcome.Left.Count).Should().Be(fails ? (0, 1) : (1, 0));
        var kept = _log.Read().Changes.Single(change => change.Id == deleted.Id);
        (kept.State, kept.Writes.Count).Should().Be((ChangeState.Done, deleted.Writes.Count));
        _system.ReadCatalog().OwnCommands.Should().BeEmpty();
        Several.PlanTurnedOff(_system.Reader, ofAllUsers: true).Changes.Should().HaveCount(fails ? 1 : 0, "what is back already is not told of again");
        Runner.Run(Runner.Plan(kept));
        Registry.Snapshot.Should().Be(before, "the rest can still be undone");
    }

    /// <summary>The user said no to the rights. That is no reason to take it for one that was made again later.</summary>
    [Fact]
    public void OlderChangeThatCouldNotBeUndone_KeepsItsPlace()
    {
        // Arrange
        var older = Make(planner => planner.ForSeveral(ChangeKind.TurnOffForAllUsers, [Item("Shared")]));
        var newer = TurnOff("Mine");
        _ofAllUsers.Declines = true;
        Runner.Invoking(runner => runner.Run(runner.Plan(older))).Should().Throw<HelperException>();
        _ofAllUsers.Declines = false;

        // Act
        var plan = Several.PlanSince(newer, ofAllUsers: true);

        // Assert
        plan.Changes.Select(change => change.Id).Should().Equal(newer.Id);
    }

    [Fact]
    public void WhatTheUserHasTurnedOnAgain_IsNotToldOf()
    {
        // Arrange
        TurnOff("Mine");
        Make(planner => planner.ForSeveral(ChangeKind.TurnOn, [Item("Mine")]));

        // Act
        var plan = Several.PlanTurnedOff(_system.Reader, ofAllUsers: true);

        // Assert
        (plan.Changes.Count, plan.Left.Count).Should().Be((0, 0));
    }

    /// <summary>Its program was gone when it was deleted: nobody wants that back.</summary>
    [Fact]
    public void DeletedLeftover_DoesNotComeBack_AndWhatWasDeletedWithIt_Does()
    {
        // Arrange
        AddVerb($@"{OfUser}\Directory", "Gone", @"C:\gone.exe");
        Make(planner => planner.ForSeveral(ChangeKind.Delete, [Item("Folder"), Item("Gone")]));

        // Act
        var plan = Several.PlanTurnedOff(_system.Reader, ofAllUsers: true);
        Several.Run(plan.Changes, _ => { });

        // Assert
        _system.ReadCatalog().Items.Select(item => item.Name).Should().Contain("Folder").And.NotContain("Gone");
    }

    private static CommandSettings Command => new() { Name = "New", Line = new CommandLine(@"C:\tool.exe", "\"%1\"") };

    private Change TurnOff(string name) => Make(planner => planner.TurnOff([Item(name)], name));

    private Change Make(Func<ChangePlanner, ChangePlan> plan)
    {
        var planned = plan(_system.PlannerOf(_system.ReadCatalog()));
        planned.Writes.Should().NotBeEmpty();
        return Runner.Make(planned);
    }

    private MenuItem Item(string name) => _system.ReadCatalog().Items.Single(item => item.RegisteredIn?.Name == name);

    private void AddVerb(string place, string name, string program = @"C:\tool.exe") => Registry.Add($@"{place}\shell\{name}", ("", name)).Add($@"{place}\shell\{name}\command", ("", $"\"{program}\" \"%1\""));

    /// <summary>The helper with administrator rights, which may be refused or end.</summary>
    private sealed class Helper(IChangeWriter writer) : IChangeWriter
    {
        private int _calls;

        public bool Declines { get; set; }

        public int? FailsAt { get; set; }

        public void Write(IReadOnlyList<ChangeWrite> writes)
        {
            if (Declines)
                throw new HelperException(HelperFailure.Declined);
            if (++_calls == FailsAt)
                throw new HelperException(HelperFailure.Unavailable);
            writer.Write(writes);
        }
    }
}
