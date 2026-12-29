using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.Application.Copies;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Catalog;

[CollectionDefinition(nameof(OnEachProcessor), DisableParallelization = true)]
public sealed class OnEachProcessor;

/// <summary>Windows takes the feature that hides commands for switched on where the processor is x64, and for switched off where it is ARM64.</summary>
[Collection(nameof(OnEachProcessor))]
public sealed class MarkOfProcessorTests : IDisposable
{
    private const string Hide = "HideBasedOnVelocityId";
    private const string Show = "ShowBasedOnVelocityId";
    private const string Submenu = @"HKCU\Software\Classes\*\shell\Tool";

    private readonly FakeSystem _system = new FakeSystem().WithFile("tool.exe").WithStoreCommands();

    public MarkOfProcessorTests() => _system.Registry.Add(@"HKCU\Software\Classes");

    private ChangeRunner Runner => new(_system.Registry, _system.Files, new ChangeWriter(_system.Registry, _system.Files), new ChangeWriter(_system.Registry), new FakeChangeLog(), TimeProvider.System);

    public void Dispose() => VerbMarks.IsWindowsForArm64 = false;

    [Theory]
    [InlineData(false, Hide, true)]
    [InlineData(false, Show, false)]
    [InlineData(true, Hide, false)]
    [InlineData(true, Show, true)]
    public void Command_IsOffByTheMarkOfThisWindows(bool isForArm64, string mark, bool isOff)
    {
        // Arrange
        VerbMarks.IsWindowsForArm64 = isForArm64;
        _system.Registry.Add(@"HKLM\Software\Classes\Directory\shell\cmd", ("", "Open here"), (mark, 0x639bc8)).Add(@"HKLM\Software\Classes\Directory\shell\cmd\command", ("", "tool.exe"));

        // Act
        var item = _system.ReadCatalog().Items.Single(item => item.RegisteredIn?.Name == "cmd");

        // Assert
        item.State.Should().Be(isOff ? MenuItemState.Disabled : MenuItemState.Enabled);
        item.DisableMarks.Select(found => (found.Kind, found.ValueName)).Should().Equal(isOff ? [(DisableMarkKind.HideBasedOnVelocityId, mark)] : []);
    }

    [Theory]
    [InlineData(false, Hide, Show)]
    [InlineData(true, Show, Hide)]
    public void Entry_IsTurnedOffByTheMarkOfThisWindows_AndTheOtherOneIsLeftAlone(bool isForArm64, string mark, string other)
    {
        // Arrange
        VerbMarks.IsWindowsForArm64 = isForArm64;
        var entry = StoreScenes.Key($@"{Submenu}\shell\a");
        _system.Registry.Add(Submenu, ("MUIVerb", "Tool"), ("SubCommands", "")).Add(entry.ToString(), ("MUIVerb", "a"), (other, 0x639bc8)).Add($@"{entry}\command", ("", "tool.exe"));
        var before = _system.Registry.Snapshot;

        // Act
        var off = Runner.Make(Switch(isOn: false));
        var (values, isOn) = (_system.Registry.Read(entry)!.Values, IsOn());
        Runner.Make(Switch(isOn: true));
        var after = _system.Registry.Snapshot;
        Runner.Run(Runner.Plan(Runner.Run(Runner.Plan(Runner.Make(Switch(isOn: false))))));

        // Assert
        off.Writes.Should().ContainSingle();
        (values[mark].Number, values[other].Number, isOn).Should().Be((0x639bc8, 0x639bc8, false));
        after.Should().Be(before);
        IsOn().Should().BeFalse("the change was undone and made again");

        ChangePlan Switch(bool isOn) => new CommandPlanner(_system.Registry).SwitchEntry([new CommandKey(MenuPlace.AllFiles, StoreScenes.Key(Submenu))], 0, "a", "a", isOn);

        bool IsOn() => new CommandReader(_system.Registry, _system, _system).ReadSubmenu(new CommandKey(MenuPlace.AllFiles, StoreScenes.Key(Submenu)))!.Entries.Single().IsOn;
    }

    /// <summary>On Windows for ARM64 the edition for x64 wrote the mark that does nothing there. The way back from that has to be open.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Helper_TakesEitherMark_ForACommandOfWindows(bool isForArm64)
    {
        // Arrange
        VerbMarks.IsWindowsForArm64 = isForArm64;
        var (key, hidden) = (StoreScenes.Key(StoreScenes.ShareWith), RegistryValue.OfNumber(0x639bc8));

        // Act & Assert
        foreach (var mark in new[] { Hide, Show })
        {
            MenuKeys.Allow(_system.Registry, [new ValueWrite(key, mark, hidden, After: null)]).Should().BeTrue();
            MenuKeys.Allow(_system.Registry, [new ValueWrite(key.Parent!, mark, null, hidden)]).Should().BeFalse();
        }
    }

