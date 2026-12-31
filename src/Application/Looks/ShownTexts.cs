using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Looks;

/// <summary>A line that an extension or a command shows in a menu.</summary>
/// <param name="Question">What was asked when it showed that.</param>
/// <param name="Path">Its text, after those of the submenus it is in.</param>
public sealed record FoundLine(LookQuestion Question, IReadOnlyList<string> Path);

/// <summary>What the lines of the menus say, as far as the extensions and commands behind them were asked. An extension is often registered by a name that nobody has ever read.</summary>
public sealed class ShownTexts
{
    public static readonly ShownTexts None = new([]);

    private readonly ILookup<Guid, FoundLine> _lines;

    public ShownTexts(IEnumerable<KeyValuePair<LookQuestion, Look>> known) =>
        _lines = known.SelectMany(asked => LinesIn(asked.Value.Answer?.Lines ?? [], []).Select(path => new FoundLine(asked.Key, path))).ToLookup(line => line.Question.ClassId);

    /// <returns>The first line that has the words which the item itself has not; null when there is none.</returns>
    public FoundLine? Find(SearchQuery query, MenuItem item)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(item);

        return item.ClassOfCode is { } classId ? _lines[classId].FirstOrDefault(line => line.Question.IsAbout(item) && query.Matches(item, line.Path)) : null;
    }

    /// <summary>True when a line has all of the words, but none of the items is behind it: it may be one of a single type of files, and these are not among them.</summary>
    public bool HasLineOfNone(SearchQuery query, IEnumerable<MenuItem> items)
    {
        ArgumentNullException.ThrowIfNull(query);

        return _lines.SelectMany(lines => lines).Where(line => query.Matches([.. line.Path])).ToList() is [_, ..] found && !items.Any(item => found.Exists(line => line.Question.IsAbout(item)));
    }

    /// <summary>What draws itself has no text, but the entries of a submenu may have one all the same.</summary>
    private static IEnumerable<IReadOnlyList<string>> LinesIn(IReadOnlyList<LookedLine> lines, IReadOnlyList<string> submenus)
    {
        foreach (var line in lines.Where(line => !line.IsSeparator))
        {
            IReadOnlyList<string> path = line.Text.Length > 0 ? [.. submenus, line.Text] : submenus;
            if (line.Text.Length > 0)
                yield return path;
            foreach (var entry in LinesIn(line.Entries, path))
                yield return entry;
        }
    }
}
