using AwesomeAssertions;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Changes;

/// <summary>Every action on New, Send to, Open with and Win+X, by the same rules as those on the other menus.</summary>
public class SpecialMenuChangeTests
{
    private readonly FakeSystem _system = new();
    private readonly FakeChangeLog _log = new();

    public static TheoryData<string> Actions => [.. SpecialMenuActions.All.Keys];

    private ChangeRunner Runner => new(
        _system.Registry, _system.Files, new ChangeWriter(_system.Registry, _system.Files), new ChangeWriter(_system.Registry), _log, TimeProvider.System);

    private string Snapshot => $"{_system.Registry.Snapshot}\n{_system.Files.Snapshot}";

    [Theory]
    [MemberData(nameof(Actions))]
    public void Action_IsUndoneToTheByte_AndMadeAgain(string action)
    {
        // Arrange
        var plan = Prepare(action);
        var before = Snapshot;

        // Act
        var change = Runner.Make(plan);
        var after = Snapshot;
        var replay = Runner.Plan(change);
        var undone = Runner.Run(replay);

        // Assert
        after.Should().NotBe(before);
        replay.Conflicts.Should().BeEmpty();
        Snapshot.Should().Be(before);
        Runner.Run(Runner.Plan(undone));
        Snapshot.Should().Be(after);
    }

    [Theory]
    [MemberData(nameof(Actions))]
    public void Action_IsNoNews_MadeUndoneOrMadeAgain(string action)
    {
        // Arrange
        var plan = Prepare(action);
        var news = new MenuNews(_system.Reader, _system.Registry, _system.Files, _log, new FakeSeenMenus(), TimeProvider.System);
        news.Look(waitsForPrograms: false);

        // Act
        var change = Runner.Make(plan);
        var made = news.Look(waitsForPrograms: false);
        var undone = Runner.Run(Runner.Plan(change));
        var back = news.Look(waitsForPrograms: false);
        Runner.Run(Runner.Plan(undone));
        var again = news.Look(waitsForPrograms: false);

        // Assert
        made.News.Concat(back.News).Concat(again.News).Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(Actions))]
    public void Action_ThatFailsAtAnyStep_ChangesNothing(string action)
    {
        // Arrange
        var plan = Prepare(action);
        var before = Snapshot;
        var failures = 0;

        // Act
        for (var step = 0; ; step++)
        {
            _system.Registry.FailsAfter = _system.Registry.ChangeCount + step;
            var make = () => Runner.Make(plan);
            if (Record.Exception(make) is null)
                break;

            // Assert
            failures++;
            Snapshot.Should().Be(before, "step {0} failed", step);
            _log.Count.Should().Be(0);
        }

        failures.Should().BePositive();
    }

    [Theory]
    [MemberData(nameof(Actions))]
    public void Undo_ThatFailsAtAnyStep_LeavesTheChangeMade(string action)
    {
        // Arrange
        var change = Runner.Make(Prepare(action));
        var made = Snapshot;

        // Act
        for (var step = 0; ; step++)
        {
            _system.Registry.FailsAfter = _system.Registry.ChangeCount + step;
            var undo = () => Runner.Run(Runner.Plan(change));
            if (Record.Exception(undo) is null)
                break;

            // Assert
            Snapshot.Should().Be(made, "step {0} failed", step);
        }
    }

    [Theory]
    [MemberData(nameof(Actions))]
    public void WhatTheHelperMakes_ItAlsoUndoes(string action)
    {
        // Arrange
        var plan = Prepare(action);

        // Act
        var isAllowed = IsAllowed(plan.Writes);
        var undo = Runner.Plan(Runner.Make(plan));

        // Assert
        isAllowed.Should().BeTrue();
        IsAllowed(undo.Writes).Should().BeTrue();

        bool IsAllowed(IEnumerable<ChangeWrite> writes) => MenuKeys.Allow(_system.Registry, [.. writes.Where(write => write.IsOfMachine).Cast<RegistryWrite>()]);
    }

    private ChangePlan Prepare(string action)
    {
        var (prepare, plan) = SpecialMenuActions.All[action];
        prepare(_system);
        return plan(_system.PlannerOf(_system.ReadCatalog()), _system);
    }
}
