using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Clicked;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Looks;

/// <summary>What stands for all things of its sort when the menus are measured together.</summary>
public enum SurveyedThing
{
    Photo,
    Document,
    Archive,
    Folder,
    FolderSpace,
    Desktop,
}

/// <summary>What there is to ask of an item in the menu of such a thing.</summary>
public sealed record SurveyQuestion(SurveyedThing Thing, MenuItem Item, LookQuestion Question);

/// <summary>How long the menus of such a thing wait.</summary>
/// <param name="Modern">See <see cref="LookTotals"/>.</param>
/// <param name="Classic">See <see cref="LookTotals"/>.</param>
public sealed record SurveyedMenu(SurveyedThing Thing, MenuWait? Modern, MenuWait? Classic);

/// <summary>What one class keeps the menus waiting for.</summary>
/// <param name="Items">Those it stands behind: a program may have registered it for files and for folders.</param>
/// <param name="Wait">The longest of all the menus, for each of the two times by itself.</param>
/// <param name="Things">Those whose menus wait for it.</param>
public sealed record SurveyedItem(IReadOnlyList<MenuItem> Items, MenuWait Wait, IReadOnlyList<SurveyedThing> Things);

/// <summary>Why somebody may not find the words of a menu among the answers, though they have seen them.</summary>
/// <param name="NothingCount">The extensions and commands that added nothing to any of the things.</param>
/// <param name="WithoutText">Those with a line that draws itself and tells nobody what.</param>
/// <param name="Failed">Those of which there is no answer to one of the questions.</param>
/// <param name="OffCount">Those that were not asked, since they are turned off.</param>
public sealed record SurveySilence(int NothingCount, IReadOnlyList<MenuItem> WithoutText, IReadOnlyList<MenuItem> Failed, int OffCount);

/// <summary>What came of measuring the menus of all usual things. What is asked is a sample of each, so the user need not choose any.</summary>
/// <param name="Slow">What is worth the user's time, the slowest first.</param>
/// <param name="Failed">See <see cref="LookTotals.Failed"/>.</param>
public sealed record MenuSurvey(IReadOnlyList<SurveyedMenu> Menus, IReadOnlyList<SurveyedItem> Slow, IReadOnlyList<MenuItem> Failed)
{
    private static readonly (SurveyedThing Thing, LookSample Sample)[] Samples =
    [
        (SurveyedThing.Photo, new(LookSampleKind.File, ".jpg")),
        (SurveyedThing.Document, new(LookSampleKind.File, ".docx")),
        (SurveyedThing.Archive, new(LookSampleKind.File, ".zip")),
        (SurveyedThing.Folder, new(LookSampleKind.Folder)),
    ];

    private static readonly (SurveyedThing Thing, ClickTarget Target)[] Spaces = [(SurveyedThing.FolderSpace, ClickTarget.FolderBackground), (SurveyedThing.Desktop, ClickTarget.Desktop)];

    /// <summary>What there is to ask, in the order of the things. Each class is asked for each of them: it may do more for a photo than for a folder.</summary>
    /// <param name="catalog">Only the menus of single things are read beside it.</param>
    public static IReadOnlyList<SurveyQuestion> QuestionsIn(MenuCatalog catalog, MenuCatalogReader reader)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(reader);

        return
        [
            .. Samples.SelectMany(entry => LookTotals.QuestionsOf(MenuOf(entry.Sample)).Select(asked => new SurveyQuestion(entry.Thing, asked.Item, asked.Question with { Path = null, Sample = entry.Sample }))),
            .. Spaces.SelectMany(entry => catalog.Items.Where(item => entry.Target.Shows(item) && LookTotals.IsAsked(item))
                .Select(item => (Item: item, Question: LookQuestion.For(item, entry.Target))).Where(asked => asked.Question is not null).DistinctBy(asked => asked.Question)
                .Select(asked => new SurveyQuestion(entry.Thing, asked.Item, asked.Question!))),
        ];

