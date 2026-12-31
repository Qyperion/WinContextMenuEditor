using AwesomeAssertions;

using WinContextMenuEditor.Application.Settings;
using WinContextMenuEditor.Infrastructure.Windows;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public sealed class SettingsFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"WinContextMenuEditor.Tests.{Guid.NewGuid():N}");

    private string FilePath => Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Settings_AreTheSame_AfterTheAppStartsAgain()
    {
        // Arrange
        var settings = new UserSettings { Theme = AppTheme.Dark, Language = "uk-UA", IsCompact = true, HidesTurnedOff = true, TurnsOffNewItems = true, TurnsOffAgain = true, NotRenewedIn = "1.2.0.0", HasToldOfLostClassic = true };

        // Act
        new SettingsFile(FilePath).Save(new UserSettings());
        new SettingsFile(FilePath).Save(settings);

        // Assert
        new SettingsFile(FilePath).Load().Should().Be(settings);
        Directory.GetFiles(_folder).Should().Equal(FilePath);
    }

    [Fact]
    public void PlaceOfTheWindow_LiesBesideTheSettings_AndBothGoTogether()
    {
        // Arrange
        var (settings, place) = (new UserSettings { Theme = AppTheme.Dark }, new WindowPlace(-7, 20, 1200, 980, IsMaximized: true));
        var file = new SettingsFile(FilePath);
        file.Save(settings);

        // Act
        file.SavePlace(new WindowPlace(1, 2, 3, 4, IsMaximized: false));
        file.SavePlace(place);

        // Assert
        (file.Load(), file.LoadPlace()).Should().Be((settings, place));
        Directory.GetFiles(_folder).Select(Path.GetFileName).Should().BeEquivalentTo("settings.json", "window.json");

        file.Clear();
        Directory.Exists(_folder).Should().BeFalse();
        (file.Load(), file.LoadPlace()).Should().Be((new UserSettings(), null));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{ \"Left\": 10, \"Top\": 20, \"Width\": 800 }")]
    [InlineData("{ \"Left\": 10, \"Top\": 20, \"Width\": 1e99, \"Height\": 5, \"IsMaximized\": false }")]
    public void PlaceThatCannotBeRead_IsNone(string content)
    {
        // Arrange
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "window.json"), content);

        // Act & Assert
        new SettingsFile(FilePath).LoadPlace().Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{ \"Theme\": \"Purple\" }")]
    [InlineData("null")]
    public void FileThatTellsNothing_GivesTheDefaults(string? content)
    {
        // Arrange
        if (content is not null)
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(FilePath, content);
        }

        // Act
        var settings = new SettingsFile(FilePath).Load();

        // Assert
        settings.Should().Be(new UserSettings());
    }
}
