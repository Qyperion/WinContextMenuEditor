using AwesomeAssertions;

using System.Collections.ObjectModel;
using System.Collections.Specialized;

using WinContextMenuEditor.Desktop;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Desktop;

public class ShownLinesTests
{
    [Theory]
    [InlineData("", "", false, "")]
    [InlineData("a b", "a b", false, "")]
    [InlineData("a b", "b", false, "-a")]
    [InlineData("a b", "", false, "-a -b")]
    [InlineData("", "a b", true, "+a +b")]
    [InlineData("a c", "a b c", true, "+b")]
    [InlineData("a b", "a c", true, "-b +c")]
    [InlineData("a b", "b a", false, "+b -b")]
    public void OnlyWhatHasChanged_IsMadeAnew(string before, string now, bool hasNew, string expected)
    {
        // Arrange
        var shown = new ObservableCollection<string>(LinesOf(before));
        List<string> steps = [];
        shown.CollectionChanged += (_, e) => steps.Add(e.Action is NotifyCollectionChangedAction.Add ? $"+{e.NewItems![0]}" : $"-{e.OldItems![0]}");

        // Act
        var told = shown.Renew(LinesOf(now));

        // Assert
        shown.Should().Equal(LinesOf(now));
        told.Should().Be(hasNew);
        steps.Should().Equal(LinesOf(expected), "the keyboard would be thrown out of a line that is made anew");
    }

    private static string[] LinesOf(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
}
