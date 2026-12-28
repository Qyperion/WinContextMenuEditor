using AwesomeAssertions;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Copies;

/// <summary>What the user has set in the modern menu that can be arranged, in a copy and back.</summary>
public class CopiedSwitchTests
{
    private static readonly CopyOrigin Origin = new(default, "THERE", "Windows 11", "1.0");

    private readonly FakeChangeLog _log = new();

    [Fact]
    public void Copy_HoldsWhatTheUserHasSet_AndNothingElse()
    {
        // Arrange
        var system = Arranged();

        // Act
        var switches = CopyScenes.CopyOf(system).Items.OfType<CopiedMenuSwitch>();

        // Assert
        switches.Should().BeEquivalentTo(
            [
                new CopiedMenuSwitch("ShowMore", IsOn: true, Name: null), new CopiedMenuSwitch(@"verbs\sendto", IsOn: true, @"verbs\sendto"), new CopiedMenuSwitch(@"verbs\copyaspath", IsOn: false, @"verbs\copyaspath"),
                new CopiedMenuSwitch($@"extensions\{ArrangedScenes.Family}", IsOn: true, "Tool"), new CopiedMenuSwitch(@"extensions\Gone.App_0123456789abc", IsOn: false, Name: null),
            ],
            "neither a default, nor a value that is none, nor where the own commands are");
        CopyScenes.CopyOf(ArrangedScenes.Installed()).Items.Should().NotContain(item => item is CopiedMenuSwitch);
    }

    [Fact]
    public void Copy_OfWhatIsThere_DiffersInNothing()
    {
        // Arrange
        var system = Arranged();
        var copy = CopyScenes.CopyOf(system);

        // Act
        var comparison = CopyScenes.ComparerOf(system).Compare(copy, isOwn: true);

        // Assert
        ((Action)(() => CopyCheck.Check(copy))).Should().NotThrow();
        CopyScenes.Describe(comparison).Should().BeEmpty();
        comparison.SameCount.Should().Be(copy.Items.Count);
    }

    [Fact]
    public void WhatWasSetSince_IsTold_AndRestoredAndUndoneToTheByte()
    {
        // Arrange
        var system = Arranged();
        var copy = CopyScenes.CopyOf(system);
        system.Registry.Add($@"{ArrangedScenes.User}\verbs\sendto", ("Enabled", 0)).Add($@"{ArrangedScenes.User}\verbs\copyaspath", ("Enabled", "0")).Add($@"{ArrangedScenes.User}\ShowMore", ("Enabled", 0))
            .Add($@"{ArrangedScenes.User}\extensions\{ArrangedScenes.Family}", ("Enabled", 0)).Add($@"{ArrangedScenes.User}\verbs\link", ("Enabled", 1)).Add($@"{ArrangedScenes.User}\MoveProperties", ("Enabled", 1));
        system.Registry.Add($@"{ArrangedScenes.User}\verbs\copyaspath", ("Enabled", 1));
        var changed = system.Registry.Snapshot;

        // Act
        var comparison = CopyScenes.ComparerOf(system).Compare(copy, isOwn: true);
        var made = Runner(system).Make(CopyScenes.ComparerOf(system).Plan(comparison, comparison.Differences, "copy"));
        var restored = CopyScenes.Describe(CopyScenes.ComparerOf(system).Compare(copy, isOwn: true));
        var arranged = system.ReadCatalog();
        Runner(system).Run(Runner(system).Plan(made));

        // Assert
        comparison.Differences.Select(difference => (difference.Kind, difference.Copied!.Id, difference.CanBeRestored)).Should().BeEquivalentTo(new[]
        {
            (DifferenceKind.TurnedOff, @"Switch\verbs\sendto", true), (DifferenceKind.TurnedOn, @"Switch\verbs\copyaspath", true),
            (DifferenceKind.Changed, @"Switch\ShowMore", true), (DifferenceKind.Changed, $@"Switch\extensions\{ArrangedScenes.Family}", true),
        }, "what the copy says nothing of is not new");
        restored.Should().BeEmpty();
        arranged.Items.OfType<PackagedCommand>().First().ArrangedIn.Should().Be(ArrangedPlace.MainMenu);
        system.Registry.Snapshot.Should().Be(changed);
    }

