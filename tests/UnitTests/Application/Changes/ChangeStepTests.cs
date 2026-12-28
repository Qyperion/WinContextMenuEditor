using AwesomeAssertions;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Changes;

public class ChangeStepTests
{
    private static readonly RegistryTree Tree = new([new NamedValue("", RegistryValue.OfText("{…}"))], []);

    [Fact]
    public void KeyThatIsPutAside_IsOneStep()
    {
        // Arrange
        var (from, to, folder) = (Key(@"*\shellex\ContextMenuHandlers\Tool"), Key(@"*\shellex\-ContextMenuHandlers\Tool"), Key(@"*\shellex\-ContextMenuHandlers"));
        RegistryWrite[] writes = [new KeyWrite(folder, null, RegistryTree.Empty), new KeyWrite(to, null, Tree), new KeyWrite(from, Tree, null)];

        // Act
        var steps = ChangeStep.Of(writes);
        var back = ChangeStep.Of(writes.Reversed);

        // Assert
        steps.Should().Equal(new KeyAdded(folder, RegistryTree.Empty), new KeyMoved(from, to));
        back.Should().Equal(new KeyMoved(to, from), new KeyRemoved(folder, RegistryTree.Empty));
    }

    [Fact]
    public void SameExtensionInTwoPlaces_IsMovedInEach()
    {
        // Arrange
        var writes = new[] { "*", "Drive" }.SelectMany(place => new RegistryWrite[]
        {
            new KeyWrite(Key($@"{place}\shellex\-ContextMenuHandlers\Tool"), null, Tree),
            new KeyWrite(Key($@"{place}\shellex\ContextMenuHandlers\Tool"), Tree, null),
        });

        // Act
        var steps = ChangeStep.Of([.. writes]);

        // Assert
        steps.OfType<KeyMoved>().Select(step => (step.Key.Path.Split('\\')[2], step.To.Path.Split('\\')[2])).Should().Equal(("*", "*"), ("Drive", "Drive"));
        steps.Should().HaveCount(2);
    }

    [Fact]
    public void KeysThatGetOtherNames_AreMoved_AlsoWhenTheyHoldTheSame()
    {
        // Arrange
        var (first, second) = (Key(@"*\shell\Tools\shell\a"), Key(@"*\shell\Tools\shell\b"));
        var (newFirst, newSecond) = (Key(@"*\shell\Tools\shell\010.a"), Key(@"*\shell\Tools\shell\020.b"));
        RegistryWrite[] writes = [new KeyWrite(newFirst, null, Tree), new KeyWrite(first, Tree, null), new KeyWrite(newSecond, null, Tree), new KeyWrite(second, Tree, null)];

        // Act
        var steps = ChangeStep.Of(writes);

        // Assert
        steps.Should().Equal(new KeyMoved(first, newFirst), new KeyMoved(second, newSecond));
        ChangeStep.Of(writes.Reversed).Should().Equal(new KeyMoved(newSecond, second), new KeyMoved(newFirst, first));
    }

    [Fact]
    public void OtherWrites_AreStepsOfTheirOwn()
    {
        // Arrange
        var key = Key(@"*\shell\Tool");
        RegistryWrite[] writes = [new ValueWrite(key, "Mark", null, RegistryValue.OfText("")), new KeyWrite(key, Tree, null)];

        // Act
        var steps = ChangeStep.Of(writes);

        // Assert
        steps.Should().Equal(new ValueChanged(key, "Mark", null, RegistryValue.OfText("")), new KeyRemoved(key, Tree));
    }

    [Fact]
    public void Files_AreAddedChangedAndRemoved()
    {
        // Arrange
        var (file, before, after) = (new MenuFile(MenuFolder.SendTo, "Tool.lnk"), Content("before"), Content("after"));

        // Act
        var steps = ChangeStep.Of([new FileWrite(file, null, before), new FileWrite(file, before, after), new FileWrite(file, after, null)]);

        // Assert
        steps.Should().Equal(new FileChanged(file, null, before), new FileChanged(file, before, after), new FileChanged(file, after, null));
        steps.Should().AllSatisfy(step => step.Place.Should().Be(@"SendTo\Tool.lnk"));
    }

    [Fact]
    public void FileThatGetsAnotherName_IsOneStep_AlsoWhenItIsUndone()
    {
        // Arrange
        var (from, to) = (new MenuFile(MenuFolder.WinX, @"Group2\1 - Run.lnk"), new MenuFile(MenuFolder.WinX, @"Group2\2 - Run.lnk"));
        ChangeWrite[] writes = [new FileWrite(to, null, Content("run")), new FileWrite(from, Content("run"), null)];

        // Act
        var (steps, back) = (ChangeStep.Of(writes), ChangeStep.Of(writes.Reversed));

        // Assert
        steps.Should().Equal(new FileRenamed(from, to));
        steps[0].Place.Should().Be(@"WinX\Group2\1 - Run.lnk", "that is where the file is before");
        back.Should().Equal(new FileRenamed(to, from));
    }

    [Fact]
    public void FilesThatHoldSomethingElse_AreNoRenamedOne()
    {
        // Arrange
        var (one, other) = (new MenuFile(MenuFolder.SendTo, "One.lnk"), new MenuFile(MenuFolder.SendTo, "Other.lnk"));

        // Act
        var replaced = ChangeStep.Of([new FileWrite(one, null, Content("one")), new FileWrite(other, Content("other"), null)]);
        var changed = ChangeStep.Of([new FileWrite(one, null, Content("one")), new FileWrite(other, Content("one"), Content("other"))]);
        var overwritten = ChangeStep.Of([new FileWrite(one, Content("one"), Content("other")), new FileWrite(other, Content("other"), null)]);

        // Assert
        replaced.Should().Equal(new FileChanged(one, null, Content("one")), new FileChanged(other, Content("other"), null));
        changed.Should().Equal(new FileChanged(one, null, Content("one")), new FileChanged(other, Content("one"), Content("other")));
        overwritten.Should().Equal(new FileChanged(one, Content("one"), Content("other")), new FileChanged(other, Content("other"), null));
    }

    [Fact]
    public void GroupsAndRights_AreTold_AndTheOtherWayRoundWhenTheyAreUndone()
    {
        // Arrange
        const string rights = "D:AI(A;ID;KA;;;BA)";
        var (group, order) = (new MenuFile(MenuFolder.WinX, "Group9"), new RegistryLocation(Hive.CurrentUser, @"Software\Order"));
        ChangeWrite[] writes = [new GroupWrite(group, null, FileAttributes.Directory), new RightsWrite(order, rights, KeyLock.On(rights))];

        // Act
        var (steps, back) = (ChangeStep.Of(writes), ChangeStep.Of(writes.Reversed));

        // Assert
        steps.Should().Equal(new GroupChanged(group, IsAdded: true), new RightsChanged(order, IsLocked: true));
        back.Should().Equal(new RightsChanged(order, IsLocked: false), new GroupChanged(group, IsAdded: false));
        steps.Select(step => step.Place).Should().Equal(@"WinX\Group9", @"HKCU\Software\Order");
    }

    private static FileContent Content(string text) => new(System.Text.Encoding.UTF8.GetBytes(text), FileAttributes.Archive);

    private static RegistryLocation Key(string path) => new(Hive.LocalMachine, $@"{RegistryLocation.Classes}\{path}");
}
