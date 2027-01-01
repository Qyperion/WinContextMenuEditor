using AwesomeAssertions;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public sealed class ChangeLogFolderTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"WinContextMenuEditor.Tests.{Guid.NewGuid():N}");
    private readonly ChangeLogFolder _log;

    public ChangeLogFolderTests() => _log = new ChangeLogFolder(Path.Combine(_folder, "history"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Change_IsReadAsItWasSaved()
    {
        // Arrange
        var key = new RegistryLocation(Hive.LocalMachine, @"Software\Classes\*\shell\Інструмент");
        var tree = new RegistryTree(
            [new NamedValue("", new RegistryValue(RegistryValueType.ExpandableText, [37, 0, 0, 0])), new NamedValue("Odd", new RegistryValue((RegistryValueType)0x20000, []))],
            [new NamedTree("command", RegistryTree.Empty)],
            "O:SY");
        var change = Change(DateTimeOffset.Now) with
        {
            Writes = [new ValueWrite(key, "ProgrammaticAccessOnly", null, RegistryValue.OfText("")), new KeyWrite(key, tree, null)],
            ItemNames = ["Інструмент", "Tool"],
            KnownItems = ["CastToDevice", "Share"],
            KnownNames = ["CastToDevice", null],
        };

        // Act
        _log.Save(change);
        var history = _log.Read();

        // Assert
        history.Unreadable.Should().BeEmpty();
        var read = history.Changes.Should().ContainSingle().Subject;
        (read with { Writes = change.Writes, ItemNames = change.ItemNames, KnownItems = change.KnownItems, KnownNames = change.KnownNames }).Should().Be(change);
        read.ItemNames.Should().Equal("Інструмент", "Tool");
        read.KnownItems.Should().Equal("CastToDevice", "Share");
        read.KnownNames.Should().Equal("CastToDevice", null);
        read.Writes.Should().HaveCount(2);
        read.Writes[0].Should().Be(change.Writes[0]);
        var deleted = read.Writes[1].Should().BeOfType<KeyWrite>().Subject;
        deleted.Key.Should().Be(key);
        deleted.After.Should().BeNull();
        deleted.Before!.HoldsSameAs(tree).Should().BeTrue();
        deleted.Before.Rights.Should().Be("O:SY");
    }

    [Fact]
    public void WritesOfFilesAndRights_AreReadAsTheyWereSaved()
    {
        // Arrange
        var change = Change(DateTimeOffset.Now) with
        {
            Writes =
            [
                new RightsWrite(new RegistryLocation(Hive.CurrentUser, @"Software\Order"), "D:AI(A;ID;KA;;;BA)", "D:AI(D;;DC;;;WD)(A;ID;KA;;;BA)"),
                new FileWrite(new MenuFile(MenuFolder.WinX, @"Group1\1 - Стіл.lnk"), new FileContent([1, 0, 255], FileAttributes.Hidden | FileAttributes.NotContentIndexed), null),
                new GroupWrite(new MenuFile(MenuFolder.WinX, "Group1"), FileAttributes.Directory | FileAttributes.ReadOnly, null),
            ],
        };

        // Act
        _log.Save(change);
        var history = _log.Read();

        // Assert
        history.Unreadable.Should().BeEmpty();
        history.Changes.Should().ContainSingle().Which.Writes.Should().Equal(change.Writes);
    }

    [Fact]
    public void WriteOfAPartOfANumber_IsReadAsItWasSaved_AndNoOtherSpeaksOfParts()
    {
        // Arrange
        var write = new ValueWrite(new RegistryLocation(Hive.CurrentUser, @"Software\App"), "Menu", null, RegistryValue.OfNumber(-3));
        var change = Change(DateTimeOffset.Now) with { Writes = [write with { Part = new NumberPart(2, uint.MaxValue) }, write with { Part = new NumberPart(4, Missing: null) }, write] };

        // Act
        _log.Save(change);
        var history = _log.Read();

        // Assert
        history.Unreadable.Should().BeEmpty();
        history.Changes.Should().ContainSingle().Which.Writes.Should().Equal(change.Writes);
        File.ReadAllText(Directory.GetFiles(Path.Combine(_folder, "history")).Single()).Split(nameof(ValueWrite.Part)).Should().HaveCount(3);
    }

    [Fact]
    public void RecordOfAnEarlierVersion_IsStillRead()
    {
        // Arrange
        Directory.CreateDirectory(Path.Combine(_folder, "history"));
        File.WriteAllText(Path.Combine(_folder, "history", "20261223-010203-old.json"), """
            {"Id":"0f8fad5b-d9cb-469f-a165-70867728950e","Time":"2026-12-23T03:02:03+02:00","Kind":"TurnOff","Subject":"Tool","ItemCount":1,"State":"Done","Writes":[
            {"write":"value","Key":{"Hive":"LocalMachine","Path":"Software\\Classes\\*\\shell\\Tool"},"Name":"ProgrammaticAccessOnly","Before":null,"After":{"Type":"Text","Bytes":"AAA="}},
            {"write":"key","Key":{"Hive":"CurrentUser","Path":"Software\\Classes\\Tool"},"Before":{"Values":[{"Name":"","Value":{"Type":"Number","Bytes":"AQAAAA=="}}],"SubKeys":[{"Name":"In","Tree":{"Values":[],"SubKeys":[],"Rights":null}}],"Rights":"O:SY"},"After":null}]}
            """);

        // Act
        var history = _log.Read();

        // Assert
        history.Unreadable.Should().BeEmpty();
        var change = history.Changes.Should().ContainSingle().Subject;
        (change.ItemNames, change.KnownItems, change.KnownNames).Should().Be((null, null, null));
        var writes = change.Writes;
        writes[0].Should().Be(new ValueWrite(new RegistryLocation(Hive.LocalMachine, @"Software\Classes\*\shell\Tool"), "ProgrammaticAccessOnly", null, RegistryValue.OfText("")));
        writes[1].Should().BeOfType<KeyWrite>().Which.Before!.Rights.Should().Be("O:SY");
    }

    [Fact]
    public void ChangeThatIsOnlyPutBack_KeepsItsPlaceAmongThoseSavedLater()
    {
        // Arrange
        var (first, second) = (Change(DateTimeOffset.Now), Change(DateTimeOffset.Now));
        _log.Save(first);
        Thread.Sleep(20);
        _log.Save(second);
        var savedAt = _log.SavedAt(first.Id);

        // Act
        _log.Save(first with { State = ChangeState.Started });
        var meanwhile = _log.ReadSavedSince(DateTimeOffset.MinValue);
        _log.Save(first, savedAt);

        // Assert
        meanwhile.Select(change => change.Id).Should().Equal(second.Id, first.Id);
        _log.ReadSavedSince(DateTimeOffset.MinValue).Select(change => (change.Id, change.State)).Should().Equal((first.Id, ChangeState.Done), (second.Id, ChangeState.Done));
        _log.SavedAt(first.Id).Should().Be(savedAt);
        _log.SavedAt(Guid.NewGuid()).Should().BeNull();
    }

    [Fact]
    public void Changes_ComeNewestFirst_AndOneTakesThePlaceOfItself()
    {
        // Arrange
        var (old, recent) = (Change(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(2))), Change(DateTimeOffset.Now));

        // Act
        _log.Save(old);
        _log.Save(recent);
        _log.Save(old with { State = ChangeState.Undone });
        var withBoth = _log.Read().Changes;
        _log.Remove(recent.Id);

        // Assert
        withBoth.Select(change => (change.Id, change.State)).Should().Equal((recent.Id, ChangeState.Done), (old.Id, ChangeState.Undone));
        _log.Read().Changes.Should().ContainSingle().Which.Id.Should().Be(old.Id);
    }

    [Fact]
    public async Task RecordThatAnotherCopyOfTheAppReads_IsReplacedAsSoonAsItLetsGo()
    {
        // Arrange
        var change = Change(DateTimeOffset.Now);
        _log.Save(change);
        Task undone;

        // Act
        using (new FileStream(Directory.GetFiles(Path.Combine(_folder, "history")).Single(), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            undone = Task.Run(() => _log.Save(change with { State = ChangeState.Undone }), TestContext.Current.CancellationToken);
            await Task.Delay(200, TestContext.Current.CancellationToken);
            undone.IsCompleted.Should().BeFalse();
        }

        await undone;

        // Assert
        _log.Read().Changes.Should().ContainSingle().Which.State.Should().Be(ChangeState.Undone);
    }

    [Fact]
    public void DamagedRecord_IsNamed_AndTheOthersAreRead()
    {
        // Arrange
        _log.Save(Change(DateTimeOffset.Now));
        var damaged = Path.Combine(_folder, "history", "20260101-000000-x.json");
        File.WriteAllText(damaged, "{");

        // Act
        var history = _log.Read();

        // Assert
        history.Changes.Should().ContainSingle();
        history.Unreadable.Should().Equal(damaged);
    }

    [Fact]
    public void HistoryNobodyWroteYet_IsEmpty()
    {
        // Act
        var history = _log.Read();

        // Assert
        history.Changes.Should().BeEmpty();
        Directory.Exists(_folder).Should().BeFalse();
    }

    private static Change Change(DateTimeOffset time) => new(Guid.NewGuid(), time, ChangeKind.TurnOff, "Tool", 1, ChangeState.Done, []);
}