        // Nothing is at the path: by its name it is what the sample will be.
        ClickedMenu MenuOf(LookSample sample) =>
            reader.With(catalog, new CatalogScope(Clicked: ClickedThings.ByName($@"C:\Sample{sample.Extension}", isFolder: sample.Kind is LookSampleKind.Folder))).Clicked!; // it was asked for
    }

    /// <param name="known">The answer to a question; null while there is none.</param>
    /// <returns>Null while one of them is missing.</returns>
    public static SurveySilence? SilenceOf(IReadOnlyList<SurveyQuestion> asked, Func<LookQuestion, Look?> known, MenuCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(asked);
        ArgumentNullException.ThrowIfNull(known);
        ArgumentNullException.ThrowIfNull(catalog);

        var classes = asked.Select(entry => (entry.Item, entry.Question, Look: known(entry.Question))).GroupBy(entry => (entry.Question.ClassId, entry.Question.Verb)).Select(entries => entries.ToList()).ToList();
        if (classes.Exists(entries => entries.Exists(entry => entry.Look is null)))
            return null;

        return new SurveySilence(
            classes.Count(entries => entries.TrueForAll(entry => entry.Look is { Outcome: LookOutcome.Answered, Answer.AddsNothing: true })),
            [.. classes.Where(entries => entries.Exists(entry => entry.Look!.Answer?.Lines is { } lines && HasUnnamed(lines))).Select(entries => entries[0].Item)],
            [.. classes.Where(entries => entries.Exists(entry => entry.Look!.Outcome is LookOutcome.Crashed or LookOutcome.TimedOut or LookOutcome.NotLoaded)).Select(entries => entries[0].Item)],
            catalog.Items.Where(item => item.State is MenuItemState.Disabled).Select(LookQuestion.For).OfType<LookQuestion>().DistinctBy(question => (question.ClassId, question.Verb)).Count());

        static bool HasUnnamed(IReadOnlyList<LookedLine> lines) => lines.Any(line => (!line.IsSeparator && line.Text.Length == 0) || HasUnnamed(line.Entries));
    }

    /// <param name="known">The answer to a question; null while there is none.</param>
    /// <returns>Null while one of them is missing, and when there is nothing to ask.</returns>
    public static MenuSurvey? Of(IReadOnlyList<SurveyQuestion> asked, Func<LookQuestion, Look?> known)
    {
        ArgumentNullException.ThrowIfNull(asked);
        ArgumentNullException.ThrowIfNull(known);

        var looks = asked.Select(entry => (entry.Thing, entry.Item, entry.Question, Look: known(entry.Question))).ToList();
        if (looks.Count == 0 || looks.Exists(entry => entry.Look is null))
            return null;

        var times = looks.FindAll(entry => entry.Look!.Time is not null).ConvertAll(entry => (entry.Thing, entry.Item, entry.Question, Time: entry.Look!.Time!));
        return new MenuSurvey(
            [
                .. times.GroupBy(entry => entry.Thing).OrderBy(menu => menu.Key)
                    .Select(menu => new SurveyedMenu(menu.Key, LookTotals.SumOf(menu.Where(entry => entry.Item.Menu is MenuKind.Modern).Select(entry => entry.Time)), LookTotals.SumOf(menu.Select(entry => entry.Time)))),
            ],
            [
                .. times.GroupBy(entry => (entry.Question.ClassId, entry.Question.Verb))
                    .Select(item => new SurveyedItem(
                        [.. item.Select(entry => entry.Item).DistinctBy(found => found.Id, StringComparer.OrdinalIgnoreCase)],
                        new MenuWait(item.Max(entry => entry.Time.Again), item.Max(entry => entry.Time.First)),
                        [.. item.Select(entry => entry.Thing).Distinct()]))
                    .Where(item => Math.Max(item.Wait.Again, item.Wait.First) >= LookTotals.Long)
                    // What is waited for each time counts for more than what is loaded once.
                    .OrderByDescending(item => item.Wait.Again >= LookTotals.Long ? item.Wait.Again : 0).ThenByDescending(item => item.Wait.First),
            ],
            [.. looks.Where(entry => entry.Look!.Outcome is LookOutcome.Crashed or LookOutcome.TimedOut).Select(entry => entry.Item).DistinctBy(item => item.ClassOfCode)]);
    }
}
