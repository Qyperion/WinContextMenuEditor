using System.Globalization;

using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Changes;

/// <summary>A step of a change as the user reads it.</summary>
/// <param name="place">The key.</param>
/// <remarks>No record: the markup compiler would set its properties, which cannot be set.</remarks>
internal sealed partial class StepLine(string text, string place, string detail)
{
    public string Text => text;

    public string Place => place;

    public bool HasPlace => place.Length > 0;

    public string Detail => detail;

    public bool HasDetail => detail.Length > 0;
}

/// <summary>Says what changes do in the words of the user.</summary>
internal static class ChangeWording
{
    // What PowerShell starts in the classic menu is named only after some 750 letters.
    private const int LongestText = 1000;
    private const int ShownBytes = 16;
    private const int ShownValues = 24;

    /// <summary>What the user is asked before the change is made.</summary>
    public static string QuestionOf(ChangePlan plan) => plan.Kind switch
    {
        ChangeKind.TurnOff when IsOfSeveral(plan.Subject, plan.ItemCount) => UiText.TurnOffSeveral(plan.ItemCount),
        ChangeKind.TurnOffForAllUsers when plan.ItemCount > 1 => UiText.TurnOffForAllSeveral(plan.ItemCount),
        ChangeKind.TurnOn when IsOfSeveral(plan.Subject, plan.ItemCount) => UiText.TurnOnSeveral(plan.ItemCount),
        ChangeKind.Delete when IsOfSeveral(plan.Subject, plan.ItemCount) => UiText.DeleteSeveral(plan.ItemCount),
        ChangeKind.TurnOff when plan.ItemCount > 1 => UiText.TurnOffApp(plan.Subject, plan.ItemCount),
        ChangeKind.TurnOn when plan.ItemCount > 1 => UiText.TurnOnApp(plan.Subject, plan.ItemCount),
        ChangeKind.TurnOff => UiText.TurnOffItem(plan.Subject),
        ChangeKind.TurnOffForAllUsers => UiText.TurnOffForAllItem(plan.Subject),
        ChangeKind.TurnOn => UiText.TurnOnItem(plan.Subject),
        ChangeKind.TurnOffAgain when plan.Items.Count > 1 => UiText.TurnOffItemsAgain(plan.Items.Count),
        ChangeKind.TurnOffAgain => UiText.TurnOffItemAgain(plan.Subject),
        ChangeKind.Block => UiText.BlockItem(plan.Subject),
        ChangeKind.BlockForAllUsers => UiText.BlockForAllItem(plan.Subject),
        ChangeKind.Delete when plan.Subject.Length == 0 => UiText.DeleteSeparator,
        ChangeKind.Delete => UiText.DeleteItem(plan.Subject),
        ChangeKind.Add when plan.Subject.Length == 0 => UiText.AddSeparator,
        ChangeKind.Add => UiText.AddItem(plan.Subject),
        ChangeKind.Edit => UiText.EditItem(plan.Subject),
        ChangeKind.Move when plan.Subject.Length == 0 => UiText.MoveSeparator,
        ChangeKind.Move => UiText.MoveItem(plan.Subject),
        ChangeKind.HideDrives => UiText.HideDrivesTitle,
        ChangeKind.ShowDrives => UiText.ShowDrivesTitle,
        ChangeKind.HideStore => UiText.HideStoreTitle,
        ChangeKind.OfferStore => UiText.OfferStoreTitle,
        ChangeKind.Restore => UiText.RestoreTitle(plan.ItemCount),
        _ => throw new ArgumentOutOfRangeException(nameof(plan), plan.Kind, message: null),
    };

