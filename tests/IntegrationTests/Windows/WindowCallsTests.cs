using AwesomeAssertions;

using WinContextMenuEditor.Infrastructure.Windows.Watching;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>What the processes of the app tell each other. Each test has a desktop that nobody sees, and windows are found on one desktop only.</summary>
public sealed class WindowCallsTests
{
    private const string Name = "WinContextMenuEditor.Tests.Window";

    [Fact]
    public void Window_HearsWhatTheIconSays()
    {
        // Act
        var heard = OnHiddenDesktop.Run(() =>
        {
            List<WindowCall> calls = [];
            var nobody = WindowCalls.Tell(WindowCall.Show);
            using var window = WindowCalls.Open(WindowCall.Show)!;
            window.Listen(calls.Add);
            using var other = WindowCalls.Again();
            other.Listen(calls.Add);
            var somebody = WindowCalls.Tell(WindowCall.ShowNews);
            WindowCalls.Tell(WindowCall.MenusChanged);
            OnHiddenDesktop.TakeMessages();
            return $"{nobody} {somebody} {string.Join(' ', calls)}";
        });

        // Assert
        heard.Should().Be("False True ShowNews MenusChanged MenusChanged", "one window comes to the front, and all of them have a list");
    }

    [Fact]
    public void SecondStart_TellsTheWindowThatIsThere_AndOpensNone()
    {
        // Act
        var seen = OnHiddenDesktop.Run(() =>
        {
            List<WindowCall> calls = [];
            using var window = WindowCalls.Open(Name, WindowCall.Show)!;
            var early = WindowCalls.Open(Name, WindowCall.ShowNews);
            var before = calls.Count;

            // The window was only about to be made until now.
            window.Listen(calls.Add);
            var second = WindowCalls.Open(Name, WindowCall.Show);
            using var other = WindowCalls.Open($"{Name}.Other", WindowCall.Show);

            window.Dispose();
            using var next = WindowCalls.Open(Name, WindowCall.Show);
            return (before, IsFirst(early), IsFirst(second), IsFirst(other), IsFirst(next), string.Join(' ', calls));
        });

        // Assert
        seen.Should().Be((0, false, false, true, true, "ShowNews Show"));

        static bool IsFirst(WindowCalls? opened) => opened is not null;
    }

    [Fact]
    public void OfManyStartsAtOnce_OneHasTheWindow_AndHearsAllOthers()
    {
        // Act
        var heard = OnHiddenDesktop.RunAll(8, () =>
        {
            using var window = WindowCalls.Open(Name, WindowCall.Show);
            if (window is null)
                return 0;

            var calls = 0;
            window.Listen(_ => calls++);
            for (var end = DateTime.UtcNow.AddSeconds(10); calls < 7 && DateTime.UtcNow < end; Thread.Sleep(5))
                OnHiddenDesktop.TakeMessages();
            return calls;
        });

        // Assert
        heard.Order().Should().Equal(0, 0, 0, 0, 0, 0, 0, 7);
    }

    [Fact]
    public void Window_ThatDoesNotAnswer_DoesNotKeepTheUserFromAnother()
    {
        // Act
        var hasOpened = OnHiddenDesktop.Run(() =>
        {
            // A window of another kind has taken the name: it says nothing to what it is told.
            using var silent = new MessageWindow(Name, hearsAll: false, (_, _, _) => null);
            using var window = WindowCalls.Open(Name, WindowCall.Show);
            return window is not null;
        });

        // Assert
        hasOpened.Should().BeTrue();
    }

    [Theory]
    [InlineData("S-1-5-21-1", @"C:\Users\Name\AppData\Local\WinContextMenuEditor", true)]
    [InlineData("S-1-5-21-1", @"c:\users\name\appdata\local\wincontextmenueditor\", true)]
    [InlineData("S-1-5-21-2", @"C:\Users\Name\AppData\Local\WinContextMenuEditor", false)]
    [InlineData("S-1-5-21-1", @"D:\Check", false)]
    public void EachUserAndEachFolder_HasAWindowOfItsOwn(string user, string folder, bool isSame) =>
        (WindowCalls.NameFor(user, folder) == WindowCalls.NameFor("S-1-5-21-1", @"C:\Users\Name\AppData\Local\WinContextMenuEditor")).Should().Be(isSame);
}
