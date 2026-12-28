using AwesomeAssertions;

using System.Runtime.InteropServices;

using WinContextMenuEditor.Elevation;
using WinContextMenuEditor.Infrastructure.Windows.Watching;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Elevation;

/// <summary>What an installer sends a program that holds the files of the app. That it closes one with such a window, and none at all when one of them has no window, was
/// tried with the Restart Manager of Windows itself, build 26100.</summary>
public sealed partial class EndRequestsTests
{
    private const uint AskToEnd = 0x0011; // WM_QUERYENDSESSION
    private const uint End = 0x0016; // WM_ENDSESSION
    private const nint ForAnInstaller = 1; // ENDSESSION_CLOSEAPP

    [Fact]
    public async Task Helper_SaysThatItMayEnd_AndEndsOnlyWhenItIsToldTo()
    {
        // Arrange
        var ended = new TaskCompletionSource();
        EndRequests.Listen(() => ended.TrySetResult());
        var window = await FoundAsync();

        // Act
        var answer = SendMessageW(window, AskToEnd, 0, ForAnInstaller);
        SendMessageW(window, End, 0, ForAnInstaller);
        var isEndedTooEarly = ended.Task.IsCompleted;
        SendMessageW(window, End, 1, ForAnInstaller);

        // Assert
        answer.Should().Be(1);
        isEndedTooEarly.Should().BeFalse("another program did not want to end, so all of them go on");
        await ended.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    private static async Task<nint> FoundAsync()
    {
        for (var tries = 0; tries < 100; tries++)
        {
            if (MessageWindow.Find(EndRequests.WindowName, hearsAll: true).FirstOrDefault(window => MessageWindow.ProcessOf(window) == Environment.ProcessId) is not 0 and var found)
                return found;
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException();
    }

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint SendMessageW(nint window, uint message, nint first, nint second);
}
