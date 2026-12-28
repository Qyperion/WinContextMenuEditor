using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.Application.Copies;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Changes;

public class ClassUsesTests
{
    private const string GiveAccess = "{F81E9010-6EA4-11CE-A7FF-00AA003CA9F6}";
    private const string QuickAccess = "{B455F46E-E4AF-4035-B0A4-CF18D2F6F28E}";
    private const string SendToMyPhone = "{2F788D0F-1317-441B-86D2-4725301BD49D}";
    private const string ShareWith = "{9AD244DF-E071-4B65-B741-2A4C5F52BF32}";
    private const string Unknown = "{ABCDEF01-2222-3333-4444-555555555555}";

    private readonly FakeSystem _system = new();

    public ClassUsesTests() => _system.Registry.Add(@"HKCU\Software").Add(@"HKLM\Software");

    [Theory]
    [InlineData(GiveAccess, ClassUse.SharingTab)]
    [InlineData("{596AB062-B4D2-4215-9F74-E9109B0A8153}", ClassUse.PreviousVersionsTab)]
    [InlineData("{E2BF9676-5F8F-435C-97EB-11607A5BEDF7}", ClassUse.ModernShare)]
    [InlineData("{FFE2A43C-56B9-4BF5-9A79-CC6D4285608A}", ClassUse.PhotoViewer)]
    [InlineData("{470C0EBD-5D73-4D58-9CED-E91E22E23282}", ClassUse.Start)]
    [InlineData("{F3D06E7C-1E45-4A26-847E-F9FCDEE59BE0}", ClassUse.CopyPathButton)]
    public void BlockingAClassThatWindowsUsesElsewhere_TellsWhatElseIsGone(string classId, ClassUse expected)
    {
        // Arrange
        var item = Extension(classId);

        // Act
        var (blocked, turnedOff) = (Planner.Block(item, Hive.CurrentUser), Planner.TurnOff([item], item.Name));

        // Assert
        item.MayBeBlocked.Should().BeTrue();
        blocked.AlsoLost.Should().Equal(expected);
        blocked.CanTurnOffInstead.Should().BeTrue();
        turnedOff.Writes.Should().NotBeEmpty();
        turnedOff.AlsoLost.Should().BeEmpty("only this item is hidden, and the class stays");
        turnedOff.CanTurnOffInstead.Should().BeFalse("that is what it does");
    }

    [Fact]
    public void ItemThatCannotBeTurnedOff_OrIsOff_IsNotToBeTurnedOffInstead()
    {
        // Arrange
        var item = Extension(GiveAccess);
        MenuItem[] items = [item with { Lock = ItemLock.OpensFiles }, item with { DisableMarks = [new DisableMark(DisableMarkKind.MovedAside, item.Key, ValueName: null)] }];

        // Act
        var plans = items.Select(other => Planner.Block(other, Hive.CurrentUser)).ToList();

        // Assert
        plans.Should().AllSatisfy(plan => (plan.AlsoLost.Count, plan.CanTurnOffInstead).Should().Be((1, false)));
    }

    [Theory]
    [InlineData(QuickAccess)]
    [InlineData(SendToMyPhone)]
    [InlineData(ShareWith)]
    public void ClassThatIsNeverBlocked_IsNotOffered(string classId)
    {
        // Arrange
        var item = Extension(classId);

        // Act
        var plans = new[] { Hive.CurrentUser, Hive.LocalMachine }.Select(hive => Planner.Block(item, hive));

        // Assert
        (item.CanBeBlocked, item.MayBeBlocked).Should().Be((true, false));
        plans.Should().AllSatisfy(plan => plan.Writes.Should().BeEmpty());
    }

    [Fact]
    public void AnyOtherClass_TakesNothingElseWithIt()
    {
        // Arrange
        var item = Extension(Unknown);

        // Act
        var plan = Planner.Block(item, Hive.LocalMachine);

        // Assert
        plan.Writes.Should().NotBeEmpty();
        plan.AlsoLost.Should().BeEmpty();
        plan.CanTurnOffInstead.Should().BeFalse("nothing else speaks against it");
    }

    [Fact]
    public void LettingAClassGo_LosesNothing()
    {
        // Arrange
        _system.Registry.Add($@"HKCU\{RegistryLocation.BlockedClasses}", (GiveAccess, ""));
        var item = Extension(GiveAccess);

        // Act
        var plan = Planner.TurnOn([item], item.Name);

        // Assert
        plan.Writes.Should().ContainSingle();
        plan.AlsoLost.Should().BeEmpty();
    }

    [Theory]
    [InlineData(QuickAccess, ClassUse.QuickAccess)]
    [InlineData(SendToMyPhone, ClassUse.ModernMenu)]
    [InlineData(ShareWith, ClassUse.ModernMenu)]
    [InlineData(GiveAccess, ClassUse.SharingTab)]
    public void CopyOfSomebodyElse_ThatBlocksSuchAClass_IsToldOf(string classId, ClassUse expected)
    {
        // Arrange
        var system = CopyScenes.Full();
        var copy = CopyScenes.CopyOf(system);
        copy = copy with { Items = [.. copy.Items, new CopiedBlock([new CopiedMark(IsForAll: false, new CopiedValue(classId, RegistryValueType.Text, "", Bytes: null))])] };
        CopyCheck.Check(copy);
        var comparer = CopyScenes.ComparerOf(system);
        var comparison = comparer.Compare(copy, isOwn: false);

        // Act
        var plan = comparer.Plan(comparison, comparison.Differences, "copy");

        // Assert
        plan.IsFromCopy.Should().BeTrue("such a plan is always asked about");
        plan.AlsoLost.Should().Equal(expected);
    }

    private ChangePlanner Planner => _system.PlannerOf(_system.ReadCatalog());

    private ShellExtension Extension(string classId)
    {
        _system.Registry.Add($@"HKLM\{RegistryLocation.Classes}\*\shellex\ContextMenuHandlers\Tool", ("", classId));
        return _system.ReadCatalog().Items.OfType<ShellExtension>().Single();
    }
}
