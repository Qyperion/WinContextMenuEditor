using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Browsing;

public class PickedItemsTests
{
    [Fact]
    public void WhatCanBeDone_IsWhatCanBeDoneToOneOfThem()
    {
        // Arrange
        var (on, off, packaged) = (TestItems.Verb("On"), TestItems.Verb("Off", isOff: true), TestItems.Packaged("Packaged", places: MenuPlace.AllFiles));

        // Act
        var picked = new[] { new PickedItems([]), new PickedItems([on]), new PickedItems([off]), new PickedItems([packaged]), new PickedItems([on, off, packaged]) };

        // Assert
        picked.Select(items => (items.CanBeTurnedOff, items.CanBeTurnedOffForAll, items.CanBeTurnedOn, items.CanBeDeleted)).Should().Equal(
            (false, false, false, false), (true, true, false, true), (false, false, true, true), (true, true, false, false), (true, true, true, true));
    }

    [Fact]
    public void LockedItem_CannotBePicked()
    {
        // Assert
        PickedItems.Allows(TestItems.Verb("Tool")).Should().BeTrue();
        PickedItems.Allows(TestItems.Verb("open") with { Lock = ItemLock.OpensFiles }).Should().BeFalse();
        PickedItems.Allows(TestItems.Verb("runas") with { Lock = ItemLock.RunsPrograms }).Should().BeTrue("the user may turn it off for themselves");
        PickedItems.Allows(TestItems.Verb("runas", isOff: true) with { Lock = ItemLock.RunsPrograms }).Should().BeFalse("that is so for all users, and stays so");
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("---", "")]
    [InlineData("+++", "0+3")]
    [InlineData("-++-+--+", "1+2 4+1 7+1")]
    [InlineData("+-+", "0+1 2+1")]
    public void LinesBesideEachOther_AreOneRange(string lines, string expected)
    {
        // Act
        var ranges = PickedItems.RangesOf([.. lines.Select(line => line is '+')]);

        // Assert
        string.Join(' ', ranges.Select(range => $"{range.First}+{range.Count}")).Should().Be(expected);
    }
}
