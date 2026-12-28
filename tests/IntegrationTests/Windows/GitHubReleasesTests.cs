using AwesomeAssertions;

using System.Net;
using System.Text;

using WinContextMenuEditor.Infrastructure.Windows.Updates;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>What is asked and how an answer is read. Nothing goes to the network.</summary>
public sealed class GitHubReleasesTests
{
    [Fact]
    public async Task Request_NamesTheAppAndNothingElse()
    {
        // Arrange
        using var gitHub = new FakeGitHub(HttpStatusCode.OK, """{"tag_name":"v1.2.3","html_url":"https://elsewhere.example"}""");

        // Act
        var tag = await new GitHubReleases(gitHub).FindLatestAsync(CancellationToken.None);

        // Assert
        tag.Should().Be("v1.2.3");
        gitHub.Asked.Should().Equal(
            "GET https://api.github.com/repos/Qyperion/WinContextMenuEditor/releases/latest",
            "Accept: application/vnd.github+json",
            "User-Agent: WinContextMenuEditor",
            "X-GitHub-Api-Version: 2026-03-10");
    }

    [Fact]
    public async Task NotFound_MeansThatNothingWasReleased()
    {
        // Arrange
        using var gitHub = new FakeGitHub(HttpStatusCode.NotFound, """{"message":"Not Found"}""");

        // Act
        var tag = await new GitHubReleases(gitHub).FindLatestAsync(CancellationToken.None);

        // Assert
        tag.Should().BeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "{}")]
    [InlineData(HttpStatusCode.TooManyRequests, "{}")]
    [InlineData(HttpStatusCode.InternalServerError, "")]
    [InlineData(HttpStatusCode.OK, "")]
    [InlineData(HttpStatusCode.OK, "<html>Sign in to the network</html>")]
    [InlineData(HttpStatusCode.OK, "[]")]
    [InlineData(HttpStatusCode.OK, "{}")]
    [InlineData(HttpStatusCode.OK, """{"tag_name":null}""")]
    [InlineData(HttpStatusCode.OK, """{"tag_name":7}""")]
    public async Task AnswerThatTellsNothing_IsAFailure(HttpStatusCode status, string body)
    {
        // Arrange
        using var gitHub = new FakeGitHub(status, body);

        // Act
        var ask = () => new GitHubReleases(gitHub).FindLatestAsync(CancellationToken.None);

        // Assert
        await ask.Should().ThrowAsync<IOException>();
    }

    [Fact]
    public async Task AnswerWithoutAnEnd_IsNotReadToIt()
    {
        // Arrange
        using var gitHub = new FakeGitHub(HttpStatusCode.OK, new string(' ', 2 * 1024 * 1024));

        // Act
        var ask = () => new GitHubReleases(gitHub).FindLatestAsync(CancellationToken.None);

        // Assert
        await ask.Should().ThrowAsync<IOException>();
    }

    [Fact]
    public async Task NoNetwork_IsAFailure()
    {
        // Arrange
        using var gitHub = new FakeGitHub(status: null, "");

        // Act
        var ask = () => new GitHubReleases(gitHub).FindLatestAsync(CancellationToken.None);

        // Assert
        await ask.Should().ThrowAsync<IOException>();
    }

    /// <param name="status">Null when nobody answers.</param>
    private sealed class FakeGitHub(HttpStatusCode? status, string body) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked.Add($"{request.Method} {request.RequestUri}");
            Asked.AddRange(request.Headers.OrderBy(header => header.Key, StringComparer.Ordinal).Select(header => $"{header.Key}: {string.Join(',', header.Value)}"));
            return status is { } code
                ? Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") })
                : Task.FromException<HttpResponseMessage>(new HttpRequestException("No such host is known."));
        }
    }
}
