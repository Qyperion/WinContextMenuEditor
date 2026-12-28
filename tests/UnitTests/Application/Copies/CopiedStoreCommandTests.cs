using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Copies;

/// <summary>What copies say of the commands that Windows itself has in the modern menu, those of older versions of this app among them.</summary>
public class CopiedStoreCommandTests
{
    private const string Share = "Windows.ModernShare";
    private const string ShareWith = "Windows.ModernShareFlyout";

    private static readonly CopiedMark Hidden = new(IsForAll: true, new CopiedValue(StoreScenes.Mark, RegistryValueType.Number, Text: null, [0xc8, 0x9b, 0x63, 0]));

    private readonly FakeSystem _system = new FakeSystem().WithStoreCommands();

    public CopiedStoreCommandTests() => _system.Registry.Add(@"HKCU\Software\Classes");

    /// <summary>The first versions of this app hid a command by a mark that Windows does not heed there. Neither a new copy nor a comparison takes that for off.</summary>
    [Theory]
    [InlineData(StoreScenes.ShareWithClass, null, false)]
    [InlineData(StoreScenes.ShareWithClass, StoreScenes.Hidden, false)]
    [InlineData($"-{StoreScenes.ShareWithClass}", StoreScenes.Hidden, true)]
    [InlineData("", StoreScenes.Hidden, true)]
    public void NewCopy_SaysWhetherTheCommandIsReallyOff_AndNothingElseOfIt(string handler, int? mark, bool isOff)
    {
        // Arrange
        _system.Registry.Add(StoreScenes.ShareWith, [(StoreScenes.Handler, handler), .. mark is { } number ? new (string, object)[] { (StoreScenes.Mark, number) } : []]);

        // Act
        var copy = CopyScenes.CopyOf(_system);

        // Assert
        copy.Items.OfType<CopiedStoreCommand>().Select(item => (item.Name, item.Hidden.Count > 0)).Should().Equal((ShareWith, isOff), ("Windows.SendToMyPhone", false));
        copy.Items.OfType<CopiedStoreCommand>().First().Hidden.Should().AllSatisfy(hidden => (hidden.IsForAll, hidden.Value.Name, Convert.ToHexString(hidden.Value.Bytes!)).Should().Be((true, StoreScenes.Mark, "C89B6300")));
        ((Action)(() => CopyCheck.Check(copy))).Should().NotThrow();
        Compare(copy).Differences.Should().BeEmpty();
    }

    /// <summary>What a copy says is off is off once it is restored, though an older version wrote less than it takes.</summary>
    [Theory]
    [InlineData(true, StoreScenes.ShareWithClass, null, DifferenceKind.TurnedOn)]
    [InlineData(true, StoreScenes.ShareWithClass, StoreScenes.Hidden, DifferenceKind.TurnedOn)]
    [InlineData(false, $"-{StoreScenes.ShareWithClass}", StoreScenes.Hidden, DifferenceKind.TurnedOff)]
    [InlineData(false, null, StoreScenes.Hidden, DifferenceKind.TurnedOff)]
    public void OldCopy_IsRestoredToWhatItSays_WithoutTakingTheClassForAStranger(bool wasOff, string? handler, int? mark, DifferenceKind expected)
    {
        // Arrange
        _system.Registry.DeleteValue(StoreScenes.Key(StoreScenes.ShareWith), StoreScenes.Handler);
        _system.Registry.Add(StoreScenes.ShareWith, [.. handler is null ? [] : new (string, object)[] { (StoreScenes.Handler, handler) }, .. mark is { } number ? new (string, object)[] { (StoreScenes.Mark, number) } : []]);
        var copy = Copy(new CopiedStoreCommand(ShareWith, wasOff ? [Hidden] : []));

        // Act
        var comparison = Compare(copy);
        var difference = comparison.Differences.Single(difference => difference.Copied is not null);
        var plan = Restore(comparison, difference);

        // Assert
        (difference.Kind, difference.CanBeRestored, difference.NeedsAdministrator).Should().Be((expected, true, true));
        difference.Starts.Should().BeEmpty("it is the class that Windows itself has there");
        MenuKeys.Allow(_system.Registry, [.. plan.Cast<RegistryWrite>()]).Should().BeTrue();
        new ChangeWriter(_system.Registry).Write(plan);
        var values = _system.Registry.Read(StoreScenes.Key(StoreScenes.ShareWith))!.Values;
        values[StoreScenes.Handler].Text!.ToUpperInvariant().Should().Be($"{(wasOff ? "-" : "")}{StoreScenes.ShareWithClass.ToUpperInvariant()}");
        values.ContainsKey(StoreScenes.Mark).Should().Be(wasOff);
        Compare(copy).Differences.Where(left => left.Copied is not null).Should().BeEmpty();
    }

