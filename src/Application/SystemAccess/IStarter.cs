using WinContextMenuEditor.Application.ModernMenu;

namespace WinContextMenuEditor.Application.SystemAccess;

/// <summary>What became of programs that were started.</summary>
/// <param name="IsRefused">True when the user, or whoever decides for them, did not let Windows start it as administrator.</param>
/// <param name="ExitCode">That of the last one, when it ended soon; null while it runs, and when Windows does not tell which process it was.</param>
public sealed record StartOutcome(bool IsRefused, int? ExitCode);

public interface IStarter
{
    /// <summary>Starts them one after another, as the menu does. The first that does not start is the last.</summary>
    /// <param name="window">The window that a question of Windows belongs to.</param>
    /// <param name="patience">How long to wait for the end of the last one.</param>
    /// <exception cref="IOException">Windows did not start one of them. Why is within the exception.</exception>
    Task<StartOutcome> StartAsync(IReadOnlyList<Launch> launches, nint window, TimeSpan patience);
}
