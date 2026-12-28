using AwesomeAssertions;

using System.Drawing;

using WinContextMenuEditor.Application.Settings;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Settings;

public class WindowPlaceTests
{
    private static readonly Size Smallest = new(480, 400);

    // The taskbar is at the bottom.
    private static readonly Screen Main = new(new Rectangle(0, 0, 1920, 1040), 1);
    private static readonly Screen Second = new(new Rectangle(1920, -200, 2560, 1400), 1.5);

    [Theory]
    [InlineData(100, 50, 1200, 900, "100 50 1200 900")]
    [InlineData(-7, 0, 974, 1047, "-7 0 974 1047")] // snapped to the left half
    [InlineData(-300, -40, 1200, 900, "-8 0 1200 900")] // a part of it was beyond the edge
    [InlineData(1700, 900, 1200, 900, "1908 -138 1800 1350")] // most of it was on the other screen
    [InlineData(2000, 0, 1000, 800, "2000 0 1500 1200")] // the same size on a screen of another scale
    [InlineData(100, 100, 1700, 3000, "100 0 1700 1048")]
    [InlineData(100, 100, 3000, 3000, "1908 -200 2584 1412")]
    [InlineData(100, 100, 10, 10, "100 100 480 400")]
    [InlineData(5000, 5000, 1200, 900, "360 70 1200 900")] // its screen is gone
    [InlineData(-5000, 100, 1200, 900, "360 70 1200 900")]
    [InlineData(int.MinValue, int.MaxValue, int.MaxValue, int.MinValue, "720 320 480 400", true)] // no window was ever there
    [InlineData(int.MinValue, 0, int.MaxValue, int.MaxValue, "-8 0 1936 1048", true)]
    public void Window_IsWhereItWas_AsFarAsAScreenIsThere(int left, int top, int width, int height, string expected, bool isDamaged = false)
    {
        // Act
        var bounds = new WindowPlace(left, top, width, height, IsMaximized: false).On([Main, Second], Smallest);

        // Assert
        var found = $"{bounds.Left} {bounds.Top} {bounds.Width} {bounds.Height}";
        if (!isDamaged)
            found.Should().Be(expected);
        new[] { Main, Second }.Should().Contain(screen => Rectangle.Inflate(screen.Room, 12, 12).Contains(bounds));
        bounds.Top.Should().BeGreaterThanOrEqualTo(-200, "the window is moved by its top");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(1.75)]
    [InlineData(2.25)]
    public void Window_DoesNotGrowOrShrink_WhileItIsOpenedAndClosedAgain(double scale)
    {
        // Arrange
        Screen[] screens = [new(new Rectangle(0, 0, 3840, 2100), scale)];
        var once = WindowPlace.Of(new Rectangle(101, 57, 1201, 903), scale, isMaximized: true).On(screens, Smallest);

        // Act
        var bounds = once;
        for (var i = 0; i < 20; i++)
            bounds = WindowPlace.Of(bounds, scale, isMaximized: true).On(screens, Smallest);

        // Assert
        bounds.Should().Be(once);
        Math.Abs(once.Width - 1201).Should().BeLessThanOrEqualTo(2);
    }

    [Fact]
    public void ScreenThatIsSmallerThanTheWindowMayBe_IsFilled()
    {
        // Act
        var bounds = new WindowPlace(10, 10, 1200, 900, IsMaximized: false).On([new(new Rectangle(0, 40, 800, 560), 2)], Smallest);

        // Assert
        bounds.Should().Be(new Rectangle(-16, 40, 832, 576));
    }
}