    /// <summary>In an older version Share of the modern menu had a switch of its own, which did nothing. Who had it off wanted it to be gone, and that is up to the extension now.</summary>
    [Theory]
    [InlineData(true, "on", "on", "TurnedOn")]
    [InlineData(true, "on", "off for the user", "")]
    [InlineData(true, "off for the user", "on", "TurnedOn")]
    [InlineData(true, "off for the user", "off for the user", "")]
    [InlineData(false, "on", "on", "")]
    [InlineData(false, "on", "off for the user", "TurnedOff")]
    public void OldCopyOfShare_IsAboutTheExtensionThatBringsIt(bool wasHidden, string then, string now, string expected)
    {
        // Arrange
        Put(then);
        var copy = CopyScenes.CopyOf(_system);
        copy = copy with { Items = [new CopiedStoreCommand(Share, wasHidden ? [Hidden] : []), .. copy.Items] };
        Put(now);

        // Act
        ((Action)(() => CopyCheck.Check(copy))).Should().NotThrow();
        var comparison = Compare(copy);
        new ChangeWriter(_system.Registry).Write(Restore(comparison, [.. comparison.Differences]));

        // Assert
        string.Join(", ", comparison.Differences.Select(difference => difference.Kind)).Should().Be(wasHidden && now != then && now is not "on" ? "Changed" : expected);
        comparison.Differences.Should().AllSatisfy(difference => difference.Item!.IsShare.Should().BeTrue());
        _system.ReadCatalog().Items.Where(item => item.IsShare).Should().HaveCount(2).And.AllSatisfy(item => item.State.Should().Be(wasHidden || then is not "on" ? MenuItemState.Disabled : MenuItemState.Enabled));
        _system.Registry.Read(StoreScenes.Key(StoreScenes.Share))!.Values.Should().NotContainKey(StoreScenes.Mark);
        Compare(copy).Differences.Should().BeEmpty("it is as the copy has it");

        void Put(string state)
        {
            var share = _system.ReadCatalog().Items.OfType<ShellExtension>().Single();
            var planner = _system.PlannerOf(_system.ReadCatalog());
            new ChangeWriter(_system.Registry).Write((state is "on" ? planner.TurnOn([share], "") : planner.TurnOff([share], "")).Writes);
        }
    }

    /// <summary>A copy may be from anybody.</summary>
    [Theory]
    [InlineData("HKCU", StoreScenes.ShareWith, StoreScenes.Mark)]
    [InlineData("HKCU", StoreScenes.ShareWith, StoreScenes.Handler)]
    [InlineData("HKLM", StoreScenes.ShareWith, StoreScenes.Handler)]
    [InlineData("HKLM", StoreScenes.Share, StoreScenes.Handler)]
    public void NothingElse_IsWrittenToTheStoreForACopy(string hive, string command, string name)
    {
        // Arrange
        var write = new ValueWrite(StoreScenes.Key(hive + command[4..]), name, Before: null, name is StoreScenes.Mark ? RegistryValue.OfNumber(StoreScenes.Hidden) : RegistryValue.OfText("{ABCDEF01-2222-3333-4444-555555555555}"));

        // Act & Assert
        CopyKeys.Allow(_system.Registry, [write]).Should().BeFalse();
    }

    private static MenuCopy Copy(params IReadOnlyList<CopiedItem> items) => new(new CopyOrigin(default, "THERE", "Windows 11", "1.0"), items);

    private CopyComparison Compare(MenuCopy copy) => CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true);

    private IReadOnlyList<ChangeWrite> Restore(CopyComparison comparison, params IReadOnlyCollection<CopyDifference> picked) => CopyScenes.ComparerOf(_system).Plan(comparison, picked, "copy").Writes;
}