    /// <summary>A copy is taken to a computer with the other processor, where what was off has to be off again.</summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Copy_SaysTheSameOnTheOtherProcessor(bool isMadeOnArm64, bool isTakenToArm64)
    {
        // Arrange
        VerbMarks.IsWindowsForArm64 = isMadeOnArm64;
        var made = VerbMarks.HideByFeature;
        _system.Registry.Add(Submenu, ("MUIVerb", "Tool"), ("SubCommands", ""))
            .Add($@"{Submenu}\shell\a", ("MUIVerb", "a"), (made, 0x639bc8)).Add($@"{Submenu}\shell\a\command", ("", "tool.exe"))
            .Add($@"{Submenu}\shell\b", ("MUIVerb", "b"), (VerbMarks.HideByFeatureElsewhere, 0x639bc8)).Add($@"{Submenu}\shell\b\command", ("", "tool.exe"))
            .Add($@"{Submenu}\shell\c", ("MUIVerb", "c"), (made, 1)).Add($@"{Submenu}\shell\c\command", ("", "tool.exe"))
            .Add(StoreScenes.ShareWith, (StoreScenes.Handler, $"-{StoreScenes.ShareWithClass}"), (made, 0x639bc8));
        var inFile = CopyForProcessor.ForFile(CopyScenes.CopyOf(_system));

        // Act
        VerbMarks.IsWindowsForArm64 = isTakenToArm64;
        var copy = CopyForProcessor.FromFile(inFile, isOwn: false)!;
        CopyCheck.Check(copy);

        // Assert
        var entries = copy.Items.OfType<CopiedClassic>().Single(item => item.Name == "Tool").Parts.Single().Key.Keys.Single().Keys;
        entries.Select(entry => entry.Values.Single(value => value.Name.EndsWith("BasedOnVelocityId", StringComparison.Ordinal)).Name).Should().Equal(VerbMarks.HideByFeature, VerbMarks.HideByFeatureElsewhere, made);
        copy.Items.OfType<CopiedStoreCommand>().Single(command => command.Name == "Windows.ModernShareFlyout").IsOff.Should().BeTrue();
        inFile.Items.OfType<CopiedStoreCommand>().SelectMany(command => command.Hidden).Single().Value.Name.Should().Be(Hide, "older versions of the app read the file as well");
    }

    /// <summary>One value cannot have the name of another.</summary>
    [Fact]
    public void CopyWithBothMarks_KeepsThemAsTheyAre()
    {
        // Arrange
        VerbMarks.IsWindowsForArm64 = true;
        CopiedValue hide = new(Hide, RegistryValueType.Number, Text: null, [0xc8, 0x9b, 0x63, 0]), show = new(Show, RegistryValueType.Number, Text: null, [1, 0, 0, 0]);
        var copy = new MenuCopy(new CopyOrigin(default, "", "", ""), [new CopiedClassic("*", "shell", "Tool", [new CopiedPart(IsForAll: false, IsAside: false, new CopiedKey("", [hide, show], []))], [])]);

        // Act
        var result = CopyForProcessor.FromFile(copy, isOwn: false)!;

        // Assert
        result.Items.OfType<CopiedClassic>().Single().Parts.Single().Key.Values.Should().Equal(hide, show);
    }

    /// <summary>The file may be from anywhere, and is looked through only afterwards.</summary>
    [Fact]
    public void CopyWithoutWhatItShouldHave_IsLeftForTheCheck()
    {
        // Arrange
        VerbMarks.IsWindowsForArm64 = true;
        var copy = new MenuCopy(null!, [
            null!, new CopiedClassic(null!, null!, null!, null!, null!), new CopiedClassic("*", "shell", "Tool", [null!, new CopiedPart(false, false, null!), new CopiedPart(true, false, new CopiedKey("", null!, null!))], []),
            new CopiedClassic("*", "shell", "Other", [new CopiedPart(false, false, new CopiedKey("", [null!, new CopiedValue(null!, default, null, null)], [null!]))], []), new CopiedStoreCommand("x", [null!, new CopiedMark(true, null!)]),
        ]);

        // Act
        var check = () => CopyCheck.Check(CopyForProcessor.FromFile(copy, isOwn: true));

        // Assert
        check.Should().Throw<CopyException>().Which.Failure.Should().Be(CopyFailure.Damaged);
        CopyForProcessor.FromFile(inFile: null, isOwn: false).Should().BeNull();
    }