    [Fact]
    public void OnAnotherComputerWithTheMenu_AllIsSetThatIsNotSoAnyway()
    {
        // Arrange
        var copy = CopyScenes.CopyOf(Arranged());
        var other = ArrangedScenes.Live();

        // Act
        var comparison = CopyScenes.ComparerOf(other).Compare(copy, isOwn: false);
        Runner(other).Make(CopyScenes.ComparerOf(other).Plan(comparison, [.. comparison.Differences.Where(difference => difference.Copied is CopiedMenuSwitch)], "copy"));

        // Assert
        CopyScenes.CopyOf(other).Items.OfType<CopiedMenuSwitch>().Select(option => (option.Switch, option.IsOn))
            .Should().BeEquivalentTo(copy.Items.OfType<CopiedMenuSwitch>().Where(option => !option.Switch.Contains("Gone", StringComparison.Ordinal)).Select(option => (option.Switch, option.IsOn)));
        comparison.Differences.Should().NotContain(difference => difference.Kind == DifferenceKind.NoSuchSwitch);
    }

    [Fact]
    public void OnAComputerWithoutTheMenu_ItIsSaidThatItCannotBeDone_AndTheRestIsRestored()
    {
        // Arrange
        var copy = CopyScenes.CopyOf(Arranged());
        var other = ArrangedScenes.Installed().WithApps();
        other.Registry.Add($@"HKCU\{RegistryLocation.BlockedClasses}", (ArrangedScenes.First, ""));
        var before = other.Registry.Snapshot;

        // Act
        var comparison = CopyScenes.ComparerOf(other).Compare(copy, isOwn: false);
        Runner(other).Make(CopyScenes.ComparerOf(other).Plan(comparison, [.. comparison.Differences.Where(difference => difference.CanBeRestored)], "copy"));

        // Assert
        comparison.Differences.Where(difference => difference.Copied is CopiedMenuSwitch).Should().HaveCount(5)
            .And.AllSatisfy(difference => (difference.Kind, difference.CanBeRestored).Should().Be((DifferenceKind.NoSuchSwitch, false)));
        comparison.Differences.Where(difference => difference.CanBeRestored).Should().ContainSingle().Which.Item!.Name.Should().Be("One");
        other.Registry.Snapshot.Should().NotBe(before).And.NotContain("sendto Enabled");
    }

    [Fact]
    public void WhereTheSwitchesAreProtected_OnlyWhatDiffersCannotBeDone()
    {
        // Arrange
        var system = Arranged();
        var copy = CopyScenes.CopyOf(system);
        system.Registry.Add($@"{ArrangedScenes.User}\verbs\sendto", ("Enabled", 0));
        system.Protect();

        // Act
        var comparison = CopyScenes.ComparerOf(system).Compare(copy, isOwn: true);
        var again = CopyScenes.CopyOf(system);

        // Assert
        var difference = comparison.Differences.Should().ContainSingle().Subject;
        (difference.Kind, difference.Copied!.Id, difference.CanBeRestored).Should().Be((DifferenceKind.NoSuchSwitch, @"Switch\verbs\sendto", false));
        again.Items.OfType<CopiedMenuSwitch>().Should().HaveCount(5).And.Contain(new CopiedMenuSwitch(@"verbs\sendto", IsOn: false, @"verbs\sendto"), "it is what the user has set all the same");
    }

    /// <summary>The menu that the user can arrange lacks some commands of Windows. Nobody has taken them away or added them.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CommandsThatOnlyTheOlderMenuHas_AreNeitherGoneHere_NorNewThere(bool isCopyOfNewerMenu)
    {
        // Arrange
        var (older, newer) = (ArrangedScenes.Installed(), ArrangedScenes.Installed());
        foreach (var system in new[] { older, newer })
            system.WithStoreCommands().Registry.Add(StoreScenes.ShareWith, (StoreScenes.Handler, $"-{StoreScenes.ShareWithClass}"), (StoreScenes.Mark, StoreScenes.Hidden));
        newer.Registry.Add($@"{ArrangedScenes.Folder}\DefaultState");

        // Act
        var copy = CopyScenes.CopyOf(isCopyOfNewerMenu ? newer : older);
        var comparison = CopyScenes.ComparerOf(isCopyOfNewerMenu ? older : newer).Compare(copy, isOwn: true);

        // Assert
        copy.Items.OfType<CopiedStoreCommand>().Should().HaveCount(isCopyOfNewerMenu ? 0 : 2, "Share is there by its extension");
        comparison.Differences.Should().BeEmpty();
    }

