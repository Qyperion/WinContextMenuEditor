using AwesomeAssertions;

using WinContextMenuEditor.Desktop.Items;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Desktop;

public class HeaderRoomTests
{
    [Theory]
    [InlineData(1000, 100, false, true)]
    [InlineData(900, 100, false, true)]
    [InlineData(899, 100, false, false)] // the labels would take what is said of the page its room
    [InlineData(464, 100, false, false)]
    [InlineData(463, 100, true, false)]
    [InlineData(1000, 380, false, false)] // the labels would cut off the title
    [InlineData(1000, 800, true, true)]
    [InlineData(100, 380, true, false)]
    public void Buttons_LeaveTheTitleItsRoom(double width, double title, bool isBelow, bool hasLabels)
    {
        // Act & Assert
        HeaderRoom.For(width, title, withLabels: 700, withoutLabels: 264).Should().Be(new HeaderRoom(isBelow, hasLabels));
    }
}
