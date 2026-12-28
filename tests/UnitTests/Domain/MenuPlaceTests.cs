using AwesomeAssertions;

using WinContextMenuEditor.Domain;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Domain;

public class MenuPlaceTests
{
    [Fact]
    public void Place_IsTheSame_InWhateverCaseAPackageWritesIt()
    {
        // Act
        var place = new MenuPlace(@"directory\background");

        // Assert
        place.Should().Be(MenuPlace.DirectoryBackground);
        place.GetHashCode().Should().Be(MenuPlace.DirectoryBackground.GetHashCode());
    }
}
