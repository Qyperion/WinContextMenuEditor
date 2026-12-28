using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Browsing;

public class ItemLinksTests
{
    [Theory]
    [InlineData("EPP", "Windows", "EPP%20Windows%20context%20menu")]
    [InlineData("Git & Bash", "Git", "Git%20%26%20Bash%20context%20menu")]
    [InlineData("C# #1", null, "C%23%20%231%20context%20menu")]
    public void Search_NamesTheAppOnce_AndEscapesTheRest(string name, string? app, string expected)
    {
        // Act
        var link = ItemLinks.SearchFor(TestItems.Verb(name, app: app));

        // Assert
        link.AbsoluteUri.Should().EndWith("?q=" + expected);
    }

    [Fact]
    public void Package_HasAStorePage_OnlyWhenItCameFromThere()
    {
        // Act
        var links = new[] { true, false }.Select(isFromStore => ItemLinks.StorePageOf(TestItems.Packaged("Tool", isFromStore: isFromStore).Package)?.AbsoluteUri);

        // Assert
        links.Should().Equal("ms-windows-store://pdp/?PFN=Vendor.Tool_abc", null);
    }

    [Fact]
    public void Settings_AreThoseOfTheApp()
    {
        // Act
        var link = ItemLinks.SettingsOf(TestItems.Packaged("Tool").Package);

        // Assert
        link.AbsoluteUri.Should().Be("ms-settings:appsfeatures-app?Vendor.Tool_abc");
    }
}
