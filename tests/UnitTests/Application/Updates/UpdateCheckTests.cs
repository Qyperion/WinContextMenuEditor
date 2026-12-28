using AwesomeAssertions;

using WinContextMenuEditor.Application.Updates;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Updates;

public class UpdateCheckTests
{
    [Theory]
    [InlineData("v1.2.4", UpdateState.Newer, "1.2.4")]
    [InlineData("v2.0", UpdateState.Newer, "2.0.0")]
    [InlineData("v1.10.0", UpdateState.Newer, "1.10.0")]
    [InlineData("v1.2.3", UpdateState.Current, "1.2.3")]
    [InlineData("v1.2.3.9", UpdateState.Current, "1.2.3")]
    [InlineData("v1.2.2", UpdateState.Current, "1.2.2")]
    public async Task Release_IsComparedWithTheOwnVersion(string tag, UpdateState state, string version)
    {
        // Act
        var answer = await Ask(() => Task.FromResult<string?>(tag));

        // Assert
        answer.State.Should().Be(state);
        answer.Version.Should().Be(Version.Parse(version));
        answer.Page.Should().Be($"https://github.com/Qyperion/WinContextMenuEditor/releases/tag/{tag}");
    }

    [Theory]
    [InlineData("")]
    [InlineData("v")]
    [InlineData("1.2.4")]
    [InlineData("nightly")]
    [InlineData("v9.0.0-beta")]
    [InlineData("v9")]
    [InlineData("v 9.0")]
    [InlineData("v9.0/../../../../somebody/else")]
    [InlineData("v99999999999.0")]
    public async Task TagThatIsNoVersion_LeadsNowhere(string tag)
    {
        // Act
        var answer = await Ask(() => Task.FromResult<string?>(tag));

        // Assert
        answer.Should().Be(new UpdateAnswer(UpdateState.Unknown));
    }

    [Fact]
    public async Task NoRelease_IsSaid()
    {
        // Act
        var answer = await Ask(() => Task.FromResult<string?>(null));

        // Assert
        answer.Should().Be(new UpdateAnswer(UpdateState.NoRelease));
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(TaskCanceledException))]
    public async Task NoAnswer_IsNoError(Type failure)
    {
        // Act
        var answer = await Ask(() => Task.FromException<string?>((Exception)Activator.CreateInstance(failure)!));

        // Assert
        answer.Should().Be(new UpdateAnswer(UpdateState.Unknown));
    }

    private static Task<UpdateAnswer> Ask(Func<Task<string?>> answer) => new UpdateCheck(new FakeReleases(answer), new Version(1, 2, 3, 0)).AskAsync();

    private sealed class FakeReleases(Func<Task<string?>> answer) : IReleases
    {
        public Task<string?> FindLatestAsync(CancellationToken cancellation) => answer();
    }
}
