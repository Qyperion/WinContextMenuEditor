using AwesomeAssertions;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Changes;

/// <summary>What another program does while the list is written must outlive its failure.</summary>
public class ChangeWriterTests
{
    private const string Folder = @"HKLM\Software\Classes\*\shellex\-ContextMenuHandlers";

    private static readonly RegistryLocation FolderKey = new(Hive.LocalMachine, Folder[5..]);
    private static readonly RegistryLocation Item = FolderKey.Child("Tool");
    private static readonly RegistryTree Tree = new([new NamedValue("", RegistryValue.OfText("Tool"))], [new NamedTree("Inner", RegistryTree.Empty)]);

    private readonly FakeRegistry _registry = new FakeRegistry().Add(@"HKLM\Software\Classes\*\shellex");

    [Fact]
    public void KeyThatSomebodyPutIntoANewFolder_StaysWhenTheRestFails()
    {
        // Arrange
        var other = $@"{Folder}\Other";
        _registry.BeforeChange = change =>
        {
            if (change == 2)
                _registry.Add(other, ("", "of another program"));
        };

        // Act
        var write = () => Write(new KeyWrite(FolderKey, null, RegistryTree.Empty), Failing);

        // Assert
        write.Should().Throw<IncompleteChangeException>("the folder has to stay for the other key");
        _registry.Snapshot.Should().Contain(other);
    }

    [Fact]
    public void KeyThatSomebodyElseCreatesFirst_IsNotTakenBack()
    {
        // Arrange
        _registry.Add(Folder);
        _registry.BeforeChange = change =>
        {
            if (change == 1)
                _registry.Add($@"{Folder}\Tool", ("", "Tool"));
        };

        // Act
        var write = () => Write(new KeyWrite(Item, null, Tree));

        // Assert
        write.Should().Throw<IOException>();
        _registry.Read(Item)!.Values[""].Text.Should().Be("Tool");
    }

    [Theory]
    [InlineData("key")]
    [InlineData("value")]
    public void KeyThatGrowsWhileItIsDeleted_IsPutBackWithWhatWasAdded(string added)
    {
        // Arrange
        _registry.Add($@"{Folder}\Tool", ("", "Tool")).Add($@"{Folder}\Tool\Inner");
        _registry.BeforeChange = change =>
        {
            if (change == 1)
                _registry.Add($@"{Folder}\Tool{(added is "key" ? @"\New" : "")}", ("New", "of another program"));
        };

        // Act
        var write = () => Write(new KeyWrite(Item, Tree, null));

        // Assert
        write.Should().Throw<IOException>();
        _registry.Snapshot.Should().Contain("New=").And.Contain($@"{Folder}\Tool\Inner");
    }

    [Fact]
    public void ValueThatDoesNotStay_FailsTheWholeList()
    {
        // Arrange
        _registry.Add(Folder);
        var before = _registry.Snapshot;
        _registry.BeforeChange = change =>
        {
            if (change == 3)
                _registry.DeleteValue(Item, "");
        };

        // Act
        var write = () => Write(new KeyWrite(Item, null, Tree));

        // Assert
        write.Should().Throw<ChangeConflictException>().Which.Place.Should().Be(Item.ToString());
        _registry.Snapshot.Should().Be(before);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FileThatSomebodyElseChangesMeanwhile_IsTheirs_WhenTheRestFails(bool isChanged)
    {
        // Arrange
        var files = new FakeMenuFiles(_registry);
        var file = new MenuFile(MenuFolder.SendTo, "Tool.lnk");
        _registry.BeforeChange = change =>
        {
            if (change == 2 && isChanged)
                files.Add(file.ToString(), "of another program");
        };

        // Act
        var write = () => new ChangeWriter(_registry, files).Write([new FileWrite(file, Before: null, new FileContent([1, 2, 3], FileAttributes.Archive)), Failing]);

        // Assert
        write.Should().Throw<IOException>().Which.Should().NotBeOfType<IncompleteChangeException>();
        files.TextOf(file.ToString()).Should().Be(isChanged ? "of another program" : null);
    }

    private static ValueWrite Failing => new(FolderKey.Child("gone"), "", null, RegistryValue.OfText("x"));

    private void Write(params RegistryWrite[] writes) => new ChangeWriter(_registry).Write(writes);
}
