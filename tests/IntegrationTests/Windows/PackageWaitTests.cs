using AwesomeAssertions;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Infrastructure.Windows;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>Windows was seen to take a package out and never to tell. Whoever waits for it alone waits for ever.</summary>
public class PackageWaitTests
{
    private const string Done = "done";

    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Look = TimeSpan.FromMilliseconds(5);

    private readonly TaskCompletionSource<string> _windows = new();

    [Fact]
    public void WhatWindowsTells_Counts()
    {
        // Arrange
        _windows.SetResult(Done);

        // Act
        var result = new PackageWait(toTell: Long, toFinish: Long, Look).For(_windows.Task, isDone: () => throw new InvalidOperationException("nobody has to look"));

        // Assert
        result.Should().Be(Done);
    }

    [Fact]
    public void WhatFailed_Fails()
    {
        // Arrange
        _windows.SetException(new FileNotFoundException());

        // Act
        var wait = () => new PackageWait(toTell: Long, toFinish: Long, Look).For(_windows.Task, isDone: () => false);

        // Assert
        wait.Should().Throw<FileNotFoundException>();
    }

    [Fact]
    public void WhatIsDoneAlready_IsNotWaitedForForEver()
    {
        // Arrange
        var looks = 0;

        // Act
        var result = new PackageWait(toTell: Short, toFinish: Long, Look).For(_windows.Task, isDone: () => ++looks > 3);

        // Assert
        result.Should().BeNull();
        looks.Should().Be(4, "what is done stays done");
    }

    [Fact]
    public async Task WhatIsToldALittleLater_IsStillHeard()
    {
        // Arrange
        var waiting = Task.Run(() => new PackageWait(toTell: Long, toFinish: Long, Look).For(_windows.Task, isDone: () => true), TestContext.Current.CancellationToken);

        // Act
        await Task.Delay(Short, TestContext.Current.CancellationToken);
        _windows.SetResult(Done);

        // Assert
        (await waiting).Should().Be(Done);
    }

    [Fact]
    public void WhatNeverComesToAnEnd_IsGivenUp()
    {
        // Act
        var wait = () => new PackageWait(toTell: Short, toFinish: Short, Look).For(_windows.Task, isDone: () => false);

        // Assert
        wait.Should().Throw<PackagesBusyException>();
    }
}