    /// <summary>The answer that makes the change.</summary>
    public static string AnswerOf(ChangeKind kind) => kind switch
    {
        ChangeKind.TurnOn => UiText.TurnOn,
        ChangeKind.TurnOff or ChangeKind.TurnOffForAllUsers or ChangeKind.TurnOffAgain => UiText.TurnOff,
        ChangeKind.Delete => UiText.Delete,
        ChangeKind.Add => UiText.Add,
        ChangeKind.Edit => UiText.Save,
        ChangeKind.Move => UiText.Move,
        ChangeKind.HideDrives or ChangeKind.HideStore => UiText.TurnOff,
        ChangeKind.ShowDrives or ChangeKind.OfferStore => UiText.TurnOn,
        ChangeKind.Restore => UiText.Restore,
        _ => UiText.Block,
    };

    /// <param name="arrangement">That of the modern menu now; null where Windows has none that the user can arrange. No other has a main menu.</param>
    public static string Of(Change change, MenuArrangement? arrangement) => InWords(change.KnownItems is [var known] && NameOfKnown(known) is { } name ? change with { Subject = name } : AsRead(change), arrangement);

    private static string InWords(Change change, MenuArrangement? arrangement) => change.Kind switch
    {
        ChangeKind.TurnOff when IsOfOneName(change) => UiText.TurnedOffInPlaces(change.ItemNames![0], change.ItemCount),
        ChangeKind.TurnOn when IsOfOneName(change) => UiText.TurnedOnInPlaces(change.ItemNames![0], change.ItemCount),
        ChangeKind.TurnOff or ChangeKind.TurnOffAgain when change.Reach is not ChangeReach.NotTold => TurnedOffFor(change),
        ChangeKind.TurnOff when IsOfSeveral(change.Subject, change.ItemCount) => UiText.SeveralTurnedOff(change.ItemCount),
        ChangeKind.TurnOffForAllUsers when change.ItemCount > 1 => UiText.SeveralTurnedOffForAll(change.ItemCount),
        ChangeKind.TurnOn when IsOfSeveral(change.Subject, change.ItemCount) => UiText.SeveralTurnedOn(change.ItemCount),
        ChangeKind.Delete when IsOfSeveral(change.Subject, change.ItemCount) => UiText.SeveralDeleted(change.ItemCount),
        ChangeKind.TurnOff when change.ItemCount > 1 => UiText.AppTurnedOff(change.Subject, change.ItemCount),
        ChangeKind.TurnOn when change.ItemCount > 1 => UiText.AppTurnedOn(change.Subject, change.ItemCount),
        ChangeKind.TurnOff => UiText.TurnedOff(change.Subject),
        ChangeKind.TurnOffForAllUsers => UiText.TurnedOffForAll(change.Subject),
        ChangeKind.TurnOn => UiText.TurnedOn(change.Subject),
        ChangeKind.TurnOffAgain when change.ItemCount > 1 => UiText.ItemsOffAgain(change.ItemCount),
        ChangeKind.TurnOffAgain => UiText.ItemOffAgain(change.Subject),
        ChangeKind.Block => UiText.Blocked(change.Subject),
        ChangeKind.BlockForAllUsers => UiText.BlockedForAll(change.Subject),
        ChangeKind.Delete when change.Subject.Length == 0 => UiText.SeparatorDeleted,
        ChangeKind.Delete => UiText.Deleted(change.Subject),
        ChangeKind.Add when change.Subject.Length == 0 => UiText.SeparatorAdded,
        ChangeKind.Add => UiText.Added(change.Subject),
        ChangeKind.Edit => UiText.Edited(change.Subject),
        ChangeKind.Move when change.Subject.Length == 0 => UiText.SeparatorMoved,
        ChangeKind.Move => UiText.Moved(change.Subject),
        ChangeKind.OpenClassicMenuFirst => UiText.ClassicMenuFirst,
        ChangeKind.OpenModernMenuFirst => UiText.ModernMenuFirst,
        ChangeKind.KeepOrder => UiText.OrderKept,
        ChangeKind.LetGoOfOrder => UiText.OrderLetGo,
        ChangeKind.BringBackSendTo => UiText.SendToBroughtBack,
        ChangeKind.BringBackWinX => UiText.WinXBroughtBack,
        ChangeKind.HideDrives => UiText.DrivesHidden,
        ChangeKind.ShowDrives => UiText.DrivesShown,
        ChangeKind.HideStore => UiText.StoreHidden,
        ChangeKind.OfferStore => UiText.StoreOffered,
        ChangeKind.Restore => UiText.Restored(change.ItemCount, change.Subject),
        ChangeKind.PutIntoSubmenu => UiText.PutIntoSubmenu(change.Subject),
        ChangeKind.TakeOutOfSubmenu => UiText.TakenOutOfSubmenu(change.Subject),
        ChangeKind.SwitchOn => UiText.SwitchedOn(NameOfSwitch(change.Subject)),
        ChangeKind.SwitchOff => UiText.SwitchedOff(NameOfSwitch(change.Subject)),
        ChangeKind.PutIntoMainMenu when change.Subject.Length == 0 =>
            arrangement is null ? UiText.OwnGoIntoMainMenu : arrangement.OwnCommands is null ? UiText.OwnToBeInMainMenu : UiText.OwnPutIntoMainMenu,
        ChangeKind.PutIntoMainMenu => UiText.PutIntoMainMenu(change.Subject),
        ChangeKind.PutUnderExtensions when change.Subject.Length == 0 => arrangement is null ? UiText.OwnGoIntoMainMenuNoMore : UiText.OwnTakenOutOfMainMenu,
        ChangeKind.PutUnderExtensions => UiText.PutUnderExtensions(change.Subject),
        ChangeKind.ShowOnlyWithShift => change.ItemCount > 1 ? UiText.SeveralShownOnlyWithShift(change.ItemCount) : UiText.ShownOnlyWithShift(change.Subject),
        ChangeKind.ShowAlways => change.ItemCount > 1 ? UiText.SeveralShownAlways(change.ItemCount) : UiText.ShownAlways(change.Subject),
        ChangeKind.PutRight when change.Subject.Length == 0 => UiText.OwnIsPutRight,
        ChangeKind.PutRight => UiText.IsPutRight(NameOfSwitch(change.Subject)),
        _ => throw new ArgumentOutOfRangeException(nameof(change), change.Kind, message: null),
    };

