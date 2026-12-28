using AwesomeAssertions;

using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Application.Removal;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.ModernMenu;

/// <summary>Where the user's own commands stand in the menu that can be arranged, from the moment they are let in.</summary>
public class OwnMenuPackageTests
{
    private const string Own = $@"{ArrangedScenes.User}\extensions\{ArrangedScenes.OwnFamily}";
    private const string OfOther = $@"{ArrangedScenes.User}\extensions\{ArrangedScenes.Family}";

    private readonly FakeChangeLog _log = new();
    private readonly FakePackage _package = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CommandsThatAreLetIn_AreInTheMainMenu_WhetherTheMenuIsThereYetOrNot(bool isLive)
    {
        // Arrange
        var system = isLive ? ArrangedScenes.Live() : ArrangedScenes.Installed();
        var before = system.Registry.Snapshot;
        _package.Remove();

        // Act
        PackageOf(system).Register();
        var isThere = system.WithOwnPackage().ReadCatalog().Arrangement is not null;
        system.Registry.Add($@"{ArrangedScenes.Folder}\DefaultState");
        var place = system.ReadCatalog().Arrangement!.OwnCommands;
        var change = _log.Only;

        // Assert
        isThere.Should().Be(isLive, "what this app writes does not look like the menu");
        place.Should().Be(new OwnCommandsPlace(ArrangedScenes.OwnFamily, ArrangedPlace.MainMenu, IsChosen: true));
        (change.Kind, change.Subject, change.State).Should().Be((ChangeKind.PutIntoMainMenu, "", ChangeState.Done));
        system.ValueOf(Own).Should().Be(RegistryValue.OfNumber(1));
        if (!isLive)
            system.Registry.DeleteKey(ArrangedScenes.Key($@"{ArrangedScenes.Folder}\DefaultState"));
        RunnerOf(system).Run(RunnerOf(system).Plan(change));
        system.Registry.Snapshot.Should().Be(before);
    }

    /// <summary>The user reads it in the question before.</summary>
    [Theory]
    [InlineData(false, null, ArrangedPlace.MainMenu)]
    [InlineData(false, "1", ArrangedPlace.MainMenu)] // a text counts for nothing
    [InlineData(false, 0, null)]
    [InlineData(false, 1, null)]
    [InlineData(true, null, ArrangedPlace.Submenu)]
    [InlineData(true, 1, null)]
    public void PlaceThatIsPromised_IsTheOneTheyGet(bool isProtected, object? before, ArrangedPlace? promised)
    {
        // Arrange
        var system = ArrangedScenes.Live().WithOwnPackage();
        if (before is not null)
            system.Registry.Add(Own, ("Enabled", before));
        if (isProtected)
            system.Protect();
        _package.Remove();

        // Act
        var said = new ArrangedMenu(system.Registry).PlaceOfOwnFirst;
        PackageOf(system).Register();

        // Assert
        said.Should().Be(promised);
        system.ReadCatalog().Arrangement!.OwnCommands!.Place.Should().Be(promised ?? (before is 1 ? ArrangedPlace.MainMenu : ArrangedPlace.Submenu));
    }

    [Theory]
    [InlineData(MenuPackageState.NotRegistered, false)]
    [InlineData(MenuPackageState.NotRegistered, true)]
    [InlineData(MenuPackageState.Stale, false)]
    [InlineData(MenuPackageState.Stale, true)]
    public void PlaceThatIsPromised_IsTheOneTheyGet_WhateverWasThereBefore_AndHoweverLongWindowsTakes(MenuPackageState before, bool isBusy)
    {
        // Arrange
        var system = ArrangedScenes.Live().WithOwnPackage();
        if (before is MenuPackageState.NotRegistered)
            _package.Remove();
        (_package.State, _package.IsBusy) = (before, isBusy);

        // Act
        var said = new ArrangedMenu(system.Registry).PlaceOfOwnFirst;
        var register = () => PackageOf(system).Register();

        // Assert
        if (isBusy)
            register.Should().Throw<PackagesBusyException>();
        else
            register.Should().NotThrow();
        said.Should().Be(ArrangedPlace.MainMenu);
        system.ReadCatalog().Arrangement!.OwnCommands.Should().Be(new OwnCommandsPlace(ArrangedScenes.OwnFamily, ArrangedPlace.MainMenu, IsChosen: true));
        _log.Only.Kind.Should().Be(ChangeKind.PutIntoMainMenu);
    }

