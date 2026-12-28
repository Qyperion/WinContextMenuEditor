using System.Net;
using System.Text.Json;

using WinContextMenuEditor.Application.Updates;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Infrastructure.Windows.Updates;

/// <summary>Asks GitHub for the newest release of this app. The request says nothing of the user, of the computer or of the version
/// that asks.</summary>
/// <param name="handler">Takes the request to its address.</param>
public sealed class GitHubReleases(HttpMessageHandler handler) : IReleases
{
    private const int LongestAnswer = 1024 * 1024;

    public async Task<string?> FindLatestAsync(CancellationToken cancellation)
    {
        using var client = new HttpClient(handler, disposeHandler: false) { MaxResponseContentBufferSize = LongestAnswer };
        using var request = new HttpRequestMessage(HttpMethod.Get, OwnRepository.LatestRelease);

        // GitHub answers nobody without a name.
        request.Headers.UserAgent.ParseAdd(OwnPackage.Name);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        request.Headers.Add("X-GitHub-Api-Version", "2026-03-10");
        try
        {
            using var response = await client.SendAsync(request, cancellation).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.NotFound)
                return null;

            response.EnsureSuccessStatusCode();
            using var answer = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(cancellation).ConfigureAwait(false));
            return answer.RootElement is { ValueKind: JsonValueKind.Object } release && release.TryGetProperty("tag_name", out var tag) && tag is { ValueKind: JsonValueKind.String }
                ? tag.GetString()
                : throw new InvalidDataException();
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or InvalidDataException)
        {
            throw new IOException(exception.Message, exception);
        }
    }
}