    /// <summary>With whom it is off: most items are there for all users, and the switch turns them off for one.</summary>
    private static string TurnedOffFor(Change change)
    {
        var (item, count, isAgain, isForAll) = (change.Subject, change.ItemCount, change.Kind is ChangeKind.TurnOffAgain, change.Reach is ChangeReach.ForAllUsers);
        return (isAgain, IsOne: count <= 1, HasApp: item.Length > 0) switch
        {
            (true, true, _) => isForAll ? UiText.ItemOffAgainForAll(item) : UiText.ItemOffAgainForUser(item),
            (true, false, _) => isForAll ? UiText.ItemsOffAgainForAll(count) : UiText.ItemsOffAgainForUser(count),
            (_, true, _) => isForAll ? UiText.TurnedOffForAll(item) : UiText.TurnedOffForUser(item),
            (_, _, true) => isForAll ? UiText.AppTurnedOffForAll(item, count) : UiText.AppTurnedOffForUser(item, count),
            _ => isForAll ? UiText.SeveralTurnedOffForAll(count) : UiText.SeveralTurnedOffForUser(count),
        };
    }

    public static string GlyphOf(ChangeKind kind) => kind switch
    {
        ChangeKind.TurnOn => "\uE73E",
        ChangeKind.Delete => "\uE74D",
        ChangeKind.Add => "\uE710",
        ChangeKind.Edit => "\uE70F",
        ChangeKind.BringBackSendTo or ChangeKind.BringBackWinX => "\uE7A7",
        ChangeKind.ShowDrives or ChangeKind.OfferStore => "\uE73E",
        ChangeKind.Move or ChangeKind.KeepOrder or ChangeKind.LetGoOfOrder => "\uE8CB",
        ChangeKind.OpenClassicMenuFirst or ChangeKind.OpenModernMenuFirst => "\uE700",
        ChangeKind.Restore => "\uE74E",
        ChangeKind.PutIntoSubmenu or ChangeKind.TakeOutOfSubmenu or ChangeKind.PutIntoMainMenu or ChangeKind.PutUnderExtensions => "\uE8FD",
        ChangeKind.SwitchOn or ChangeKind.PutRight => "\uE73E",
        ChangeKind.ShowOnlyWithShift or ChangeKind.ShowAlways => ChangeActions.ShiftGlyph,
        _ => "\uE733",
    };