    /// <summary>By that the history tells what will be from what is.</summary>
    [Fact]
    public void CommandsThatWindowsIsNotDoneWith_HaveTheirPlace_AndAreInNoneBeforeItIs()
    {
        // Arrange
        var system = ArrangedScenes.Live();
        _package.Remove();
        _package.IsBusy = true;

        // Act
        var register = () => PackageOf(system).Register();

        // Assert
        register.Should().Throw<PackagesBusyException>();
        _log.Only.Kind.Should().Be(ChangeKind.PutIntoMainMenu);
        system.ReadCatalog().Arrangement!.OwnCommands.Should().BeNull();
        system.WithOwnPackage().ReadCatalog().Arrangement!.OwnCommands!.Place.Should().Be(ArrangedPlace.MainMenu);
    }

    [Theory]
    [InlineData(MenuPackageState.NotRegistered)]
    [InlineData(MenuPackageState.Stale)]
    public void PackageThatWindowsRefuses_LeavesNothingBehind(MenuPackageState before)
    {
        // Arrange
        var system = ArrangedScenes.Live();
        var registry = system.Registry.Snapshot;
        if (before is MenuPackageState.NotRegistered)
            _package.Remove();
        (_package.State, _package.IsStuck) = (before, true);

        // Act
        var register = () => PackageOf(system).Register();

        // Assert
        register.Should().Throw<IOException>().And.Should().NotBeOfType<PackagesBusyException>();
        system.Registry.Snapshot.Should().Be(registry);
        _log.Count.Should().Be(0);
    }

    [Theory]
    [InlineData("where the user wants them", 0, 0)]
    [InlineData("a text, which keeps the menu from opening", "0", 1)]
    public void ValueThatIsThere_IsKept_WhenItIsOne(string what, object before, int expected)
    {
        // Arrange
        var system = ArrangedScenes.Live();
        system.Registry.Add(Own, ("Enabled", before));
        _package.Remove();

        // Act
        PackageOf(system).Register();

        // Assert
        system.ValueOf(Own).Should().Be(RegistryValue.OfNumber(expected), what);
    }

