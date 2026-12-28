using AwesomeAssertions;

using WinContextMenuEditor.Application.Commands;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Commands;

public class EntryNamesTests
{
    [Theory]
    [InlineData("Open with Code", "Open-with-Code")]
    [InlineData(" (R&D) ", "R-D")]
    [InlineData("Відкрити у Code", "Code")]
    [InlineData("Відкрити", "Command")]
    [InlineData("runas", "runas")]
    public void Name_IsMadeOfLettersEveryProgramReads(string text, string name) => EntryNames.From(text, "Command").Should().Be(name);

    [Theory]
    [InlineData("020.c,010.a", 0, "005.c,010.a")]
    [InlineData("010.a,b,020.c", 1, "010.a,015.b,020.c")]
    [InlineData("010.a,020.c,b", 2, "010.a,020.c,030.b")]
    [InlineData("b", 0, "010.b")]
    [InlineData("020.b,010.a,030.c", 1, "020.b,025.a,030.c")]
    [InlineData("010.a,x,011.b", 1, "010.a,020.x,030.b")] // no number is left between the two
    [InlineData("990.a,x", 1, "010.a,020.x")]
    [InlineData("cmd,Code,b", 2, "010.cmd,020.Code,030.b")]
    [InlineData("020.x,a,010.x", 2, "011.x,021.a,031.x")] // 010.x is still taken when the first gets its name
    [InlineData("a,runas,b", 0, "010.a,runas,~030.b")]
    [InlineData("runas,010.a", 0, "runas,~020.a")]
    public void Arrange_GivesNamesInTheWantedOrder(string wanted, int moved, string expected)
    {
        // Act
        var names = EntryNames.Arrange(wanted.Split(','), moved);

        // Assert
        names.Should().Equal(expected.Split(',')).And.BeInAscendingOrder(EntryNames.Order);
    }

    [Fact]
    public void KeyThatMustKeepItsName_IsArrangedAround_ButNotTwoOfThem()
    {
        // Act & Assert
        EntryNames.CanArrange(["a", "RunAs", "b"]).Should().BeTrue();
        EntryNames.CanArrange(["runas", "runasuser"]).Should().BeFalse();
    }
}
