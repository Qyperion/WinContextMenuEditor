using System.Diagnostics.CodeAnalysis;

using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Updates;

public enum UpdateState
{
    /// <summary>There is no newer version.</summary>
    Current,
    Newer,

    /// <summary>Nothing was released yet.</summary>
    NoRelease,

    /// <summary>Nobody could tell.</summary>
    Unknown,
}

/// <param name="Version">The version that was released last; null when there is none, or nobody could tell.</param>
/// <param name="Page">The page of that release.</param>
public sealed record UpdateAnswer(UpdateState State, Version? Version = null, Uri? Page = null);

/// <summary>Finds out whether there is a newer version. It downloads none: the user gets the page of the release.</summary>
/// <param name="own">The version that is running.</param>
public sealed class UpdateCheck(IReleases releases, Version own)
{
    private static readonly TimeSpan TimeToAnswer = TimeSpan.FromSeconds(15);

    public Version Own { get; } = Short(own);

    public async Task<UpdateAnswer> AskAsync()
    {
        using var timeout = new CancellationTokenSource(TimeToAnswer);
        string? tag;
        try
        {
            tag = await releases.FindLatestAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException)
        {
            return new UpdateAnswer(UpdateState.Unknown);
        }

        return tag is null ? new UpdateAnswer(UpdateState.NoRelease)
            : !TryParse(tag, out var version) ? new UpdateAnswer(UpdateState.Unknown)
            : new UpdateAnswer(version > Own ? UpdateState.Newer : UpdateState.Current, version, OwnRepository.PageOf(tag));
    }

    /// <summary>Releases have tags such as <c>v1.2.3</c>.</summary>
    private static bool TryParse(string tag, [NotNullWhen(true)] out Version? version)
    {
        version = tag is ['v', .. var numbers] && numbers.All(letter => letter is '.' || char.IsAsciiDigit(letter)) && Version.TryParse(numbers, out var parsed) ? Short(parsed) : null;
        return version is not null;
    }

    /// <summary>What is missing in a version counts as less than nothing, so two that read the same could differ.</summary>
    private static Version Short(Version version) => new(version.Major, version.Minor, Math.Max(version.Build, 0));
}
