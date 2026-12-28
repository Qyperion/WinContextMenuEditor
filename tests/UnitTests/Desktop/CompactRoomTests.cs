using AwesomeAssertions;

using WinContextMenuEditor.Desktop.Items;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Desktop;

public class CompactRoomTests
{
    private const double Switch = 40;
    private const double Sign = 26;

    [Theory]
    [InlineData(370)] // in the narrowest window
    [InlineData(860)]
    public void SecondColumn_BeginsAtTheSamePlace_WhicheverSignsALineHas(double width)
    {
        // Act
        var names = new[] { Switch, Switch + Sign, Switch + Sign + Sign }.Select(end => CompactRoom.For(width, end).Name);

        // Assert
        names.Distinct().Should().ContainSingle();
    }

    [Theory]
    [InlineData(370, 40, 179, 127)]
    [InlineData(370, 179, 179, 0)]
    [InlineData(370, 259, 99, 0)] // both signs and a long word for the slowest
    [InlineData(100, 120, 0, 0)]
    public void WhatStandsAtTheEnd_TakesItsRoomFromTheText_AndThenFromTheName(double width, double end, double name, double text)
    {
        // Act & Assert
        CompactRoom.For(width, end).Should().Be(new CompactRoom(name, text));
    }
}
