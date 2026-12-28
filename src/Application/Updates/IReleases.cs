namespace WinContextMenuEditor.Application.Updates;

public interface IReleases
{
    /// <returns>The tag of the newest release, whatever it is called; null when there is no release yet.</returns>
    /// <exception cref="IOException">There was no answer, or none that tells it.</exception>
    /// <exception cref="OperationCanceledException"/>
    Task<string?> FindLatestAsync(CancellationToken cancellation);
}
