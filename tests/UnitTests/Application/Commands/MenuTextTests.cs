using AwesomeAssertions;

using System.Globalization;

using WinContextMenuEditor.Application.Commands;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Commands;

public class MenuTextTests
{
    [Theory]
    [InlineData("&Open", "&Open", "Open")]
    [InlineData("Copy & paste", "Copy && paste", "Copy & paste")]
    [InlineData("R&&D &x", "R&&D &x", "R&D x")]
    [InlineData("Tools &", "Tools &&", "Tools &")]
    [InlineData("&&& &", "&&&& &&", "&& &")]
    [InlineData("Preset (&1)", "Preset (&1)", "Preset (1)")]
    [InlineData(" Відкрити\tтут ", "Відкрити тут", "Відкрити тут")]
    public void Ampersand_MarksALetter_OrIsShown(string typed, string stored, string shown)
    {
        // Act
        var value = MenuText.ToStore(typed);

        // Assert
        value.Should().Be(stored);
        MenuText.ToStore(value).Should().Be(stored, "what is stored is shown to the user, and stored again");
        MenuText.Shown(value).Should().Be(shown);
    }

    [Theory]
    [InlineData("My &tool", "My &tool (copy)")]
    [InlineData("72x", null)]
    [InlineData("73x", null)]
    [InlineData("79x", null)]
    [InlineData("65x &", null)]
    [InlineData("70x😀 a", null)]
    public void NameWithMoreAroundIt_StillFitsIntoTheMenu(string text, string? expected)
    {
        // Arrange
        var name = text.IndexOf('x', StringComparison.Ordinal) is > 0 and var end && int.TryParse(text[..end], CultureInfo.InvariantCulture, out var letters) ? new string('x', letters) + text[(end + 1)..] : text;

        // Act
        var made = MenuText.Fitting(name, start => $"{start} (copy)");

        // Assert
        MenuText.ToStore(made).Length.Should().BeLessThanOrEqualTo(MenuText.Longest).And.BeGreaterThan(expected is null ? MenuText.Longest - 5 : 0);
        made.Should().EndWith(" (copy)").And.NotMatchRegex("[\uD800-\uDBFF] ", "half of a letter is none");
        if (expected is not null)
            made.Should().Be(expected);
    }
}