    [Theory]
    [InlineData(MenuPackageState.Outdated, false)]
    [InlineData(MenuPackageState.Outdated, true)]
    [InlineData(MenuPackageState.Stale, false)]
    public void PackageThatIsRenewed_LeavesItsCommandsWhereTheyAre_WithAHint(MenuPackageState before, bool isBusy)
    {
        // Arrange
        var system = ArrangedScenes.Live().WithOwnPackage();
        (_package.State, _package.IsBusy) = (before, isBusy);

        // Act
        var renew = () => PackageOf(system).Renew();

        // Assert
        if (isBusy)
            renew.Should().Throw<PackagesBusyException>();
        else
            renew.Should().NotThrow();
        _log.Count.Should().Be(0, "nothing is changed behind the back of the user");
        system.ReadCatalog().Arrangement!.OwnCommands.Should().Be(new OwnCommandsPlace(ArrangedScenes.OwnFamily, ArrangedPlace.Submenu, IsChosen: false));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(null)]
    public void PackageOfAnotherSigner_TakesThePlaceOfTheOneBefore(int? chosen)
    {
        // Arrange
        const string signed = "WinContextMenuEditor_0123456789abc";
        var system = ArrangedScenes.Live();
        if (chosen is { } value)
            system.Registry.Add(Own, ("Enabled", value));
        _package.Family = signed;

        // Act
        PackageOf(system).Renew();

        // Assert
        system.ValueOf(Own).Should().BeNull();
        system.ValueOf(Own.Replace(ArrangedScenes.OwnFamily, signed, StringComparison.Ordinal)).Should().Be(NumberOf(chosen));
        _log.Count.Should().Be(chosen is null ? 0 : 1);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(null, false)]
    [InlineData(0, true)]
    [InlineData(null, true)]
    public void PackageOfAnotherSigner_ThatWindowsIsNotDoneWith_HasItsPlace_AndTheOneBeforeKeepsIts(int? chosen, bool isAsked)
    {
        // Arrange
        const string signed = "WinContextMenuEditor_0123456789abc";
        var system = ArrangedScenes.Live();
        if (chosen is { } value)
            system.Registry.Add(Own, ("Enabled", value));
        (_package.Family, _package.IsBusy) = (signed, true);

        // Act
        Action register = isAsked ? PackageOf(system).Register : PackageOf(system).Renew;

        // Assert
        register.Should().Throw<PackagesBusyException>();
        system.ValueOf(Own).Should().Be(NumberOf(chosen), "it may still be in the menu");
        system.ValueOf(Own.Replace(ArrangedScenes.OwnFamily, signed, StringComparison.Ordinal)).Should().Be(NumberOf(chosen ?? (isAsked ? 1 : null)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PackageThatIsTakenOut_LeavesNothingBehind_AndNothingOfOthers(bool hasOther)
    {
        // Arrange
        var system = ArrangedScenes.Installed();
        if (hasOther)
            system.Registry.Add(OfOther, ("Enabled", 1));
        var before = system.Registry.Snapshot;
        _package.Remove();
        PackageOf(system).Register();

        // Act
        PackageOf(system).Remove();

        // Assert
        system.Registry.Snapshot.Should().Be(before);
        _package.State.Should().Be(MenuPackageState.NotRegistered);
    }

    /// <summary>Nobody asks for it again once Windows is done.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlaceOfAPackageThatIsTakenOut_IsForgotten_WhenWindowsMayStillDoIt_ButNotWhenItRefuses(bool refuses)
    {
        // Arrange
        var system = ArrangedScenes.Live();
        system.Registry.Add(Own, ("Enabled", 1));
        (_package.IsStuck, _package.IsBusy) = (refuses, !refuses);

        // Act
        var remove = () => PackageOf(system).Remove();

        // Assert
        remove.Should().Throw<IOException>();
        system.ValueOf(Own).Should().Be(refuses ? RegistryValue.OfNumber(1) : null);
    }

    [Fact]
    public void WhereWindowsProtectsTheSwitches_ThePackageComesAndGoesAlone()
    {
        // Arrange
        var system = ArrangedScenes.Live();
        system.Registry.Add(Own, ("Enabled", 1));
        system.Protect();
        var before = system.Registry.Snapshot;

        // Act
        PackageOf(system).Remove();
        PackageOf(system).Register();

        // Assert
        system.Registry.Snapshot.Should().Be(before);
        (_log.Count, _package.State).Should().Be((0, MenuPackageState.Registered));
    }

    [Fact]
    public void PackageIsLetIn_ThoughItsPlaceCannotBeWritten()
    {
        // Arrange
        var system = ArrangedScenes.Live();
        _package.Remove();
        _log.IsBroken = true;

        // Act
        PackageOf(system).Register();

        // Assert
        _package.State.Should().Be(MenuPackageState.Registered);
        system.ValueOf(Own).Should().BeNull("a change without a record could not be undone");
    }

    [Fact]
    public void ProcessWithMoreRights_LeavesTheHistoryOfTheUserAlone()
    {
        // Arrange
        var system = ArrangedScenes.Live();
        system.Registry.Add(Own, ("Enabled", 1));

        // Act
        new OwnMenuPackage(_package, system.Registry, RunnerOf(system), isRaised: true).Remove();

        // Assert
        (_log.Count, _package.State).Should().Be((0, MenuPackageState.NotRegistered));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemovingWhatTheAppMade_TakesThePlaceAway_AlsoThatOfAPackageThatIsGone(bool isProtected)
    {
        // Arrange
        var system = ArrangedScenes.Installed();
        system.Registry.Add(OfOther, ("Enabled", 1));
        var before = system.Registry.Snapshot;
        _package.Remove();
        PackageOf(system).Register();
        system.Registry.Add($@"{ArrangedScenes.User}\extensions\WinContextMenuEditor_0123456789abc", ("Enabled", 0));
        _package.Remove(); // in the settings of Windows
        if (isProtected)
            system.Protect();
        var data = new OwnData(system.Reader, system.Registry, system.Files, RunnerOf(system), _log, new FakeSeenMenus { Kept = new SeenMenus(default, [], []) }, new FakeSettings(), new FakeAppIcons(), PackageOf(system), new FakeWatchIcon());

        // Act
        var plan = data.Plan(ofAllUsers: true);
        data.Remove(plan);

        // Assert
        plan.Writes.Any(write => write.Place == Own).Should().Be(!isProtected, "the user sees all that goes");
        _log.Count.Should().Be(0);
        if (isProtected)
            system.ValueOf(Own).Should().NotBeNull("Windows takes it from nobody");
        else
            system.Registry.Snapshot.Should().Be(before);
    }

    private static RegistryValue? NumberOf(int? number) => number is { } value ? RegistryValue.OfNumber(value) : null;

    private OwnMenuPackage PackageOf(FakeSystem system) => new(_package, system.Registry, RunnerOf(system));

    private ChangeRunner RunnerOf(FakeSystem system) => new(system.Registry, system.Files, new ChangeWriter(system.Registry, system.Files), new ChangeWriter(system.Registry), _log, TimeProvider.System);
}
