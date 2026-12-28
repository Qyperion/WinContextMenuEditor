namespace WinContextMenuEditor.Application.News;

/// <summary>What was new since the window opened. What the user has looked at stays in the list until the window closes.</summary>
public sealed class NewsList
{
    private readonly HashSet<string> _looked = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<NewsEntry> Entries { get; private set; } = [];

    /// <summary>How many the user has not looked at.</summary>
    public int Count => Entries.Count(entry => !_looked.Contains(entry.Id));

    /// <summary>Takes everything that is kept as news now. What is not among it any more and was not looked at here, the user has dealt with elsewhere, as in
    /// a notification.</summary>
    /// <returns>False when nothing has changed.</returns>
    public bool Take(IEnumerable<NewsEntry> kept)
    {
        List<NewsEntry> found = [.. kept.DistinctBy(entry => entry.Id, StringComparer.OrdinalIgnoreCase)];
        _looked.ExceptWith(found.Where(entry => !Entries.Any(known => IsSame(known, entry))).Select(entry => entry.Id));
        return Set([
            .. Entries.Select(entry => found.Find(other => IsSame(other, entry)) ?? entry).Where(entry => _looked.Contains(entry.Id) || found.Contains(entry)),
            .. found.Where(entry => !Entries.Any(known => IsSame(known, entry))),
        ]);
    }

    /// <summary>Takes over what has become of entries that are in the list.</summary>
    /// <returns>False when nothing has changed.</returns>
    public bool Renew(IEnumerable<NewsEntry> entries)
    {
        var renewed = entries.ToList();
        return Set([.. Entries.Select(entry => renewed.Find(other => IsSame(other, entry)) ?? entry)]);
    }

    /// <summary>The user looks at the list.</summary>
    /// <returns>What they had not looked at before.</returns>
    public IReadOnlyList<NewsEntry> Look() => [.. Entries.Where(entry => _looked.Add(entry.Id))];

    /// <summary>True when both are of the same time that the item came.</summary>
    private static bool IsSame(NewsEntry one, NewsEntry other) => one.Found == other.Found && string.Equals(one.Id, other.Id, StringComparison.OrdinalIgnoreCase);

    private bool Set(IReadOnlyList<NewsEntry> entries)
    {
        if (entries.SequenceEqual(Entries))
            return false;

        Entries = entries;
        return true;
    }
}