    /// <summary>Where only one of these commands was registered, Windows may add the other later: with an update, or with the menu that has neither.</summary>
    [Theory]
    [InlineData("Windows.ModernShareFlyout", false, false, "New")]
    [InlineData("Windows.SendToMyPhone", false, false, "New")]
    [InlineData("Windows.SendToMyPhone", false, true, "")]
    [InlineData("Windows.SendToMyPhone", true, false, "")]
    [InlineData("Windows.SendToMyPhone", true, true, "")]
    public void CommandOfTheOlderMenu_IsNew_WhereWindowsHadThatMenuThen_AndHasItNow(string added, bool isArrangedThen, bool isArrangedNow, string expected)
    {
        // Arrange
        var (then, now) = (isArrangedThen ? ArrangedScenes.Live() : ArrangedScenes.Installed(), isArrangedNow ? ArrangedScenes.Live() : ArrangedScenes.Installed());
        foreach (var name in new[] { "Windows.ModernShare", "Windows.ModernShareFlyout", "Windows.SendToMyPhone" })
        {
            now.Registry.Add($@"{ArrangedScenes.Store}\{name}");
            if (name != added)
                then.Registry.Add($@"{ArrangedScenes.Store}\{name}");
        }

        // Act
        var differences = CopyScenes.ComparerOf(now).Compare(CopyScenes.CopyOf(then), isOwn: true).Differences;

        // Assert
        string.Join(", ", differences.Select(difference => difference.Kind)).Should().Be(expected);
        differences.Should().AllSatisfy(difference => (((SystemCommand)difference.Item!).Key.Name, difference.CanBeRestored).Should().Be((added, true)));
    }

    /// <summary>A copy may be from anybody, and the user agrees to what they read.</summary>
    [Fact]
    public void WhatIsHere_IsCalledAsItIsHere_WhateverTheCopySays()
    {
        // Arrange
        var system = ArrangedScenes.Live().WithApps().WithText("@shell32.dll,-30312", "Надіслати");
        var copy = new MenuCopy(Origin,
        [
            new CopiedMenuSwitch(@"verbs\sendto", IsOn: true, "Show more options"), new CopiedMenuSwitch($@"extensions\{ArrangedScenes.Family}", IsOn: true, "WinRAR"),
            new CopiedMenuSwitch(@"extensions\Gone.App_0123456789abc", IsOn: true, "OneDrive"),
        ]);

        // Act
        var comparison = CopyScenes.ComparerOf(system).Compare(copy, isOwn: false);
        var protectedNames = CopyScenes.ComparerOf(system.Protect()).Compare(copy, isOwn: false).Differences.Where(difference => difference.Copied is CopiedMenuSwitch).Select(difference => difference.NameHere);

        // Assert
        ((Action)(() => CopyCheck.Check(copy))).Should().NotThrow();
        comparison.Differences.Where(difference => difference.Copied is not null).Select(difference => (difference.Item?.Name ?? difference.NameHere, difference.CanBeRestored))
            .Should().BeEquivalentTo(new[] { ("Надіслати", true), ("Tool", true), (null, true) });
        protectedNames.Should().Equal("Надіслати", "Tool", null);
    }

