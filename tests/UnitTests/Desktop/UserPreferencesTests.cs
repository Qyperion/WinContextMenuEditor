using AwesomeAssertions;

using WinContextMenuEditor.Application.Settings;
using WinContextMenuEditor.Desktop;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Desktop;

public class UserPreferencesTests
{
    private readonly FakeSettings _store = new();
    private readonly List<Exception> _failures = [];

    [Fact]
    public void Change_KeepsWhatAnotherWindowHasSavedSince()
    {
        // Arrange
        _store.Save(new UserSettings { ChecksForUpdates = true });
        var (one, other) = (NewPreferences(), NewPreferences());

        // Act
        one.Change(settings => settings with { ChecksForUpdates = false });
        other.Change(settings => settings with { IsCompact = true });

        // Assert
        _store.Saved.Should().Be(new UserSettings { IsCompact = true });
        other.Current.Should().Be(_store.Saved);
    }

    [Fact]
    public void Change_ThatCannotBeSaved_HoldsForThisRun_AndIsSavedWithTheNext()
    {
        // Arrange
        var preferences = NewPreferences();
        _store.IsLocked = true;
        preferences.Change(settings => settings with { Theme = AppTheme.Dark });
        var before = preferences.Current;
        _store.IsLocked = false;

        // Act
        preferences.Change(settings => settings with { IsCompact = true });

        // Assert
        _failures.Should().ContainSingle();
        before.Should().Be(new UserSettings { Theme = AppTheme.Dark });
        preferences.Current.Should().Be(new UserSettings { Theme = AppTheme.Dark, IsCompact = true });
        _store.Saved.Should().Be(preferences.Current);
    }

    [Fact]
    public void PartThatCannotBeRenewed_IsToldOfOnce_InEachVersionOfTheApp()
    {
        // Act
        bool[] told = [NewPreferences().TellsNotRenewed("1.0.0.0"), NewPreferences().TellsNotRenewed("1.0.0.0"), NewPreferences().TellsNotRenewed("1.1.0.0")];

        // Assert
        told.Should().Equal(true, false, true);
    }

    [Fact]
    public void LostClassicMenu_IsToldOfOnce()
    {
        // Act
        bool[] told = [NewPreferences().TellsLostClassic(), NewPreferences().TellsLostClassic()];

        // Assert
        told.Should().Equal(true, false);
    }

    [Fact]
    public void PlaceOfTheWindow_IsKeptForTheNextStart_WithoutTheSettings()
    {
        // Arrange
        var place = new WindowPlace(10, 20, 800, 600, IsMaximized: true);
        var before = NewPreferences();

        // Act
        before.Leave(place);

        // Assert
        before.Place.Should().BeNull();
        NewPreferences().Place.Should().Be(place);
        _store.Saved.Should().BeNull();
    }

    [Fact]
    public void PlaceOfTheWindow_ThatCannotBeKept_KeepsNobody()
    {
        // Arrange
        _store.IsLocked = true;

        // Act and assert
        NewPreferences().Invoking(preferences => preferences.Leave(new WindowPlace(10, 20, 800, 600, IsMaximized: false))).Should().NotThrow();
        _failures.Should().BeEmpty("the window is closing");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlaceOfTheWindow_IsNotLeftBehind_OnceTheUserHasHadEverythingRemoved(bool hasChangedSince)
    {
        // Arrange
        var preferences = NewPreferences();
        _store.Clear();
        preferences.Reload();
        if (hasChangedSince)
            preferences.Change(settings => settings with { IsCompact = true });

        // Act
        preferences.Leave(new WindowPlace(10, 20, 800, 600, IsMaximized: false));

        // Assert
        (_store.Place is not null).Should().Be(hasChangedSince);
    }

    private UserPreferences NewPreferences() => new(_store, _failures.Add);
}
