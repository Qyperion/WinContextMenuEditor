using AwesomeAssertions;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Changes;

/// <summary>Changes of files and of the rights of a key, made and undone by the same code as those of the registry.</summary>
public class FileChangeTests
{
    private const string Order = @"HKCU\Software\Order";
    private const string Tool = @"SendTo\Tool.lnk";

    private static readonly RegistryLocation OrderKey = new(Hive.CurrentUser, Order[5..]);
    private static readonly MenuFile ToolFile = new(MenuFolder.SendTo, "Tool.lnk");
    private static readonly MenuFile NewFile = new(MenuFolder.WinX, @"Group9\1 - New.lnk");

    private readonly FakeSystem _system = new();
    private readonly FakeChangeLog _log = new();

    public FileChangeTests()
    {
        _system.Registry.Add(Order, ("Classes", "a")).WithRights(Order, "O:BAG:SYD:AI(A;ID;KA;;;BA)");
        _system.Files.Add(Tool, "tool").Add(@"SendTo\Other.lnk", "other", FileAttributes.Hidden);
    }

    private ChangeRunner Runner => new(
        _system.Registry, _system.Files, new ChangeWriter(_system.Registry, _system.Files), new ChangeWriter(_system.Registry), _log, TimeProvider.System);

    private string Snapshot => _system.Registry.Snapshot + _system.Files.Snapshot;

    [Fact]
    public void FilesAndKeys_AreChangedAsOne_AndUndoneToTheByte()
    {
        // Arrange
        var before = Snapshot;

        // Act
        var change = Runner.Make(PlanOfAll());
        var after = Snapshot;
        var undone = Runner.Run(Runner.Plan(change));

        // Assert
        _system.Files.TextOf(@"WinX\Group9\1 - New.lnk").Should().BeNull();
        Snapshot.Should().Be(before);

        Runner.Run(Runner.Plan(undone));
        Snapshot.Should().Be(after).And.Contain("Renamed.lnk").And.Contain("Group9").And.Contain("(D;;DC;;;WD)");
    }

    [Fact]
    public void ChangeThatFailsAtAnyStep_LeavesFilesAndKeysAsTheyWere()
    {
        // Arrange
        var before = Snapshot;
        var plan = PlanOfAll();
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
        }

        failures.Should().Be(plan.Writes.Count);
    }

    [Fact]
    public void UndoThatFailsAtAnyStep_LeavesTheChangeMade()
    {
        // Arrange
        var change = Runner.Make(PlanOfAll());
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

    [Fact]
    public void FileThatHoldsSomethingElseByNow_IsNotOverwritten()
    {
        // Arrange
        var plan = PlanOf(writes => writes.Set(ToolFile, Content("changed")));
        _system.Files.Add(Tool, "of another program");

        // Act
        var make = () => Runner.Make(plan);

        // Assert
        make.Should().Throw<ChangeConflictException>().Which.Place.Should().Be(Tool);
        _system.Files.TextOf(Tool).Should().Be("of another program");
    }

    [Fact]
    public void UndoOverAnotherProgramsFile_NamesIt_AndCanBeUndoneItself()
    {
        // Arrange
        var before = Snapshot;
        var change = Runner.Make(PlanOf(writes => writes.Set(ToolFile, Content("changed"))));
        _system.Files.Add(Tool, "of another program");
        var changedByOther = Snapshot;

        // Act
        var replay = Runner.Plan(change);

        // Assert
        replay.Conflicts.Should().Equal(Tool);
        var undone = Runner.Run(replay);
        Snapshot.Should().Be(before);
        Runner.Run(Runner.Plan(undone));
        Snapshot.Should().Be(changedByOther);
    }

    [Fact]
    public void GroupWithSomebodyElsesFile_StaysWhenItsCreationIsUndone()
    {
        // Arrange
        var change = Runner.Make(PlanOf(writes => writes.Set(NewFile, Content("new"))));
        _system.Files.Add(@"WinX\Group9\Other.lnk", "other");

        // Act
        var replay = Runner.Plan(change);
        Runner.Run(replay);

        // Assert
        replay.Conflicts.Should().BeEmpty();
        _system.Files.FilesIn(MenuFolder.WinX, "Group9").Should().Equal("Other.lnk");
    }

    [Fact]
    public void GroupWithOtherAttributesByNow_IsNamed_AndTakenAwayAllTheSame()
    {
        // Arrange
        var before = Snapshot;
        var change = Runner.Make(PlanOf(writes => writes.Set(NewFile, Content("new"))));
        _system.Files.AddGroup(@"WinX\Group9", FileAttributes.Directory | FileAttributes.Archive);
        var changedByOther = Snapshot;

        // Act
        var replay = Runner.Plan(change);
        var undone = Runner.Run(replay);

        // Assert
        replay.Conflicts.Should().Equal(@"WinX\Group9");
        Snapshot.Should().Be(before);
        Runner.Run(Runner.Plan(undone));
        Snapshot.Should().Be(changedByOther);
    }

    [Theory]
    [InlineData("O:BAG:SYD:AI(A;ID;KA;;;BA)", "O:BAG:SYD:AI(D;;DC;;;WD)(A;ID;KA;;;BA)")]
    [InlineData("D:PAI(A;;KA;;;BA)S:AI", "D:PAI(D;;DC;;;WD)(A;;KA;;;BA)S:AI")]
    [InlineData("D:(A;;KA;;;BA)", "D:(D;;DC;;;WD)(A;;KA;;;BA)")]
    public void Lock_IsPutBeforeTheOtherRights_AndTakenAwayWithoutATrace(string rights, string locked)
    {
        // Act & Assert
        KeyLock.IsOn(rights).Should().BeFalse();
        KeyLock.On(rights).Should().Be(locked);
        KeyLock.IsOn(locked).Should().BeTrue();
        KeyLock.Off(locked).Should().Be(rights);
    }

    [Theory]
    [InlineData("D:(D;;DCLCSD;;;WD)(A;;KA;;;BA)")] // Context Menu Manager Plus
    [InlineData("D:(D;;DCLCRC;;;WD)(A;;KA;;;BA)")]
    public void LockOfAnotherProgram_IsTakenAwayAsWell(string rights)
    {
        // Act & Assert
        KeyLock.IsOn(rights).Should().BeTrue();
        KeyLock.Off(rights).Should().Be("D:(A;;KA;;;BA)");
    }

    /// <summary>A key that is locked, a file with other attributes, one with another name, and one in a new group.</summary>
    private ChangePlan PlanOfAll() => PlanOf(writes =>
    {
        writes.Set(OrderKey, "Classes", RegistryValue.OfText("b"));
        writes.SetRights(OrderKey, KeyLock.On(_system.Registry.ReadRights(OrderKey)!));
        writes.Set(ToolFile, Content("tool") with { Attributes = FileAttributes.Hidden });
        writes.Rename(new MenuFile(MenuFolder.SendTo, "Other.lnk"), "Renamed.lnk");
        writes.Set(NewFile, Content("new"));
    });

    private ChangePlan PlanOf(Action<WriteList> write)
    {
        var writes = new WriteList(_system.Registry, _system.Files);
        write(writes);
        return new ChangePlan(ChangeKind.Edit, "Tool", [], writes.Writes, []);
    }

    private static FileContent Content(string text) => new(System.Text.Encoding.UTF8.GetBytes(text), FileAttributes.Archive);
}
