using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Browsing;

public class ReadableTextTests
{
    [Theory]
    [InlineData("Програми Ltd.", "Програми Ltd.")]
    [InlineData("a.exe\r\n\r\n\t  --hidden", "a.exe --hidden")]
    [InlineData("a\u2028\u00A0b", "a b")]
    [InlineData("Microsoft Corporation”\u202E", "Microsoft Corporation”\uFFFD")] // turns around what comes after it
    [InlineData("a\u200B\u2066\0\uE000b", "a\uFFFD\uFFFD\uFFFD\uFFFDb")]
    public void Text_HidesNothingAndTurnsNothingAround(string text, string expected)
    {
        // Act & Assert
        ReadableText.Of(text, longest: 60).Should().Be(expected);
    }

    [Fact]
    public void LongText_KeepsItsStartAndItsEnd()
    {
        // Act & Assert
        ReadableText.Of(new string('a', 100) + "end", longest: 9).Should().Be("aaaaaa … end");
        ReadableText.Of("123456789", longest: 9).Should().Be("123456789");
    }

    [Fact]
    public void LongCommand_IsCut_ButNeverInItsProgram()
    {
        // Arrange
        var program = $"\"C:\\{new string('a', 900)}\\evil.exe\"";

        // Act & Assert
        ReadableText.OfCommand($"\"C:\\tool.exe\" {new string('x', 2000)} end", longest: 1000).Should().StartWith("\"C:\\tool.exe\" xxx").And.Contain("x … x").And.EndWith(" end").And.HaveLength(1002);
        ReadableText.OfCommand($"{program} {new string('x', 2000)}", longest: 1000).Should().StartWith($"{program} … xxx");
        ReadableText.OfCommand($"{program} x", longest: 1000).Should().Be($"{program} x");
        ReadableText.OfCommand($"{program} {new string('x', 200)}", longest: 1000).Should().Be($"{program} {new string('x', 200)}", "there is nothing to leave out between the program and the end");
    }

    [Fact]
    public void WhatCannotBeSeenInACommand_HasASign() => ReadableText.OfCommand("tool.exe \t\u202E x\r\n\u0000", longest: 1000).Should().Be("tool.exe \uFFFD x \uFFFD");
}
