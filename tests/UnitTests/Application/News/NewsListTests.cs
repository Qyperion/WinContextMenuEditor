using AwesomeAssertions;

using WinContextMenuEditor.Application.News;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.News;

public class NewsListTests
{
    private static readonly DateTimeOffset Morning = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);

    private readonly NewsList _list = new();

    [Fact]
    public void EntryTheUserHasLookedAt_StaysInTheList_ButIsNotCounted()
    {
        // Arrange
        _list.Take([Entry("Zip"), Entry("Tool")]);

        // Act
        var (before, looked, again) = (_list.Count, _list.Look(), _list.Look());
        var hasChanged = _list.Take([]);

        // Assert
        (before, _list.Count, hasChanged).Should().Be((2, 0, false));
        looked.Should().HaveCount(2);
        again.Should().BeEmpty();
        _list.Entries.Should().HaveCount(2, "nothing vanishes before the eyes of the user");
    }

    [Fact]
    public void EntryTheUserHasDealtWithInANotification_IsGone()
    {
        // Arrange
        _list.Take([Entry("Zip"), Entry("Tool")]);

        // Act
        var hasChanged = _list.Take([Entry("Tool")]);

        // Assert
        hasChanged.Should().BeTrue();
        _list.Entries.Select(entry => entry.Name).Should().Equal("Tool");
        _list.Count.Should().Be(1);
    }

    [Fact]
    public void ItemThatIsNewsOnceMore_IsToBeLookedAtAgain_AndListedOnce()
    {
        // Arrange
        _list.Take([Entry("Zip")]);
        _list.Look();

        // Act
        var hasChanged = _list.Take([Entry("zip") with { Found = Morning.AddHours(1) }]);

        // Assert
        hasChanged.Should().BeTrue();
        _list.Entries.Should().ContainSingle().Which.Found.Should().Be(Morning.AddHours(1));
        _list.Count.Should().Be(1);
    }

    [Fact]
    public void WhatHasBecomeOfAnEntry_IsTakenOver_AndOfOneThatHasComeSinceIsNot()
    {
        // Arrange
        _list.Take([Entry("Zip"), Entry("Tool")]);
        _list.Look();
        _list.Take([Entry("Tool") with { Found = Morning.AddHours(1) }]);

        // Act
        var hasChanged = _list.Renew([Entry("Zip") with { WasOffByUser = false }, Entry("Tool") with { WasOffByUser = false }]);
        var hasChangedAgain = _list.Renew(_list.Entries);

        // Assert
        (hasChanged, hasChangedAgain).Should().Be((true, false));
        _list.Entries.Select(entry => (entry.Name, entry.WasOffByUser)).Should().Equal(("Zip", false), ("Tool", true));
        _list.Count.Should().Be(1, "only what has come since was not looked at");
    }

    private static NewsEntry Entry(string name) => new($@"SendTo\{name}", NewsKind.TurnedOn, name, App: null, Morning.AddDays(-1), Morning) { WasOffByUser = true };
}
