using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Clicked;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Looks;

/// <summary>How long a menu waits, in milliseconds.</summary>
/// <param name="Again">When everything is loaded already.</param>
/// <param name="First">When nothing is.</param>
public sealed record MenuWait(double Again, double First);

public sealed record SlowItem(MenuItem Item, double Time);

/// <summary>How long the extensions and commands of a single thing keep its menus waiting, one after another. What is turned off keeps nobody.</summary>
/// <param name="Modern">Null when it asks nobody.</param>
/// <param name="Classic">It asks the commands of the modern menu too. Null when it asks nobody.</param>
/// <param name="Slowest">The one that takes the longest each time; null when none of them takes long.</param>
/// <param name="SlowestFirst">The one that takes the longest the first time; null when none of them takes long.</param>
/// <param name="Failed">Those that crashed or did not answer. How long they take is not known, and not counted.</param>
/// <param name="Gone">What was not there to be asked about: the thing itself, and then nothing is counted, or what the shortcut leads to.</param>
/// <param name="WithTarget">The extension that asks all of the target itself, so that its time has theirs in it; null when there is none.</param>
public sealed record LookTotals(
    MenuWait? Modern, MenuWait? Classic, SlowItem? Slowest, SlowItem? SlowestFirst, IReadOnlyList<MenuItem> Failed, ClickedThing? Gone, MenuItem? WithTarget)
{
    /// <summary>In milliseconds. Below it nothing is worth the user's time.</summary>
    public const double Long = 20;

    /// <summary>The extension of Windows that puts the menu of the target into that of a shortcut. Seen to add what the commands and the extensions
    /// of the target add, whichever menu they are from, and to go by the name of a target that is gone.</summary>
    private static readonly Guid Shortcut = new("00021401-0000-0000-C000-000000000046");

    /// <summary>What there is to ask for the menu, each once, in its order.</summary>
    public static IReadOnlyList<(MenuItem Item, LookQuestion Question)> QuestionsOf(ClickedMenu menu)
    {
        ArgumentNullException.ThrowIfNull(menu);

        return
        [
            .. menu.Items.Concat(menu.OfTarget).Where(entry => entry.CoveredBy is null && IsAsked(entry.Item)).Select(entry => (entry.Item, Question: LookQuestion.For(entry.Item, menu)))
                .Where(found => found.Question is not null).Select(found => (found.Item, found.Question!)).DistinctBy(found => found.Item2),
        ];
    }

    /// <summary>False for what no menu waits for: it is off, or shown only with Shift.</summary>
    internal static bool IsAsked(MenuItem item) => item is { State: not MenuItemState.Disabled } and not ShellVerb { NeedsShift: true };

    /// <param name="known">The answer to a question; null while there is none.</param>
    /// <returns>Null while one of them is missing.</returns>
    public static LookTotals? Of(ClickedMenu menu, Func<LookQuestion, Look?> known)
    {
        ArgumentNullException.ThrowIfNull(known);

        var looks = QuestionsOf(menu).Select(asked => (asked.Item, asked.Question, Look: known(asked.Question))).ToList();
        if (looks.Count == 0 || looks.Exists(entry => entry.Look is null))
            return null;

        var notThere = looks.FindAll(entry => entry.Look!.Outcome is LookOutcome.NothingThere);
        if (notThere.Exists(entry => !IsOfTarget(entry.Question)))
            return new LookTotals(Modern: null, Classic: null, Slowest: null, SlowestFirst: null, Failed: [], menu.Thing, WithTarget: null);

        var times = looks.FindAll(entry => entry.Look!.Time is not null).ConvertAll(entry => (entry.Item, entry.Question, Time: entry.Look!.Time!));
        var withTarget = menu.Thing.LeadsTo is null ? null : times.Find(entry => entry.Question.ClassId == Shortcut).Item;

        // Nobody can turn that one off to have a faster menu, but the slow one among those it asks.
        var single = times.FindAll(entry => entry.Item != withTarget);
        return new LookTotals(
            SumOf(times.Where(entry => entry.Item.Menu is MenuKind.Modern).Select(entry => entry.Time)),
            SumOf(times.Where(entry => withTarget is null || !IsOfTarget(entry.Question)).Select(entry => entry.Time)),
            SlowestOf(single.ConvertAll(entry => new SlowItem(entry.Item, entry.Time.Again))),
            SlowestOf(single.ConvertAll(entry => new SlowItem(entry.Item, entry.Time.First))),
            [.. looks.Where(entry => entry.Look!.Outcome is LookOutcome.Crashed or LookOutcome.TimedOut).Select(entry => entry.Item)],
            notThere.Count > 0 ? menu.Thing.LeadsTo : null,
            withTarget);

        bool IsOfTarget(LookQuestion question) => question.Path != menu.Thing.Path;
    }

    /// <returns>Null for none at all.</returns>
    internal static MenuWait? SumOf(IEnumerable<MenuWait> times) =>
        times.ToList() is { Count: > 0 } all ? new MenuWait(all.Sum(time => time.Again), all.Sum(time => time.First)) : null;

    private static SlowItem? SlowestOf(List<SlowItem> items) => items.MaxBy(item => item.Time) is { Time: >= Long } slowest ? slowest : null;
}
