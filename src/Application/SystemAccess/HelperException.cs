namespace WinContextMenuEditor.Application.SystemAccess;

public enum HelperFailure
{
    /// <summary>The user answered no to the question for administrator rights.</summary>
    Declined,

    /// <summary>The helper was started, but the account has no administrator rights.</summary>
    NoRights,

    /// <summary>The helper does not write to such a key.</summary>
    Refused,

    /// <summary>The helper did not start, or ended before it was asked anything.</summary>
    Unavailable,

    /// <summary>The writes are more than the helper takes at once, so it was not asked.</summary>
    TooMuch,
}

/// <summary>The helper that writes for all users did nothing.</summary>
public sealed class HelperException(HelperFailure failure, Exception? innerException = null) : IOException(failure.ToString(), innerException)
{
    public HelperFailure Failure { get; } = failure;
}