    /// <summary>What may run once something from a copy is there.</summary>
    public static string Of(Started started) => started.IsHidden ? UiText.StartsHidden(Of(started with { IsHidden = false }))
        : started.Folder.Length > 0 ? UiText.StartsInFolder(Of(started with { Folder = "" }), ReadableText.Of(started.Folder, LongestText)) : started.Kind switch
        {
            StartKind.Command => UiText.StartsCommand(ReadableText.OfCommand(started.Text, LongestText)),
            StartKind.AdministratorCommand => UiText.StartsAsAdministrator(ReadableText.OfCommand(started.Text, LongestText)),
            StartKind.Class => UiText.StartsClass(started.Text),
            _ => UiText.StartsFile(ReadableText.Of(started.Text, LongestText)),
        };

    /// <summary>Why a file is not taken for a copy.</summary>
    public static string Of(CopyFailure failure) => failure switch
    {
        CopyFailure.NotACopy => UiText.CopyIsNone,
        CopyFailure.Newer => UiText.CopyIsNewer,
        CopyFailure.TooLarge => UiText.CopyIsTooLarge,
        CopyFailure.Foreign => UiText.CopyIsForeign,
        _ => UiText.CopyIsDamaged,
    };

    /// <summary>The first few of the items a change was asked for; empty when it was a single one.</summary>
    public static string NamesOf(Change change)
    {
        var known = change.KnownItems?.Select(NameOfKnown).OfType<string>().ToList() ?? [];
        return Wording.NamesOf(known.Count > 1 && known.Count == change.KnownItems?.Count ? known : AsRead(change).ItemNames ?? []);
    }

    /// <summary>When the user will see the change; empty when it is at once.</summary>
    public static string Of(RestartNeed need) => need switch
    {
        RestartNeed.None => "",
        RestartNeed.OnlyForClassicMenu => UiText.ClassicAfterExplorerRestart,
        _ => UiText.AfterExplorerRestart,
    };

    private static string NameOfSwitch(string name) => MenuSwitch.Of(name) is { } option ? Wording.Of(option) : name;

    /// <summary>The change with the names that the user reads everywhere else, in the place of those the items are registered by.</summary>
    private static Change AsRead(Change change) => change switch
    {
        { KnownNames: null } => change,
        { ItemNames: { } names } => change with { ItemNames = names.Select((name, index) => PlainNames.Of(change.KnownNames.ElementAtOrDefault(index), name)).ToList() },
        _ => change with { Subject = PlainNames.Of(change.KnownNames.FirstOrDefault(), change.Subject) },
    };

    /// <summary>In the language the window speaks now, which is not always that of when it was recorded; null when this version does not know it.</summary>
    private static string? NameOfKnown(string id) => UiText.Suggested(id) is { Length: > 0 } name ? name : null;

