using System.Globalization;

using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.News;

/// <summary>Says what is new in the menus in the words of the user.</summary>
internal static class NewsWording
{
    private const int DaysWithNames = 7;

    /// <summary>What all of the entries have in common in one line, without the time.</summary>
    public static string TitleOf(IReadOnlyList<NewsEntry> news)
    {
        var apps = AppsOf(news);
        var isOne = news is [_];
        if (news.All(entry => entry.Kind is NewsKind.TurnedOn))
            return isOne ? UiText.ItemOnAgain(NameOf(news[0])) : UiText.ItemsOnAgain(news.Count);
        if (news.Any(entry => entry.Kind is NewsKind.TurnedOn))
            return UiText.ItemsNewOrOnAgain(news.Count);
        if (apps.Count == 0)
            return isOne ? UiText.NewItem(NameOf(news[0])) : UiText.NewItems(news.Count);

        return apps switch
        {
            [var app] when isOne => UiText.AppAddedItem(app, NameOf(news[0])),
            [var app] => UiText.AppAddedItems(app, news.Count),
            [var app, var other] => UiText.TwoAppsAddedItems(app, other, news.Count),
            [var app, .. var others] => UiText.AppsAddedItems(app, others.Count(), news.Count),
            _ => throw new ArgumentException(message: null, nameof(news)),
        };
    }

    /// <summary>The same with the time the app had looked before.</summary>
    public static string TitleSince(IReadOnlyList<NewsEntry> news, DateTimeOffset now) => UiText.NewsSince(TitleOf(news), DayOf(news.Min(entry => entry.Since), now));

    /// <summary>The names of the items; of a single one, whose name is in the title, where it is.</summary>
    public static string TextOf(IReadOnlyList<NewsEntry> news, IReadOnlyDictionary<string, MenuItem> items)
    {
        if (news is [var only])
        {
            return items.GetValueOrDefault(only.Id) is not { } item ? ""
                : string.Join(" · ", new[] { Wording.MenuOf(item), item is FileItem ? "" : Wording.SubjectOf(item) }.Where(text => text.Length > 0));
        }

        return NamesOf(news);
    }

    /// <summary>What a notification says.</summary>
    /// <param name="off">Those of the news that were turned off before the user was asked.</param>
    /// <param name="leftOn">Those of <see cref="NewsDecision.LeftOn"/>.</param>
    public static (string Title, string Text) Of(IReadOnlyList<NewsEntry> news, IReadOnlyList<NewsEntry> off, IReadOnlyList<NewsEntry> leftOn, IReadOnlyDictionary<string, MenuItem> items)
    {
        var (title, text) = off.Count == 0 ? (TitleOf(news), TextOf(news, items))
            : off.Count < news.Count ? (TitleOf(news), UiText.SomeTurnedOff(TextOf(news, items), NamesOf(off)))
            : off.Any(entry => entry.Kind is NewsKind.Added) ? (UiText.NewsTurnedOff(TitleOf(news)), TextOf(news, items))
            : off is [var only] ? (UiText.ItemOffAgainForUser(NameOf(only)), Lines(UiText.OtherTurnedItOn, TextOf(news, items)))
            : (UiText.ItemsOffAgainForUser(off.Count), UiText.OtherTurnedThemOn(NamesOf(off)));
        return (title, Lines([text, .. ReasonsOf(news, leftOn)]));

        static string Lines(params string[] lines) => string.Join(Environment.NewLine, lines.Where(line => line.Length > 0));
    }

    /// <summary>Why something is left on that the user wishes to be turned off again.</summary>
    private static IEnumerable<string> ReasonsOf(IReadOnlyList<NewsEntry> news, IReadOnlyList<NewsEntry> leftOn)
    {
        List<NewsEntry> coming = [.. leftOn.Where(MenuNews.KeepsComingBack)], others = [.. leftOn.Where(entry => !MenuNews.KeepsComingBack(entry))];
        var isOne = news is [_];
        if (coming.Count > 0)
            yield return isOne ? UiText.ItComesBack(coming[0].TimesInADay) : UiText.TheyComeBack(NamesOf(coming));
        if (others.Count > 0)
            yield return isOne ? UiText.ItMayBeYou : UiText.TheyMayBeYou(NamesOf(others));
    }

    public static string NameOf(NewsEntry entry) => PlainNames.Of(entry.KnownAs, entry.Name);

    public static string NamesOf(IReadOnlyList<NewsEntry> news) => Wording.NamesOf(news.Select(NameOf));

    /// <summary>What the line of an item says of when it came.</summary>
    public static string Of(NewsEntry entry, DateTimeOffset now) =>
        entry.Kind is NewsKind.Added ? UiText.FirstSeen(TimeOf(entry.Found, now))
        : MenuNews.KeepsComingBack(entry) ? UiText.OnAgainOften(entry.TimesInADay, TimeOf(entry.Found, now))
        : UiText.OnAgainSince(TimeOf(entry.Found, now));

    /// <returns>Nothing when there is something among the news that nobody can say who put there: a file may be the user's own.</returns>
    private static List<string> AppsOf(IReadOnlyList<NewsEntry> news) => news.Any(entry => entry.App is null || MenuNews.IsFile(entry))
        ? []
        : [.. news.Select(entry => entry.App!).Distinct(StringComparer.CurrentCultureIgnoreCase)];

    private static string DayOf(DateTimeOffset time, DateTimeOffset now)
    {
        var (then, today) = (time.ToLocalTime(), now.ToLocalTime().Date);
        return (today - then.Date).Days switch
        {
            <= 0 => then.ToString("t", CultureInfo.CurrentCulture),
            1 => UiText.Yesterday,
            < DaysWithNames => WeekdayOf(then),
            _ => then.ToString("d", CultureInfo.CurrentCulture),
        };
    }

    private static string TimeOf(DateTimeOffset time, DateTimeOffset now)
    {
        var (then, today) = (time.ToLocalTime(), now.ToLocalTime().Date);
        return (today - then.Date).Days switch
        {
            <= 0 => then.ToString("t", CultureInfo.CurrentCulture),
            1 => UiText.DayAndTime(UiText.Yesterday, then.ToString("t", CultureInfo.CurrentCulture)),
            < DaysWithNames => UiText.DayAndTime(WeekdayOf(then), then.ToString("t", CultureInfo.CurrentCulture)),
            _ => then.ToString("g", CultureInfo.CurrentCulture),
        };
    }

    /// <summary>In the language of the texts around it, which is not always the user's.</summary>
    private static string WeekdayOf(DateTimeOffset day) => day.ToString("dddd", CultureInfo.GetCultureInfo(UiText.Language));
}
