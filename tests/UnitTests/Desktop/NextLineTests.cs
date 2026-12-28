using AwesomeAssertions;

using WinContextMenuEditor.Desktop.Items;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Desktop;

public class NextLineTests
{
    [Theory]
    [InlineData("a b c d", 1, "a b c d", 1)]
    [InlineData("a b c d", 1, "x a b c d", 2)]
    [InlineData("a b c d", 1, "a c d", 1)]
    [InlineData("a b c d", 1, "a d", 1)]
    [InlineData("a b c d", 3, "a b c", 2)]
    [InlineData("a b c d", 3, "a b", 1)]
    [InlineData("a b", 1, "x y", 0)]
    [InlineData("a", 0, "", -1)]
    public void Keyboard_StaysOnItsLine_OrGoesToTheOneThatHasComeIntoItsPlace(string before, int at, string now, int expected)
    {
        // Act & Assert
        IndexIn(now, before, at).Should().Be(expected);
    }

    [Theory]
    [InlineData("a b a c", 2, "a b a c", 2)]
    [InlineData("a b a c", 0, "a b a c", 0)]
    [InlineData("a b a c", 2, "b a c", 1)] // it is only in the other menu now
    public void ItemOfBothMenus_KeepsTheLineOfTheMenuTheUserIsIn(string before, int at, string now, int expected)
    {
        // Act & Assert
        IndexIn(now, before, at).Should().Be(expected);
    }

    [Fact]
    public void ItemWithAnotherId_IsStillTheSameLine()
    {
        // Act
        var line = NextLine.IndexIn(["a", "-b", "c"], ["a", "b", "c"], 1, "-b");

        // Assert
        line.Should().Be(1);
    }

    private static int IndexIn(string now, string before, int at)
    {
        var old = before.Split(' ');
        return NextLine.IndexIn(now.Split(' ', StringSplitOptions.RemoveEmptyEntries), old, at, old[at]);
    }
}