    /// <summary>The items that stay as they are though the user asked for them too, and why; empty when there are none.</summary>
    public static string OfWhatStays(ChangePlan plan)
    {
        // Of a single item the reason says it all.
        var isOnlyOne = plan is { Items.Count: 0, LeftAlone: [_], CameBack: [], KeepsDoubleClick: true };
        return string.Join(Environment.NewLine, new[]
        {
            plan.LeftAlone.Count > 0 && !isOnlyOne ? UiText.StayAsTheyAre(plan.LeftAlone.Count, NamesOf(plan.LeftAlone)) : "",
            plan.KeepsDoubleClick ? UiText.DoubleClickStays : "",
            plan.CameBack.Count > 0 ? UiText.CameBack(plan.CameBack.Count, NamesOf(plan.CameBack)) : "",
        }.Where(text => text.Length > 0));

        string NamesOf(IReadOnlyList<MenuItem> items) => Wording.NamesOf(items.GroupBy(plan.NameOf, StringComparer.CurrentCultureIgnoreCase).Select(NameOf));

        // What changes may be called the same: then only its places tell what stays.
        string NameOf(IGrouping<string, MenuItem> same) =>
            plan.Items.Any(item => string.Equals(plan.NameOf(item), same.Key, StringComparison.CurrentCultureIgnoreCase))
                && Wording.NamesOf(same.Select(Wording.SubjectOf).Where(subject => subject.Length > 0)) is { Length: > 0 } subjects
                ? UiText.NameWithSubjects(same.Key, subjects) : same.Key;
    }

    /// <summary>What is gone with a class that is blocked.</summary>
    public static string Of(ClassUse use) => use switch
    {
        ClassUse.SharingTab => UiText.LosesSharingTab,
        ClassUse.PreviousVersionsTab => UiText.LosesPreviousVersionsTab,
        ClassUse.ModernShare => UiText.LosesModernShare,
        ClassUse.PhotoViewer => UiText.LosesPhotoViewer,
        ClassUse.Start => UiText.LosesPinsOfStart,
        ClassUse.CopyPathButton => UiText.LosesCopyPathButton,
        ClassUse.QuickAccess => UiText.LosesQuickAccess,
        ClassUse.ModernMenu => UiText.LosesModernMenu,
        _ => throw new ArgumentOutOfRangeException(nameof(use), use, message: null),
    };

    /// <summary>The items by their names. An app may have the same item for a hundred types of files, and that is one line.</summary>
    public static List<StepLine> LinesOfItems(ChangePlan plan) =>
    [
        // Of an app that is gone the file tells more than that nobody knows it.
        .. plan.Items.GroupBy(item => (Name: plan.NameOf(item), App: item.Owner is { Name: null, File: { } file } ? file : Wording.AppOf(item))).Select(same => new StepLine(
            same.Count() > 1 ? UiText.SeveralOfName(same.Key.Name, same.Count()) : same.Key.Name,
            place: "",
            $"{same.Key.App} · {Wording.NamesOf(same.Select(Wording.SubjectOf).Where(subject => subject.Length > 0))}")),
    ];

    /// <summary>True for items that have nothing in common but that the user has picked them.</summary>
    /// <summary>Why a change stays while others are undone.</summary>
    public static string Of(LeftBecause because) => because switch
    {
        LeftBecause.ItHasNoWayBack => UiText.LeftNoWayBack,
        LeftBecause.WindowsKeepsIt => UiText.LeftToWindows,
        LeftBecause.ItWasChangedSince => UiText.LeftChangedSince,
        LeftBecause.NothingIsLeft => UiText.LeftNothing,
        LeftBecause.ItIsForAllUsers => UiText.LeftForAllUsers,
        LeftBecause.ItIsFromACopy => UiText.LeftFromCopy,
        _ => UiText.LeftFailed,
    };

    private static bool IsOfSeveral(string subject, int count) => count > 1 && subject.Length == 0;

    /// <summary>True for one item in the menus of several types of files.</summary>
    private static bool IsOfOneName(Change change) => IsOfSeveral(change.Subject, change.ItemCount) && change.ItemNames is [_] && change.Reach is not ChangeReach.ForAllUsers;

    public static List<StepLine> LinesOf(IReadOnlyList<ChangeWrite> writes) => [.. ChangeStep.Of(writes).Select(Of)];

