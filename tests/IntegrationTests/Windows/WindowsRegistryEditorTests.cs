using AwesomeAssertions;

using Microsoft.Win32;

using System.Text;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public sealed class WindowsRegistryEditorTests : IDisposable
{
    private const string NoAdministrator = "Only an administrator can make a key of another owner.";

    private static readonly RegistryLocation Handler = new(Hive.LocalMachine, @"Software\Classes\Directory\shellex\ContextMenuHandlers\Tool");
    private static readonly RegistryLocation Verb = new(Hive.LocalMachine, @"Software\Classes\*\shell\Інструмент");

    private readonly TemporaryRegistry _registry = new();
    private readonly TemporaryRegistry? _pastRights = TemporaryRegistry.PastRights();

    public void Dispose()
    {
        _registry.Dispose();
        _pastRights?.Dispose();
    }

    [Theory]
    [InlineData(1, new byte[] { 65, 0, 0, 0 })]
    [InlineData(1, new byte[] { 65, 0 })] // no end mark
    [InlineData(1, new byte[] { 65, 0, 66 })] // half a letter
    [InlineData(1, new byte[0])]
    [InlineData(2, new byte[] { 37, 0, 65, 0, 37, 0, 0, 0 })]
    [InlineData(3, new byte[] { 1, 2, 3 })]
    [InlineData(4, new byte[] { 1, 0, 0, 0 })]
    [InlineData(4, new byte[] { 1 })]
    [InlineData(7, new byte[] { 65, 0, 0, 0, 66, 0, 0, 0, 0, 0 })]
    [InlineData(0x20000, new byte[] { 9 })]
    public void Value_IsWrittenToTheByte(int type, byte[] bytes)
    {
        // Arrange
        var value = new RegistryValue((RegistryValueType)type, bytes);
        _registry.Write(Verb);

        // Act
        _registry.SetValue(Verb, "Значення", value);

        // Assert
        _registry.Read(Verb)!.Values["Значення"].Should().Be(value);
    }

    [Fact]
    public void LockedKey_KeepsItsValues_UntilTheLockIsTakenAwayWithoutATrace()
    {
        // Arrange
        var key = new RegistryLocation(Hive.CurrentUser, @"Software\Order");
        _registry.Write(key, ("Classes", "a", RegistryValueKind.String));
        var before = _registry.Snapshot;
        var rights = _registry.ReadRights(key)!;
        var writes = new ChangeWrite[] { new RightsWrite(key, rights, KeyLock.On(rights)) };

        // Act
        new ChangeWriter(_registry).Write(writes);
        var write = () => _registry.SetValue(key, "Classes", RegistryValue.OfText("b"));

        // Assert
        KeyLock.IsOn(_registry.ReadRights(key)).Should().BeTrue();
        write.Should().Throw<UnauthorizedAccessException>();
        _registry.Read(key)!.Values["Classes"].Text.Should().Be("a");

        new ChangeWriter(_registry).Write(writes.Reversed);
        _registry.Snapshot.Should().Be(before);
        _registry.SetValue(key, "Classes", RegistryValue.OfText("b"));
    }

    [Fact]
    public void KeyOfAnotherOwner_IsWrittenTo_WithoutChangingItsRights()
    {
        // Arrange
        Assert.SkipWhen(_pastRights is null, NoAdministrator);
        _pastRights.CreateForeignKey(Verb);
        var before = _pastRights.Snapshot;

        // Act
        _pastRights.SetValue(Verb, "ProgrammaticAccessOnly", RegistryValue.OfText(""));
        var withValue = _pastRights.ReadRights(Verb);
        _pastRights.DeleteValue(Verb, "ProgrammaticAccessOnly");

        // Assert
        withValue.Should().Be(ForeignKeys.RightsOfWindows);
        _pastRights.Snapshot.Should().Be(before);

        var ordinary = () => WindowsRegistryEditor.WithinRights.SetValue(_pastRights.LocationOf(Verb), "x", RegistryValue.OfText(""));
        ordinary.Should().Throw<UnauthorizedAccessException>("the key is still closed to everyone else");
    }

    [Fact]
    public void RightsOfAKeyOfAnotherOwner_StayWhenAWriteFails()
    {
        // Arrange
        Assert.SkipWhen(_pastRights is null, NoAdministrator);
        _pastRights.CreateForeignKey(Verb);
        _pastRights.CreateKey(Verb.Child("command"), ForeignKeys.RightsOfWindows);
        var before = _pastRights.Snapshot;
        RegistryWrite[] writes =
        [
            new ValueWrite(Verb, "ProgrammaticAccessOnly", Before: null, RegistryValue.OfText("")),
            new KeyWrite(Verb.Child("command"), RegistryTree.Empty, After: null),
            new ValueWrite(Verb.Child("gone"), "", Before: null, RegistryValue.OfText("")),
        ];

        // Act
        var write = () => new ChangeWriter(_pastRights).Write(writes);

        // Assert
        write.Should().Throw<IOException>();
        _pastRights.Snapshot.Should().Be(before);
    }

    [Theory]
    [InlineData(true, ChangeKind.TurnOffForAllUsers)]
    [InlineData(false, ChangeKind.TurnOffForAllUsers)]
    [InlineData(true, ChangeKind.TurnOff)]
    [InlineData(false, ChangeKind.TurnOff)]
    public void ExtensionTurnedOff_ComesBackToTheByte_WithItsOwnerAndRights(bool isOfWindows, ChangeKind kind)
    {
        // Arrange
        var registry = isOfWindows ? _pastRights : _registry;
        Assert.SkipWhen(registry is null, NoAdministrator);
        if (isOfWindows)
            registry.CreateForeignKey(Handler);
        else
            registry.Write(Handler);
        registry.SetValue(Handler, "", RegistryValue.OfText("{ABCDEF01-2222-3333-4444-555555555555}"));
        registry.SetValue(Handler, "Odd", new RegistryValue(RegistryValueType.Text, [65, 0, 66]));
        registry.Write(new RegistryLocation(Hive.CurrentUser, "Software"));
        var before = registry.Snapshot;
        var writer = new ChangeWriter(registry);
        var item = new ShellExtension { Name = "Tool", Owner = OwnerApp.Unknown, Place = MenuPlace.Directory, Key = Handler };

        // Act
        var writes = Menus.PlannerOf(registry, new MenuCatalog([item], [])).ForSeveral(kind, [item]).Writes;
        writer.Write(writes);
        var moved = Handler.Parent!.Parent!.Child(@"-ContextMenuHandlers\Tool");
        var (rights, hidden) = (registry.ReadRights(moved), registry.Read(Handler.In(Hive.CurrentUser)));
        writer.Write(writes.Reversed);

        // Assert
        registry.Snapshot.Should().Be(before);
        writes.Should().OnlyContain(write => ((RegistryWrite)write).Key.Hive == (kind == ChangeKind.TurnOff ? Hive.CurrentUser : Hive.LocalMachine));
        if (kind is ChangeKind.TurnOff)
            hidden!.Values.Should().ContainSingle().Which.Value.Text.Should().StartWith("-");
        else if (isOfWindows)
            rights.Should().Be(ForeignKeys.RightsOfWindows, "the key is no more open where it was moved to");
    }

    [Fact]
    public void LinkToAnotherKey_IsNotFollowed()
    {
        // Arrange
        var target = new RegistryLocation(Hive.LocalMachine, @"Software\Classes\CLSID\Target");
        _registry.Write(target, ("", "untouched", RegistryValueKind.String));
        _registry.Write(Verb.Parent!);
        RegistryLinks.Create(_registry.LocationOf(Verb), _registry.LocationOf(target));
        _registry.Read(Verb)!.Values[""].Text.Should().Be("untouched", "Windows itself follows the link");

        // Act
        var write = () => _registry.SetValue(Verb, "", RegistryValue.OfText("changed"));
        var create = () => _registry.CreateKey(Verb.Child("command"), rights: null);
        var delete = () => _registry.DeleteKey(Verb);

        // Assert
        write.Should().Throw<UnauthorizedAccessException>();
        create.Should().Throw<UnauthorizedAccessException>();
        delete.Should().Throw<UnauthorizedAccessException>();
        _registry.Read(target)!.Values[""].Text.Should().Be("untouched");
        RegistryLinks.Delete(_registry.LocationOf(Verb));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LinkToAKeyThatDoesNotExist_CreatesNothing(bool isPastRights)
    {
        // Arrange
        var registry = isPastRights ? _pastRights : _registry;
        Assert.SkipWhen(registry is null, NoAdministrator);
        var target = new RegistryLocation(Hive.LocalMachine, @"Software\Classes\CLSID\Target");
        registry.Write(target.Parent!);
        registry.Write(Verb.Parent!);
        RegistryLinks.Create(registry.LocationOf(Verb), registry.LocationOf(target));
        registry.Read(Verb).Should().BeNull("to Windows such a link looks like no key");

        // Act
        var create = () => registry.CreateKey(Verb, rights: null);

        // Assert
        create.Should().Throw<UnauthorizedAccessException>();
        registry.Read(target).Should().BeNull();
        RegistryLinks.Delete(registry.LocationOf(Verb));
    }

    [Fact]
    public void DeepKeysWithLongNames_AreCreatedAndTakenBack()
    {
        // Arrange
        var tree = Enumerable.Range(0, 20).Aggregate(RegistryTree.Empty, (inner, _) => new RegistryTree([], [new NamedTree(new string('k', 255), inner)]));
        _registry.Write(Verb.Parent!);
        var before = _registry.Snapshot;
        var write = new KeyWrite(Verb, Before: null, tree);

        // Act
        new ChangeWriter(_registry).Write([write]);
        new ChangeWriter(_registry).Write([write.Reversed]);

        // Assert
        _registry.Snapshot.Should().Be(before);
    }

    [Fact]
    public void KeyThatIsThere_IsNotCreatedAgain()
    {
        // Arrange
        _registry.Write(Verb, ("", "Tool", RegistryValueKind.String));

        // Act
        var create = () => _registry.CreateKey(Verb, rights: null);

        // Assert
        create.Should().Throw<ChangeConflictException>();
        _registry.Read(Verb)!.Values[""].Text.Should().Be("Tool");
    }

    [Fact]
    public void LongNames_AreWritten()
    {
        // Arrange
        var key = Verb.Parent!.Child(new StringBuilder().Append('к', 255).ToString());
        var name = new string('v', 5000);
        _registry.Write(Verb.Parent!);

        // Act
        _registry.CreateKey(key, rights: null);
        _registry.SetValue(key, name, RegistryValue.OfNumber(1));

        // Assert
        _registry.Read(key)!.Values[name].Number.Should().Be(1);
    }
}
