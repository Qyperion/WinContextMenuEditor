namespace WinContextMenuEditor.Application.News;

/// <summary>What was in the menus when the app last looked, and what has come since that the user has not looked at yet.</summary>
/// <param name="Time">When that look began.</param>
public sealed record SeenMenus(DateTimeOffset Time, IReadOnlyList<SeenItem> Items, IReadOnlyList<NewsEntry> News);

/// <param name="Id">See <see cref="NewsIds"/>.</param>
/// <param name="Name">See <see cref="Domain.MenuItem.RegisteredName"/>.</param>
/// <param name="App">Null when nobody knows whose it is.</param>
/// <param name="GoneSince">Null as long as it is there. A program that is updated may take its items away and put them back.</param>
public sealed record SeenItem(string Id, string Name, string? App, bool IsOff, DateTimeOffset? GoneSince = null)
{
    /// <summary>For one that is off: whether this app did that, which it only does for the user. Null when an older version has kept it, and for one
    /// that is on.</summary>
    public bool? IsOffByUser { get; init; }

    /// <summary>When it was found turned on by something else than this app, within the last day; null for never.</summary>
    public IReadOnlyList<DateTimeOffset>? TurnedOn { get; init; }

    /// <summary>When it was last like this, if the last look has seen it otherwise and tells of it later.</summary>
    public DateTimeOffset? SeenAt { get; init; }
}

public enum NewsKind
{
    /// <summary>It was not there before.</summary>
    Added,

    /// <summary>It was turned off, and something else than this app has turned it on.</summary>
    TurnedOn,
}

/// <summary>Something new in the menus.</summary>
/// <param name="Id">See <see cref="NewsIds"/>.</param>
/// <param name="Name">See <see cref="Domain.MenuItem.RegisteredName"/>.</param>
/// <param name="Since">When the app had looked before: it came later than that.</param>
/// <param name="Found">When it was first seen.</param>
/// <param name="IsTold">True once the user was told, whether they have looked at it or not.</param>
public sealed record NewsEntry(string Id, NewsKind Kind, string Name, string? App, DateTimeOffset Since, DateTimeOffset Found, bool IsTold = false)
{
    /// <summary>See <see cref="Domain.MenuItem.KnownAs"/>.</summary>
    public string? KnownAs { get; init; }

    /// <summary>True for one that was turned on again after the user had turned it off in this app, and that they have not turned on since.</summary>
    public bool WasOffByUser { get; init; }

    /// <summary>True when they had turned it off for all users then, and not for themselves alone.</summary>
    public bool WasOffForAll { get; init; }

    /// <summary>True for one that was turned on again because its program has registered it again. Otherwise somebody has only turned it on, which is what
    /// other editors of the menus do: that may well have been the user. Or it is under another name now, and may be another item than the one they had turned
    /// off.</summary>
    public bool IsRegisteredAnew { get; init; }

    /// <summary>How many times something else has turned it on within a day, this time included.</summary>
    public int TimesInADay { get; init; }
}

/// <summary>Keeps what the app has seen of the menus. Several copies of the app may be open at the same time.</summary>
public interface ISeenMenus
{
    /// <returns>Null when nothing was kept yet, or what was kept cannot be read.</returns>
    SeenMenus? Read();

    /// <summary>Hands over what is kept, null for nothing, and keeps what comes back; null leaves it as it is. No other copy of the app
    /// gets in between.</summary>
    /// <exception cref="IOException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    void Change(Func<SeenMenus?, SeenMenus?> change);

    /// <summary>Forgets it, and leaves nothing of it behind.</summary>
    /// <exception cref="IOException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    void Clear();
}