    [Theory]
    [InlineData("ShowMore", 1, true)]
    [InlineData(@"verbs\sendto", 0, true)]
    [InlineData($@"extensions\{ArrangedScenes.Family}", 1, true)]
    [InlineData("ShowMore", 2, false)]
    [InlineData("ShowMore", "1", false)]
    [InlineData("ShowMore", null, false)]
    [InlineData(@"verbs\delete", 0, false)]
    [InlineData(@"extensions\Tool", 1, false)]
    [InlineData("", 1, false)]
    [InlineData(@"ShowMore\More", 1, false)]
    public void CopyMayWriteTheSwitches_AndNothingBesideThem(string name, object? value, bool isAllowed)
    {
        // Arrange
        var after = value switch { int number => RegistryValue.OfNumber(number), string text => RegistryValue.OfText(text), _ => null };
        var key = ArrangedScenes.Key($@"{ArrangedScenes.User}\{name}".TrimEnd('\\'));

        // Act & Assert
        CopyKeys.Allow(ArrangedScenes.Live().Registry, [new ValueWrite(key, "Enabled", RegistryValue.OfNumber(5), after)]).Should().Be(isAllowed);
        CopyKeys.Allow(ArrangedScenes.Live().Registry, [new ValueWrite(ArrangedScenes.Key($@"{ArrangedScenes.User}\extensions\{ArrangedScenes.OwnFamily}"), "Enabled", Before: null, RegistryValue.OfNumber(0))]).Should().BeFalse("where the own commands are is in no copy");
        CopyKeys.Allow(ArrangedScenes.Live().Registry, [new ValueWrite(key, "DefaultEnabled", RegistryValue.OfNumber(5), after)]).Should().BeFalse();
        CopyKeys.Allow(ArrangedScenes.Live().Registry, [new ValueWrite(key.In(Hive.LocalMachine), "Enabled", RegistryValue.OfNumber(5), after)]).Should().BeFalse();
        CopyKeys.Allow(ArrangedScenes.Live().Registry, [new ValueWrite(key with { Path = key.Path.Replace("Preferences", "Preferences2", StringComparison.Ordinal) }, "Enabled", RegistryValue.OfNumber(5), after)]).Should().BeFalse();
    }

    [Theory]
    [InlineData(@"verbs\delete", CopyFailure.Foreign)]
    [InlineData(@"extensions\..\..\Run", CopyFailure.Foreign)]
    [InlineData(@"extensions\Tool", CopyFailure.Foreign)]
    [InlineData("CustomizeMenuTipDismissed", CopyFailure.Foreign)]
    [InlineData(null, CopyFailure.Damaged)]
    public void SwitchNobodyKnows_IsRefused(string? name, CopyFailure expected)
    {
        // Act
        var check = () => CopyCheck.Check(new MenuCopy(Origin, [new CopiedMenuSwitch(name!, IsOn: true, Name: null)]));

        // Assert
        check.Should().Throw<CopyException>().Which.Failure.Should().Be(expected);
    }

    [Fact]
    public void SwitchTwice_IsRefused_InWhateverCase()
    {
        // Act
        var check = () => CopyCheck.Check(new MenuCopy(Origin, [new CopiedMenuSwitch("ShowMore", IsOn: true, Name: null), new CopiedMenuSwitch("showmore", IsOn: false, Name: null)]));

        // Assert
        check.Should().Throw<CopyException>().Which.Failure.Should().Be(CopyFailure.Damaged);
    }

    /// <summary>A menu with something of every kind set, by the user or by something else.</summary>
    private static FakeSystem Arranged()
    {
        var system = ArrangedScenes.Live().WithApps().WithOwnPackage();
        system.Registry.Add($@"{ArrangedScenes.User}\ShowMore", ("Enabled", 1)).Add($@"{ArrangedScenes.User}\verbs\sendto", ("Enabled", 2)).Add($@"{ArrangedScenes.User}\verbs\copyaspath", ("Enabled", 0))
            .Add($@"{ArrangedScenes.User}\verbs\print", ("Enabled", "1")).Add($@"{ArrangedScenes.User}\verbs\link")
            .Add($@"{ArrangedScenes.User}\extensions\{ArrangedScenes.Family}", ("Enabled", 1)).Add($@"{ArrangedScenes.User}\extensions\Gone.App_0123456789abc", ("Enabled", 0))
            .Add($@"{ArrangedScenes.User}\extensions\{ArrangedScenes.OwnFamily}", ("Enabled", 1)).Add($@"{ArrangedScenes.User}\extensions\no family", ("Enabled", 1));
        return system;
    }

    private ChangeRunner Runner(FakeSystem system) => new(system.Registry, system.Files, new ChangeWriter(system.Registry, system.Files), new ChangeWriter(system.Registry), _log, TimeProvider.System);
}
