using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Arranging;

/// <summary>Commands that Windows keeps together in one place of the modern menu.</summary>
/// <param name="CanBeMoved">False when Windows takes that from nobody but its own page of settings.</param>
/// <param name="Hint">What the user should know of the place.</param>
/// <param name="Move">Puts them into the main menu, or under "App extensions".</param>
internal sealed record PlacedCommands(bool IsInMainMenu, bool CanBeMoved, string Hint, Func<bool, Task> Move)
{
    /// <summary>What keeps the modern menu from opening where it would have them; empty when nothing does.</summary>
    public string Problem { get; private init; } = "";

    /// <summary>Has it open again. They stay where they are: the place that is chosen already cannot be chosen once more.</summary>
    public required Func<Task> PutRight { get; init; }

    /// <summary>Those that have one place with the item.</summary>
    /// <returns>Null for an item without a place to choose, and where Windows has no menu that can be arranged.</returns>
    public static PlacedCommands? With(MenuItem item, ChangeActions changes)
    {
        if (changes.Catalog is not { Arrangement: { } arrangement } catalog || catalog.PlaceOf(item) is not { } place)
            return null;

        if (item is not PackagedCommand command)
            return OfUser(arrangement, changes, isOfItem: true);

        return Of(command.Package.FamilyName, place, arrangement.IsProtected, isInMainMenu => changes.PlaceAsync(command, isInMainMenu), command.Problems.FirstOrDefault(problem => problem.Kind is ReadProblemKind.BrokenPlace), changes,
        [
            place is ArrangedPlace.Nowhere && item.State is not MenuItemState.Disabled ? NotShown(arrangement, UiText.NotShownNowHint, UiText.NotShownNowAdvice) : "",
            catalog.OthersOfPackage(command) is { Count: > 0 } others ? UiText.MovesWithIt(Wording.NamesOf(others.Select(other => other.Name))) : "",
        ]);
    }

    /// <summary>Those the user has made.</summary>
    /// <param name="isOfItem">True beside a single one of them. Under Settings the card says the rest.</param>
    /// <returns>Null as long as they are not let into the menu, and where Windows has none that can be arranged.</returns>
    public static PlacedCommands? OfUser(MenuArrangement? arrangement, ChangeActions changes, bool isOfItem = false) =>
        arrangement?.OwnCommands is not { FamilyName: var family } own ? null
        : Of(family, own.Place, arrangement.IsProtected, isInMainMenu => changes.PlaceOwnAsync(family, isInMainMenu), own.Problem, changes,
        [
            isOfItem && own.Place is ArrangedPlace.Nowhere ? OwnNotShown(arrangement) : own is { Place: ArrangedPlace.Submenu, IsChosen: false } && !arrangement.IsProtected ? UiText.OwnEasilyMissedHint : "",
            isOfItem ? UiText.OwnMoveTogether : "",
        ]);

    /// <summary>That the commands of the user are not to be seen, and what they can do about it.</summary>
    public static string OwnNotShown(MenuArrangement arrangement) => NotShown(arrangement, UiText.OwnNotShownNowHint, UiText.OwnNotShownNowAdvice);

    /// <param name="advice">Left out where Windows lets nobody follow it here.</param>
    private static string NotShown(MenuArrangement arrangement, string what, string advice) => arrangement.IsProtected ? what : UiText.Sentences(what, advice);

    private static PlacedCommands Of(string familyName, ArrangedPlace place, bool isProtected, Func<bool, Task> move, ReadProblem? problem, ChangeActions changes, string[] hints) =>
        new(
            changes.WantedOf(MenuSwitch.OfExtensions(familyName)) ?? place is ArrangedPlace.MainMenu, !isProtected,
            UiText.Sentences([.. hints, isProtected ? UiText.PlaceOnlyInWindows : ""]), move)
        {
            Problem = problem is null ? "" : UiText.ProblemBrokenSwitch(problem.Detail),
            PutRight = () => changes.PutRightAsync(MenuSwitch.OfExtensions(familyName)),
        };
}
