using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Changes;

internal sealed class SwitchedEventArgs(MenuItem item) : EventArgs
{
    public MenuItem Item => item;
}

/// <param name="classes">Those behind the extensions of the apps.</param>
internal sealed class AppMenusChangedEventArgs(IReadOnlyList<Guid> classes) : EventArgs
{
    public IReadOnlyList<Guid> Classes => classes;
}

/// <summary>Everything in the window that changes the registry goes through here: it asks where that is due, makes the change,
/// offers to undo it and has the menus read anew.</summary>
/// <param name="appMenus">What the extensions of apps add by the settings of these apps.</param>
/// <param name="log">What <paramref name="runner"/> records the changes in.</param>
/// <param name="willAsk">True when the next write for all users brings up Windows' own question.</param>
/// <param name="isHelperProtected">False when other programs could put a file of theirs in the place of the helper that is asked about.</param>
/// <param name="root">What the dialogs lie over.</param>
internal sealed class ChangeActions(
    IRegistry registry, IMenuFiles files, IShortcuts shortcuts, IFileTypes types, AppMenuSettings appMenus, ChangeRunner runner, IChangeLog log, Func<bool> willAsk, Func<bool> isHelperProtected, IShell shell, FrameworkElement root, Action<Notice> notify, Func<Task> refresh)
{
    /// <summary>A copy may bring back hundreds of items, and nobody reads more than this before they answer.</summary>
    private const int MostLines = 200;

    private static readonly TimeSpan TimeBeforeProgress = TimeSpan.FromMilliseconds(500);
    public const string ShiftGlyph = "\uE752";

    /// <summary>One change at a time: the next would be planned for what the first is about to change.</summary>
    private readonly SemaphoreSlim _turn = new(1);

    private readonly Dictionary<string, bool> _wanted = new(StringComparer.OrdinalIgnoreCase);

    private readonly WaitingSwitches<AppSwitch> _entries = new();
    private readonly WaitingSwitches<MenuSwitch> _arranged = new();
    private bool _hasEnded;
    private (MenuCatalog? Catalog, Task<SwitchHistory> History)? _switches;

    /// <summary>What <see cref="WantedOf"/> says of an item is another thing now.</summary>
    public event EventHandler<SwitchedEventArgs>? Switched;

    /// <summary>The extensions of some apps add something else than before.</summary>
    public event EventHandler<AppMenusChangedEventArgs>? AppMenusChanged;

    /// <summary>What else to say with what comes of the next change. There is room for one notice, and that takes the place of the one before, read or not.
    /// It is asked for only then: the change may have made it needless.</summary>
    public Func<Task<Notice?>>? Remark { get; set; }

    /// <summary>True while a dialog waits for an answer. There is no room for a second one.</summary>
    public bool IsAsking { get; private set; }

    /// <summary>What the changes are planned for.</summary>
    public MenuCatalog? Catalog { get; set; }

    /// <summary>How the user has arranged the modern menu, as it was last read; null where Windows has none that can be arranged.</summary>
    public MenuArrangement? Arrangement => Catalog?.Arrangement;

    /// <summary>What this app has turned off, as it was when the menus were read last: after each change they are read anew.</summary>
    public Task<SwitchHistory> SwitchHistoryAsync()
    {
        if (_switches is not { } read || !ReferenceEquals(read.Catalog, Catalog))
            _switches = read = (Catalog, Task.Run(() => SwitchHistory.Read(log, registry, files)));
        return read.History;
    }

    /// <summary>The menu a right-click opens; null when it cannot be told.</summary>
    public async Task<(MenuKind Menu, bool IsSetByStartAllBack, bool IsClassicLost)?> FirstMenuAsync()
    {
        try
        {
            var first = new FirstMenu(registry);
            return await Task.Run(() => (first.Current, first.IsSetByStartAllBack, first.IsClassicLost));
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>True when somebody has moved a switch of the modern menu since the menus were read, such as the user in the settings of Windows.</summary>
    public async Task<bool> IsArrangedAnewAsync()
    {
        if (Catalog is not { Arrangement: var before } catalog || IsBusy)
            return false;

        var now = await ArrangementAsync(before?.OwnCommands?.FamilyName);
        return ReferenceEquals(Catalog, catalog) && !IsBusy && (now is null || before is null ? now is not null || before is not null : !now.IsSameAs(before));
    }

    /// <summary>Where the commands of the user will be once they are let in. Null when they have been given a place before, and when that cannot be told.</summary>
    public async Task<ArrangedPlace?> PlaceOfOwnFirstAsync()
    {
        try
        {
            return await Task.Run(() => new ArrangedMenu(registry).PlaceOfOwnFirst);
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>How the user has arranged the modern menu, as Windows has it now.</summary>
    /// <param name="ownFamilyName">See <see cref="ArrangedMenu.Read"/>.</param>
    /// <returns>Null where Windows has no menu that can be arranged, and when that cannot be told.</returns>
    public async Task<MenuArrangement?> ArrangementAsync(string? ownFamilyName)
    {
        try
        {
            return await Task.Run(() => new ArrangedMenu(registry).Read(ownFamilyName));
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>True while something is being changed, or waits to be. What the user is only asked about was not begun, and may be left.</summary>
    public bool IsBusy => !_hasEnded && (_wanted.Count > 0 || _entries.Any || _arranged.Any || (_turn.CurrentCount == 0 && !IsAsking));

    /// <summary>What the user has switched the item to while another change is under way; null when it does not wait.</summary>
    public bool? WantedOf(MenuItem item) => _wanted.TryGetValue(item.Id, out var isOn) ? isOn : null;

    /// <summary>Finds where else files have an item.</summary>
    public SameItemsFinder? Elsewhere { get; set; }

    /// <summary>What the user made is one command, in whichever of its menus and places it is switched. Whoever goes down a list is faster than the
    /// menus are read, so a switch waits for its turn.</summary>
    /// <param name="asksForTypes">True on the page of a type of files: another type may have the same item, and the user is asked whether they mean that too.</param>
    public async Task SwitchAsync(MenuItem item, bool isOn, bool asksForTypes = false)
    {
        _wanted[item.Id] = isOn;
        Switched?.Invoke(this, new SwitchedEventArgs(item));
        await _turn.WaitAsync();
        await RunAsync(async () =>
        {
            // Switched again while it waited, it was brought to where it should be with the first turn.
            if (!_wanted.Remove(item.Id, out var wanted))
                return;

            // The change before may have been one of this item.
            var now = Catalog?.Find(item) ?? item;
            var whole = Catalog?.WholeOf(now) ?? now;
            if (asksForTypes && Elsewhere is { } elsewhere && Catalog is { } catalog && await elsewhere.OfAsync(catalog, now) is { Others.Count: > 0 } same)
            {
                var answer = await AnswerToAsync(new TypesDialog(same));
                if (answer is ContentDialogResult.Primary)
                    await TryMakeAsync(planner => planner.ForSeveral(wanted ? ChangeKind.TurnOn : ChangeKind.TurnOff, same.All));
                if (answer is not ContentDialogResult.Secondary)
                    return;
            }

            await TryMakeAsync(planner => wanted ? planner.TurnOn(new[] { whole }, whole.Name) : planner.TurnOff(new[] { whole }, whole.Name));
        });
        Switched?.Invoke(this, new SwitchedEventArgs(item));
    }

    /// <summary>What the user has chosen in the app of an extension, with what is only waiting to be changed; null for an item without such a
    /// choice.</summary>
    public AppMenuState? EntriesOf(MenuItem item) => appMenus.Read(item)?.With(_entries.Wanted);

    /// <summary>Changes the settings of an app. The menus have the same items after that, so they are not read anew.</summary>
    public async Task SwitchEntryAsync(AppMenu menu, AppSwitch option, bool isOn)
    {
        _entries.Add(option, isOn);
        await _turn.WaitAsync();
        await RunAsync(() => _entries.TakeTurnAsync(option, async wanted =>
        {
            var plan = await Task.Run(() => appMenus.Switch(menu, option, wanted));
            if (plan.Writes.Count > 0)
            {
                var change = await Task.Run(() => runner.Make(plan));
                TellAppMenusChanged(change);
                Tell(ChangeWording.Of(change, Arrangement), message: "", change, UiText.Undo);
            }
            else
            {
                notify(appMenus.IsOn(option) is null
                    ? new Notice(InfoBarSeverity.Warning, UiText.NothingChanged, UiText.EntryGone(menu.App))
                    : new Notice(InfoBarSeverity.Informational, UiText.NothingToChange, UiText.NothingToChangeHint));
            }
        }));
    }

    /// <summary>Where the user has put a switch of the modern menu while another change is under way; null when it does not wait.</summary>
    public bool? WantedOf(MenuSwitch option) => _arranged.Wanted.TryGetValue(option, out var isOn) ? isOn : null;

    /// <summary>Moves a switch of the modern menu itself.</summary>
    public Task SwitchAsync(MenuSwitch option, bool isOn) => ArrangeAsync(option, isOn, (planner, wanted) => planner.Switch(option, wanted));

    /// <summary>Puts a command of an app into the main menu or under "App extensions", with all others of its package.</summary>
    public Task PlaceAsync(PackagedCommand command, bool isInMainMenu) =>
        ArrangeAsync(MenuSwitch.OfExtensions(command.Package.FamilyName), isInMainMenu, (planner, wanted) => planner.Place(command, wanted));

    /// <summary>Does the same with the commands of the user.</summary>
    /// <param name="familyName">That of the package they come with.</param>
    public Task PlaceOwnAsync(string familyName, bool isInMainMenu) =>
        ArrangeAsync(MenuSwitch.OfExtensions(familyName), isInMainMenu, (planner, wanted) => planner.PlaceOwnCommands(familyName, wanted));

    /// <summary>Has the modern menu open again where the value of a switch keeps it from that.</summary>
    public Task PutRightAsync(MenuSwitch option) => MakeAsync(planner => planner.PutRight(option));

    private async Task ArrangeAsync(MenuSwitch option, bool isOn, Func<ChangePlanner, bool, ChangePlan> plan)
    {
        _arranged.Add(option, isOn);
        await _turn.WaitAsync();
        await RunAsync(() => _arranged.TakeTurnAsync(option, wanted => TryMakeAsync(planner => plan(planner, wanted))));
    }

    /// <summary>Leads to the page where Windows has the switches of its menu.</summary>
    public ItemAction MenuSettings => LinkTo(ItemLinks.MenuSettings);

    /// <summary>Leads to where that page has a switch for each app.</summary>
    public ItemAction AppExtensionsSettings => LinkTo(ItemLinks.AppExtensions);

    private ItemAction LinkTo(Uri page) => new(UiText.OpenMenuSettings, "\uE713", async () =>
    {
        try
        {
            await Task.Run(() => shell.OpenLink(page));
        }
        catch (IOException exception)
        {
            notify(ItemActions.Failure(exception));
        }
    });

    /// <summary>Waits until the change that is under way is done and told, and what the user is asked about it is answered.</summary>
    public async Task WhenDoneAsync()
    {
        await _turn.WaitAsync();
        _turn.Release();
    }

    /// <summary>Waits until all that was begun or switched is done. No change is made after that, unless the window <see cref="GoOn">goes on</see>
    /// after all.</summary>
    public async Task EndAsync()
    {
        await _turn.WaitAsync();
        _hasEnded = true;
    }

    public void GoOn()
    {
        _hasEnded = false;
        _turn.Release();
    }

    /// <param name="app">Null when nobody knows it.</param>
    public Task SwitchAppAsync(string? app, IReadOnlyList<MenuItem> items, bool isOn) =>
        MakeAsync(planner => planner.ForSeveral(isOn ? ChangeKind.TurnOn : ChangeKind.TurnOff, items, app));

    /// <summary>Does the same to all of the items the user has picked.</summary>
    /// <param name="kind">See <see cref="ChangePlanner.ForSeveral(ChangeKind, IReadOnlyList{MenuItem}, string?)"/>.</param>
    /// <returns>See <see cref="MakeAsync"/>.</returns>
    public Task<bool> ChangeSeveralAsync(ChangeKind kind, IReadOnlyList<MenuItem> items) =>
        // The list may be hours old, or from the middle of an update that had taken the program away.
        MakeAsync(planner => planner.ForSeveral(kind, items), readsAnew: kind is ChangeKind.Delete && items.Any(item => Leftovers.ReasonOf(item) is not null));

    /// <param name="items">What the user had turned off, and something else has turned on again.</param>
    /// <param name="forAll">The ids of those that they had turned off for all users.</param>
    public Task TurnOffAgainAsync(IReadOnlyList<MenuItem> items, IReadOnlySet<string> forAll) => MakeAsync(planner => planner.TurnOffAgain(items, forAll));

    public Task OpenFirstAsync(MenuKind menu) => MakeAsync(_ => new FirstMenu(registry).Open(menu));

    /// <summary>What else can be done with an item than to turn it on or off.</summary>
    public IEnumerable<ItemAction> For(MenuItem item)
    {
        if (item.CanBeShownOnlyWithShift)
            yield return new ItemAction(UiText.ShowOnlyWithShift, ShiftGlyph, () => ChangeSeveralAsync(ChangeKind.ShowOnlyWithShift, new[] { item }));
        if (item.CanBeShownAlways)
            yield return new ItemAction(UiText.ShowAlways, ShiftGlyph, () => ChangeSeveralAsync(ChangeKind.ShowAlways, new[] { item }));

        if (item.CanBeTurnedOffForAll)
            yield return new ItemAction(UiText.TurnOffForAllUsers, "\uEA18", () => ChangeSeveralAsync(ChangeKind.TurnOffForAllUsers, new[] { item }));

        // An item of a package is turned off by blocking its class, so there is nothing else to be done to that.
        if (item is not PackagedItem && item.MayBeBlocked)
        {
            var isBlockedFor = item.DisableMarks.Where(mark => mark.Kind is DisableMarkKind.Blocked).Select(mark => mark.Key.Hive).ToList();
            if (!isBlockedFor.Contains(Hive.CurrentUser))
                yield return new ItemAction(UiText.BlockForUser, "\uE733", () => MakeAsync(planner => planner.Block(item, Hive.CurrentUser)));
            if (item.MayBeBlockedForAll && !isBlockedFor.Contains(Hive.LocalMachine))
                yield return new ItemAction(UiText.BlockForAllUsers, "\uEA18", () => MakeAsync(planner => planner.Block(item, Hive.LocalMachine)));
        }

        if (item.CanBeDeleted)
            yield return new ItemAction(UiText.Delete, "\uE74D", () => ChangeSeveralAsync(ChangeKind.Delete, new[] { item }));
    }

    /// <summary>What can be done with all items of the app at once.</summary>
    /// <param name="hasTypes">True to take the items of single types of files as well.</param>
    public IEnumerable<ItemAction> ForAppOf(MenuItem item, bool hasTypes)
    {
        if (Catalog is not { } catalog || CatalogPage.OfSameApp(catalog, item, hasTypes).Where(PickedItems.Allows).ToList() is not [_, _, ..] items || item.Owner.Name is not { } app)
            return [];

        return Actions();

        IEnumerable<ItemAction> Actions()
        {
            if (items.Exists(other => other.State is not MenuItemState.Disabled))
                yield return new ItemAction(UiText.TurnAllOff, "\uE733", () => SwitchAppAsync(app, items, isOn: false));
            if (items.Exists(other => other.State is MenuItemState.Disabled))
                yield return new ItemAction(UiText.TurnAllOn, "\uE73E", () => SwitchAppAsync(app, items, isOn: true));
        }
    }

    /// <summary>Undoes a change, or makes an undone one again.</summary>
    public Task ReplayAsync(Change change) => ExclusivelyAsync(async () =>
    {
        var replay = await Task.Run(() => runner.Plan(change));
        if (replay.Conflicts.Count > 0 && !await AskAsync(new ChangeDialog(
            UiText.ConflictTitle, UiText.ConflictHint, UiText.GoOnAnyway, ChangeWording.LinesOf(replay.Writes), string.Join(Environment.NewLine, replay.Conflicts))))
        {
            return;
        }

        // What it does the user has seen before. Whom they are about to give the rights to they have not.
        if (replay.Writes.Any(write => write.IsOfMachine) && willAsk() && !await Task.Run(isHelperProtected))
        {
            var isUndo = change.State is not ChangeState.Undone;
            var title = ChangeWording.Of(change, Arrangement);
            if (!await AskAsync(new ChangeDialog(isUndo ? UiText.UndoChange(title) : UiText.RedoChange(title), ScopeOf(replay.Writes), isUndo ? UiText.Undo : UiText.Redo, LinesOf(replay.Writes), await NoteOnRightsAsync(needsAdministrator: true))))
                return;
        }

        var result = await Task.Run(() => runner.Run(replay));
        TellAppMenusChanged(result);
        var isUndone = result.State is ChangeState.Undone;
        await TellAsync(
            isUndone ? UiText.Undone(ChangeWording.Of(result, Arrangement)) : ChangeWording.Of(result, Arrangement), replay.LeavesSwitches ? UiText.SwitchesStay : "", result, isUndone ? UiText.Redo : UiText.Undo);
    });

    /// <summary>Undoes a change and all that was done after it.</summary>
    public Task UndoSinceAsync(Change change) => ExclusivelyAsync(async () =>
    {
        var several = new SeveralChanges(runner, registry, files, log);
        var dialog = new UndoDialog();
        var reading = dialog.List.ReadAsync(ofAllUsers => several.PlanSince(change, ofAllUsers), Arrangement, await NoteOnRightsAsync(needsAdministrator: true));
        var isWanted = await AskAsync(dialog);
        await reading;
        if (isWanted && dialog.List.Plan is { Changes: { Count: > 0 } changes })
            await ReplaySeveralAsync(several, changes);
    });

    private async Task ReplaySeveralAsync(SeveralChanges several, IReadOnlyList<Change> changes)
    {
        var isUndo = changes[0].State is not ChangeState.Undone;
        var outcome = await RunSeveralAsync(isUndo ? UiText.UndoingChanges : UiText.RedoingChanges, changes.Count, next => several.Run(changes, next));
        foreach (var change in outcome.Done)
            TellAppMenusChanged(change);
        await Task.Run(shell.AnnounceMenusChanged);
        await refresh();

        var need = outcome.Done.Count == 0 ? RestartNeed.None
            : outcome.Done.Max(change => Catalog is { } catalog ? change.RestartNeedIn(catalog) : change.NeedsExplorerRestart ? RestartNeed.ForAll : RestartNeed.None);
        var stopped = outcome.StoppedBy is { } reason ? NoticeOf(reason) : null;
        notify(new Notice(
            outcome is { StoppedBy: null, Left.Count: 0 } ? InfoBarSeverity.Success : InfoBarSeverity.Warning,
            outcome.Done.Count == 0 ? UiText.NothingChanged : isUndo ? UiText.ChangesUndone(outcome.Done.Count) : UiText.ChangesRedone(outcome.Done.Count),
            string.Join(Environment.NewLine, new[]
            {
                stopped is null ? "" : UiText.Sentences(stopped.Message, UiText.RestIsInHistory),
                outcome.Left.Count > 0 ? UiText.ChangesLeftOut(outcome.Left.Count) : "",
                ChangeWording.Of(need),
            }.Where(text => text.Length > 0)),
            [
                .. outcome.Done.Count > 0 ? [new ItemAction(isUndo ? UiText.Redo : UiText.Undo, "", () => ExclusivelyAsync(() => ReplaySeveralAsync(several, outcome.Done.Reverse().ToList())))] : Array.Empty<ItemAction>(),
                .. need is RestartNeed.None ? Array.Empty<ItemAction>() : [new ItemAction(UiText.RestartExplorer, "", RestartExplorerAsync)],
            ]));
    }

    /// <summary>Shows how far it has come while many changes are made.</summary>
    /// <param name="run">Called outside of the thread of the window, with what to call before each of them.</param>
    public async Task<SeveralOutcome> RunSeveralAsync(string title, int count, Func<Action<int>, SeveralOutcome> run)
    {
        var dialog = new ProgressDialog(title, count);
        var progress = new Progress<int>(dialog.Show);
        var running = Task.Run(() => run(((IProgress<int>)progress).Report));

        // A few are made before anybody could read of them.
        if (await Task.WhenAny(running, Task.Delay(TimeBeforeProgress)) == running)
            return await running;

        var shown = AnswerToAsync(dialog);
        try
        {
            return await running;
        }
        finally
        {
            await dialog.EndAsync(shown);
        }
    }

    public Task RestartExplorerAsync() => ExclusivelyAsync(async () =>
    {
        if (!await AskAsync(new ChangeDialog(UiText.RestartExplorerTitle, UiText.RestartExplorerHint, UiText.Restart, [])))
            return;

        await Task.Run(shell.RestartExplorer);
        notify(new Notice(InfoBarSeverity.Success, UiText.ExplorerRestarted, ""));
    });

    /// <param name="plan">Called outside of the thread of the window.</param>
    /// <param name="readsAnew">True to plan it for the menus as they are now, and not as they were read last.</param>
    /// <returns>False when nothing was changed, for whatever reason; the user was told of it.</returns>
    public async Task<bool> MakeAsync(Func<ChangePlanner, ChangePlan> plan, bool readsAnew = false)
    {
        var isMade = false;
        await ExclusivelyAsync(async () => isMade = (!readsAnew || await ReadAnewAsync()) && await TryMakeAsync(plan));
        return isMade;
    }

    /// <returns>False when the menus could not be read. The list says so.</returns>
    private async Task<bool> ReadAnewAsync()
    {
        var before = Catalog;
        await refresh();
        return !ReferenceEquals(Catalog, before);
    }

    private async Task<bool> TryMakeAsync(Func<ChangePlanner, ChangePlan> plan)
    {
        if (Catalog is not { } catalog)
            return false;

        var planned = await Task.Run(() => plan(new ChangePlanner(registry, files, shortcuts, types, catalog)));
        if (planned.Writes.Count == 0)
        {
            notify(ChangeWording.OfWhatStays(planned) is { Length: > 0 } stays
                ? new Notice(InfoBarSeverity.Informational, UiText.NothingChanged, stays)
                : new Notice(InfoBarSeverity.Informational, UiText.NothingToChange, UiText.NothingToChangeHint));
            await refresh();
            return false;
        }

        if ((planned.NeedsAdministrator || planned.Kind is ChangeKind.Delete || planned.IsFromCopy || planned.ReachesOtherApps || planned.LeftOut.Count > 0 || planned.AlsoLost.Count > 0)
            && !await AskAsync(QuestionOf(planned, await NoteOnRightsAsync(planned.NeedsAdministrator))))
        {
            // What was told before is still there to be read.
            Remark = null;
            return false;
        }

        var change = await Task.Run(() => runner.Make(planned));
        TellAppMenusChanged(change);
        // Where the menu has an item is one place, whichever pages it is on.
        var about = planned.Items is not [var item] ? ChangeWording.NamesOf(change) : planned.Kind is ChangeKind.PutIntoMainMenu or ChangeKind.PutUnderExtensions or ChangeKind.PutRight or ChangeKind.Edit ? "" : Wording.PagesOf(item);
        await TellAsync(
            ChangeWording.Of(change, Arrangement), string.Join(Environment.NewLine, new[] { about, ChangeWording.OfWhatStays(planned) }.Where(text => text.Length > 0)), change, UiText.Undo);
        return true;
    }

    private void TellAppMenusChanged(Change change)
    {
        if (KnownAppMenus.ClassesChangedBy(change.Writes) is { Count: > 0 } classes)
            AppMenusChanged?.Invoke(this, new AppMenusChangedEventArgs(classes));
    }

    /// <summary>What the user should know before Windows asks for administrator rights; null when it will not.</summary>
    public async Task<string?> NoteOnRightsAsync(bool needsAdministrator)
    {
        if (!needsAdministrator || !willAsk())
            return null;

        return await Task.Run(isHelperProtected) ? UiText.PermissionOnce : $"{UiText.PermissionOnce}{Environment.NewLine}{Environment.NewLine}{UiText.HelperUnprotected}";
    }

    private static ChangeDialog QuestionOf(ChangePlan plan, string? note)
    {
        return new ChangeDialog(
            ChangeWording.QuestionOf(plan),
            !plan.IsOfSeveral ? ScopeOf(plan.Writes)
                : plan.IsForAllInPart ? UiText.SeveralForAllInPart
                : plan.NeedsAdministrator ? UiText.SeveralForAllUsers
                : UiText.SeveralForUser,
            ChangeWording.AnswerOf(plan.Kind),
            LinesOf(plan.Writes),
            note,
            WarningOf(plan))
        {
            ItemLines = plan.IsOfSeveral ? ChangeWording.LinesOfItems(plan) : [],
            WhatStays = ChangeWording.OfWhatStays(plan),
            StepCount = ChangeStep.Of(plan.Writes).Count,
        };
    }

    /// <summary>Whom the writes that are listed below it are for.</summary>
    private static string ScopeOf(IReadOnlyList<ChangeWrite> writes) =>
        !writes.NeedAdministrator ? UiText.ChangeForUser
        : writes.All(write => write.IsOfMachine) ? UiText.ChangeForAllUsers
        : UiText.ChangeForAllInPart;

    private static IReadOnlyList<StepLine> LinesOf(IReadOnlyList<ChangeWrite> writes)
    {
        var lines = ChangeWording.LinesOf(writes);
        return lines.Count > MostLines ? [.. lines.Take(MostLines), new StepLine(UiText.MoreSteps(lines.Count - MostLines), "", UiText.MoreStepsHint)] : lines;
    }

    private static (string Title, string Text)? WarningOf(ChangePlan plan)
    {
        var lost = plan.AlsoLost.Select(ChangeWording.Of).ToList();
        List<string> reasons = [];
        if (plan.AlsoAffected.Count > 0)
            reasons.Add(UiText.SharedClass(Wording.AffectedBy(plan)));
        if (plan.LeftOut.Count > 0)
            reasons.Add(UiText.LeavesOut(Wording.LeftOutBy(plan)));
        if (plan.Starts.Count > 0)
        {
            return (UiText.StartsTitle, string.Join(Environment.NewLine, plan.Starts.Select(ChangeWording.Of)
                .Concat(lost.Count > 0 ? ["", UiText.MoreIsLost, .. lost] : Array.Empty<string>()).Concat(reasons.Count > 0 ? ["", UiText.OtherItemsChange, .. reasons] : Array.Empty<string>())));
        }

        if (reasons.Count == 0 && lost.Count == 0)
            return null;

        // Whoever blocks an item may only want it out of the menu.
        var advice = plan.CanTurnOffInstead ? [UiText.TurnOffInstead] : Array.Empty<string>();
        return (lost.Count > 0 ? UiText.MoreIsLost : UiText.OtherItemsChange, string.Join(Environment.NewLine, lost.Concat(reasons).Concat(advice)));
    }

    /// <summary>Has the menus read anew first, so that what is told is there to be seen.</summary>
    private async Task TellAsync(string title, string message, Change change, string link)
    {
        await Task.Run(shell.AnnounceMenusChanged);
        await refresh();
        (var remark, Remark) = (Remark, null);
        Tell(title, message, change, link, remark is null ? null : await remark());
    }

    private void Tell(string title, string message, Change change, string link, Notice? remark = null)
    {
        var need = Catalog is { } catalog ? change.RestartNeedIn(catalog) : change.NeedsExplorerRestart ? RestartNeed.ForAll : RestartNeed.None;
        notify(new Notice(
            remark?.Severity ?? InfoBarSeverity.Success, title,
            string.Join(Environment.NewLine, new[] { message, ChangeWording.Of(need), remark?.Title, remark?.Message }.Where(text => text is { Length: > 0 })),
            [
                .. change.CanBeUndone ? [new ItemAction(link, "", () => ReplayAsync(change))] : Array.Empty<ItemAction>(),
                .. need is RestartNeed.None ? Array.Empty<ItemAction>() : [new ItemAction(UiText.RestartExplorer, "", RestartExplorerAsync)],
                .. remark?.Links ?? [],
            ]));
    }

    /// <returns>True when the user gave the first of the answers. False also when another dialog waits for one.</returns>
    public async Task<bool> AskAsync(ContentDialog dialog) => await AnswerToAsync(dialog) is ContentDialogResult.Primary;

    /// <returns>None also when another dialog waits for an answer.</returns>
    private async Task<ContentDialogResult> AnswerToAsync(ContentDialog dialog)
    {
        // Something dropped on the window or an answer to a notification may get here past a dialog that is open.
        if (IsAsking)
            return ContentDialogResult.None;

        // A dialog lies outside of the window's content, and follows the theme and the language of Windows unless it is told.
        (dialog.XamlRoot, dialog.RequestedTheme, dialog.Language) = (root.XamlRoot, root.ActualTheme, root.Language);
        IsAsking = true;
        root.ActualThemeChanged += OnThemeChanged;
        try
        {
            return await dialog.ShowAsync();
        }
        finally
        {
            root.ActualThemeChanged -= OnThemeChanged;
            IsAsking = false;
        }

        void OnThemeChanged(FrameworkElement sender, object args) => dialog.RequestedTheme = sender.ActualTheme;
    }

    public void TellAccessDenied() => notify(NoticeOf(new UnauthorizedAccessException()));

    public void Tell(string title, string message) => notify(new Notice(InfoBarSeverity.Informational, title, message));

    public void TellGone() => notify(new Notice(InfoBarSeverity.Error, UiText.ActionFailed, UiText.KeyGone));

    /// <summary>Does nothing while a change is under way: what is pressed twice is not meant twice.</summary>
    public async Task ExclusivelyAsync(Func<Task> action)
    {
        if (await _turn.WaitAsync(TimeSpan.Zero))
            await RunAsync(action);
    }

    /// <summary>Lets the next one have its turn in the end.</summary>
    private async Task RunAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            await refresh();
            var notice = NoticeOf(exception);
            notify(exception is ProtectedMenuException ? notice with { Links = [MenuSettings] } : notice);
        }
        finally
        {
            _turn.Release();
        }
    }

    /// <summary>Says what came of a change that failed.</summary>
    public static Notice NoticeOf(Exception exception) => exception switch
    {
        HelperException { Failure: HelperFailure.Declined } => new Notice(InfoBarSeverity.Informational, UiText.NothingChanged, UiText.RightsDeclined),
        HelperException { Failure: HelperFailure.NoRights } => new Notice(InfoBarSeverity.Error, UiText.NothingChanged, UiText.NoAdministratorRights),
        HelperException { Failure: HelperFailure.TooMuch } => new Notice(InfoBarSeverity.Error, UiText.NothingChanged, UiText.HelperTooMuch),
        HelperException { Failure: HelperFailure.Refused } => new Notice(InfoBarSeverity.Error, UiText.NothingChanged, UiText.HelperRefused),
        HelperException => new Notice(InfoBarSeverity.Error, UiText.NothingChanged, UiText.HelperUnavailable),
        IncompleteChangeException => new Notice(InfoBarSeverity.Error, UiText.ChangeIncomplete, UiText.ChangeIncompleteHint),
        CopyException => new Notice(InfoBarSeverity.Error, UiText.CopyNotRestored, ErrorWording.Of(exception)),
        DoubleClickException => new Notice(InfoBarSeverity.Warning, UiText.NothingChanged, UiText.DoubleClickWouldChange),
        ProtectedMenuException => new Notice(InfoBarSeverity.Warning, UiText.NothingChanged, UiText.OnlyInWindows),
        ChangeConflictException or KeyGoneException or UnfitFileException or SharedTemplateException => new Notice(InfoBarSeverity.Warning, UiText.NothingChanged, ErrorWording.Of(exception)),
        UnauthorizedAccessException => new Notice(InfoBarSeverity.Error, UiText.NothingChanged, UiText.AccessDenied),
        _ => new Notice(InfoBarSeverity.Error, UiText.ActionFailed, ErrorWording.Of(exception)),
    };
}