    private static StepLine Of(ChangeStep step) => step switch
    {
        ValueChanged value => new StepLine(
            UiText.Value(value.Name.Length == 0 ? UiText.DefaultValue : value.Name),
            value.Place,
            value.Before is null ? UiText.ValueAdded(DataOf(value.After))
                : value.After is null ? UiText.ValueRemoved(DataOf(value.Before))
                : UiText.BeforeAfter(DataOf(value.Before), DataOf(value.After))),
        KeyMoved move => new StepLine(UiText.KeyIsMoved, move.Place, UiText.MovedTo(move.To.ToString())),
        KeyAdded added => new StepLine(UiText.KeyIsAdded, added.Place, ContentOf(added.Tree)),
        KeyRemoved removed => new StepLine(UiText.KeyIsRemoved, removed.Place, SizeOf(removed.Tree)),
        RightsChanged rights => new StepLine(rights.IsLocked ? UiText.KeyIsLocked : UiText.KeyIsUnlocked, rights.Place, rights.IsLocked ? UiText.KeyIsLockedHint : UiText.KeyIsUnlockedHint),
        FileRenamed renamed => new StepLine(UiText.FileIsRenamed, renamed.Place, UiText.MovedTo(renamed.To.ToString())),
        FileChanged { Before: null, After: { } content } added => new StepLine(UiText.FileIsAdded, added.Place, SizeOf(content)),
        FileChanged { Before: { } content, After: null } removed => new StepLine(UiText.FileIsRemoved, removed.Place, SizeOf(content)),
        FileChanged { Before: { } before, After: { } after } changed when before.Bytes.AsSpan().SequenceEqual(after.Bytes) =>
            new StepLine(after.IsHidden ? UiText.FileIsHidden : UiText.FileIsShown, changed.Place, ""),
        FileChanged changed => new StepLine(UiText.FileIsChanged, changed.Place, ""),
        GroupChanged group => new StepLine(group.IsAdded ? UiText.GroupIsAdded : UiText.GroupIsRemoved, group.Place, ""),
        _ => throw new ArgumentOutOfRangeException(nameof(step), step, message: null),
    };

    /// <summary>What a new key holds: the user allows what it starts, so they are to see it.</summary>
    private static string ContentOf(RegistryTree tree)
    {
        var values = ValuesIn(tree, "").Take(ShownValues + 1).ToList();
        return values.Count == 0 ? SizeOf(tree) : string.Join(Environment.NewLine, values.Take(ShownValues).Concat(values.Count > ShownValues ? new[] { "…" } : []));

        static IEnumerable<string> ValuesIn(RegistryTree tree, string path) =>
            tree.Values.Select(value => UiText.NamedValue(path + (value.Name.Length == 0 ? UiText.DefaultValue : value.Name), DataOf(value.Value)))
                .Concat(tree.SubKeys.SelectMany(key => ValuesIn(key.Tree, $@"{path}{key.Name}\")));
    }

    private static string SizeOf(RegistryTree tree) => tree.IsEmpty ? UiText.EmptyValue : UiText.KeySize(tree.Values.Count, tree.SubKeys.Count);

    private static string Shortened(string text) => text.Length > LongestText ? $"{text[..LongestText]}…" : text;

    private static string SizeOf(FileContent content) => UiText.FileSize(content.Bytes.Length);

    private static string DataOf(RegistryValue? value) => value switch
    {
        null => "",
        { Text: "" } or { Bytes.Length: 0 } => UiText.EmptyValue,
        { Text: { } text } => UiText.Quoted(Shortened(text)),
        { Texts: { } texts } => string.Join(", ", texts),
        { Number: { } number } => string.Create(CultureInfo.InvariantCulture, $"0x{number:x}"),
        _ => string.Join(' ', value.Bytes.Take(ShownBytes).Select(data => data.ToString("x2", CultureInfo.InvariantCulture))) + (value.Bytes.Length > ShownBytes ? " …" : ""),
    };
}
