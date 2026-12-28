using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Browsing;

public class ClickTargetTests
{
    [Fact]
    public void EveryPlace_IsShownForATarget()
    {
        // Act
        var lost = MenuPlace.Common.Where(place => !Array.Exists(Enum.GetValues<ClickTarget>(), target => target.Shows(TestItems.Verb("Tool", place))));

        // Assert
        lost.Should().BeEmpty("an item on no page could only be found by a search");
    }

    [Theory]
    [InlineData("AllFilesystemObjects", ClickTarget.Files, ClickTarget.Folders)]
    [InlineData("Folder", ClickTarget.Folders, ClickTarget.Drives, ClickTarget.ThisPC, ClickTarget.RecycleBin, ClickTarget.Libraries)]
    [InlineData("Directory", ClickTarget.Folders)]
    [InlineData(@"Directory\Background", ClickTarget.FolderBackground, ClickTarget.Desktop)]
    [InlineData("Drive", ClickTarget.Drives)]
    [InlineData(".bmp", ClickTarget.Files)]
    public void Place_IsShownForEachTargetThatTakesItsItems(string place, params ClickTarget[] expected)
    {
        // Act
        var targets = Enum.GetValues<ClickTarget>().Where(target => target.Shows(TestItems.Packaged("Tool", places: new MenuPlace(place))));

        // Assert
        targets.Should().Equal(expected);
    }
}