    /// <summary>The first version of the app, for x64 alone, wrote what was in the keys of a computer for ARM64 as it was. Restored there, nothing is to change.</summary>
    [Theory]
    [InlineData("1.0.0", true, Hide)]
    [InlineData("1.0.0", false, Show)]
    [InlineData("1.1.0", true, Show)]
    public void OwnCopyOfTheFirstVersion_IsTakenAsItIs(string app, bool isOwn, string expected)
    {
        // Arrange
        VerbMarks.IsWindowsForArm64 = true;
        CopiedValue mark = new(Hide, RegistryValueType.Number, Text: null, [0xc8, 0x9b, 0x63, 0]);
        var copy = new MenuCopy(new CopyOrigin(default, "", "", app), [
            new CopiedClassic("Directory", "shell", "cmd", [new CopiedPart(IsForAll: true, IsAside: false, new CopiedKey("", [mark], []))], []),
            new CopiedStoreCommand("Windows.ModernShareFlyout", [new CopiedMark(IsForAll: true, mark)]),
        ]);

        // Act
        var result = CopyForProcessor.FromFile(copy, isOwn)!;

        // Assert
        result.Items.OfType<CopiedClassic>().Single().Parts.Single().Key.Values.Single().Name.Should().Be(expected);
        result.Items.OfType<CopiedStoreCommand>().Single().IsOff.Should().BeTrue();
    }

    /// <summary>A copy may bring the mark that does nothing here along with the one that counts, or take it away. The class of the entry has its dash for the other one.</summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public void MarkThatDoesNotCount_ComesAndGoes_WithoutTheClass(bool isForArm64, bool isThereBefore)
    {
        // Arrange
        VerbMarks.IsWindowsForArm64 = isForArm64;
        const string classId = "{ABCDEF01-2222-3333-4444-555555555555}";
        var (entry, hidden) = (StoreScenes.Key($@"{Submenu}\shell\a"), RegistryValue.OfNumber(0x639bc8));
        _system.Registry.Add(Submenu, ("MUIVerb", "Tool"), ("SubCommands", "")).Add(entry.ToString(), [
            (StoreScenes.Handler, isThereBefore ? classId : $"-{classId}"), (isThereBefore ? VerbMarks.HideByFeatureElsewhere : VerbMarks.HideByFeature, 0x639bc8)]);
        var before = _system.Registry.Snapshot;

        // Act
        List<ChangeWrite> writes = isThereBefore
            ? [new ValueWrite(entry, VerbMarks.HideByFeature, null, hidden), new ValueWrite(entry, StoreScenes.Handler, RegistryValue.OfText(classId), RegistryValue.OfText($"-{classId}")), new ValueWrite(entry, VerbMarks.HideByFeatureElsewhere, hidden, null)]
            : [new ValueWrite(entry, VerbMarks.HideByFeatureElsewhere, null, hidden)];
        var made = Runner.Make(new ChangePlan(ChangeKind.Restore, "", [], writes, []));
        var restored = _system.Registry.Snapshot;
        var undone = Runner.Run(Runner.Plan(made));
        var after = _system.Registry.Snapshot;
        Runner.Run(Runner.Plan(undone));

        // Assert
        after.Should().Be(before);
        _system.Registry.Snapshot.Should().Be(restored);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EditThatBringsTheMarkThatDoesNotCount_TurnsNothingOff_WhenItIsMadeAgain(bool isForArm64)
    {
        // Arrange
        VerbMarks.IsWindowsForArm64 = isForArm64;
        var entry = StoreScenes.Key($@"{Submenu}\shell\a");
        _system.Registry.Add(Submenu, ("MUIVerb", "Tool"), ("SubCommands", "")).Add(entry.ToString(), ("MUIVerb", "a"));

        // Act
        var made = Runner.Make(new ChangePlan(ChangeKind.Edit, "", [], [new ValueWrite(entry, VerbMarks.HideByFeatureElsewhere, null, RegistryValue.OfNumber(0x639bc8))], []));
        Runner.Run(Runner.Plan(Runner.Run(Runner.Plan(made))));

        // Assert
        _system.Registry.Read(entry)!.Values.Keys.Should().BeEquivalentTo("MUIVerb", VerbMarks.HideByFeatureElsewhere);
    }
}
