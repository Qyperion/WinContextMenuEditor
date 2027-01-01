using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Changes;

/// <summary>Why a change stays as it is while others are undone.</summary>
public enum LeftBecause
{
    /// <summary>There is no way back from it at all.</summary>
    ItHasNoWayBack,

    /// <summary>Only Windows itself may move the switches it is about.</summary>
    WindowsKeepsIt,

    /// <summary>Something else has written to the same place since.</summary>
    ItWasChangedSince,

    /// <summary>The item is gone.</summary>
    NothingIsLeft,

    /// <summary>It is for all users, and the user wants to leave these alone.</summary>
    ItIsForAllUsers,

    /// <summary>It brought items back from a copy, and not only turned some off.</summary>
    ItIsFromACopy,

    /// <summary>It could not be written.</summary>
    ItFailed,
}

public sealed record LeftChange(Change Change, LeftBecause Because);

/// <param name="Changes">What is undone, in this order: what was done last comes first.</param>
public sealed record SeveralPlan(IReadOnlyList<Change> Changes, IReadOnlyList<LeftChange> Left)
{
    /// <summary>What the history has of those of which only a part is undone.</summary>
    public IReadOnlyDictionary<Guid, Change> Wholes { get; init; } = new Dictionary<Guid, Change>();

    public bool NeedsAdministrator => Changes.Any(change => change.Writes.NeedAdministrator);
}

/// <param name="Done">As the history has them now, in the order they were gone through.</param>
/// <param name="StoppedBy">What kept the rest from its turn; null when all had theirs.</param>
public sealed record SeveralOutcome(IReadOnlyList<Change> Done, IReadOnlyList<LeftChange> Left, Exception? StoppedBy);

/// <summary>Undoes many changes of the history at once. Each is undone by itself and stays a line of the history, so that whatever happens in the middle, the history tells the truth, and
/// a second try goes on where the first one ended.</summary>
public sealed class SeveralChanges(ChangeRunner runner, IRegistry registry, IMenuFiles files, IChangeLog log)
{
    /// <summary>What takes something out of the menus and does nothing else.</summary>
    private static readonly HashSet<ChangeKind> OfTurningOff =
    [
        ChangeKind.TurnOff, ChangeKind.TurnOffForAllUsers, ChangeKind.TurnOffAgain, ChangeKind.Block, ChangeKind.BlockForAllUsers, ChangeKind.Delete, ChangeKind.HideDrives, ChangeKind.HideStore, ChangeKind.SwitchOff,
        ChangeKind.ShowOnlyWithShift,
    ];

    /// <summary>Plans to undo a change and all that was done after it.</summary>
    /// <param name="ofAllUsers">False to leave what takes the rights of an administrator.</param>
    /// <exception cref="UnauthorizedAccessException"/>
    public SeveralPlan PlanSince(Change change, bool ofAllUsers)
    {
        ArgumentNullException.ThrowIfNull(change);

        // An older change that was made again after this one is below it in the history, but did its work later.
        var above = log.Read().Changes.TakeWhile(other => other.Id != change.Id).Select(other => other.Id).ToHashSet();
        var saved = LastFirst();
        var since = saved.FindIndex(other => other.Id == change.Id);
        return PlanOn(saved.Where((other, index) => index <= since || above.Contains(other.Id)), ofAllUsers).Plan;
    }

    /// <summary>Plans to bring back what the user has turned off or deleted of other programs, for when this app goes. What they made with it is no part of that, and neither is what they had
    /// cleared away because its program was gone.</summary>
    /// <param name="reader">That of the menus as they are.</param>
    /// <inheritdoc cref="PlanSince"/>
    public SeveralPlan PlanTurnedOff(MenuCatalogReader reader, bool ofAllUsers)
    {
        ArgumentNullException.ThrowIfNull(reader);

        var saved = LastFirst();
        List<LeftChange> copies = [.. saved.Where(change => change.Kind is ChangeKind.Restore).Select(change => new LeftChange(change, LeftBecause.ItIsFromACopy))];
        List<Change> wanted = [.. saved.Where(change => OfTurningOff.Contains(change.Kind)).Select(change => Without(change, IsOwn)).OfType<Change>()];
        var (plan, back, backFiles) = PlanOn(wanted, ofAllUsers, skipsWhatIsSo: true);
        if (wanted.Exists(change => change.Kind is ChangeKind.Delete))
        {
            // The history does not say why something was deleted. Back in the menus, a leftover is one again.
            var gone = reader.Over(back, backFiles, isTrusted: true).Read(new CatalogScope(HasAllTypes: true)).AllItems.Where(item => Leftovers.ReasonOf(item) is not null).ToList();
            var keys = gone.SelectMany(item => new[] { item.RegisteredIn, (item as ClassicMenuItem)?.OtherHiveKey }).OfType<RegistryLocation>().ToList();
            var paths = gone.OfType<FileItem>().Select(item => item.File).ToHashSet();
            bool IsOfGone(ChangeWrite write) => write switch
            {
                RegistryWrite { Key: var key } => keys.Exists(other => MenuKeys.IsAtOrIn(key, other)),
                FileWrite { File: var file } => paths.Contains(file),
                _ => false,
            };
            if (gone.Count > 0)
                plan = PlanOn(wanted.Select(change => change.Kind is ChangeKind.Delete ? Without(change, IsOfGone) : change).OfType<Change>(), ofAllUsers, skipsWhatIsSo: true).Plan;
        }

        return plan with
        {
            Left = [.. plan.Left, .. copies],
            Wholes = plan.Changes.Join(saved, change => change.Id, whole => whole.Id, (change, whole) => (change, whole)).Where(pair => pair.change.Writes.Count < pair.whole.Writes.Count).ToDictionary(pair => pair.whole.Id, pair => pair.whole),
        };
    }

    /// <summary>Undoes them, or makes them again when they are undone, one after another. One that cannot be is left out, and the next has its turn.</summary>
    /// <param name="next">Called before each of them with its place in the list.</param>
    /// <param name="wholes">See <see cref="SeveralPlan.Wholes"/>.</param>
    /// <exception cref="HelperException">The user did not give the rights: nothing was written.</exception>
    public SeveralOutcome Run(IReadOnlyList<Change> changes, Action<int> next, IReadOnlyDictionary<Guid, Change>? wholes = null)
    {
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(next);

        if (changes.Any(change => change.Writes.NeedAdministrator))
            runner.AskForRights();

        List<Change> done = [];
        List<LeftChange> left = [];
        for (var index = 0; index < changes.Count; index++)
        {
            var change = changes[index];
            next(index);
            try
            {
                var replay = runner.Plan(change);
                if (ReasonOf(replay) is { } reason)
                    left.Add(new LeftChange(change, reason));
                else
                    done.Add(runner.Run(replay, wholes?.GetValueOrDefault(change.Id)));
            }
            catch (ProtectedMenuException)
            {
                left.Add(new LeftChange(change, LeftBecause.WindowsKeepsIt));
            }
            catch (Exception exception) when (exception is IncompleteChangeException or HelperException { Failure: not (HelperFailure.Refused or HelperFailure.TooMuch) })
            {
                return new SeveralOutcome(done, left, exception);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                left.Add(new LeftChange(change, LeftBecause.ItFailed));
            }
        }

        return new SeveralOutcome(done, left, StoppedBy: null);
    }

    /// <summary>What is not undone yet.</summary>
    private List<Change> LastFirst() => [.. log.ReadSavedSince(DateTimeOffset.MinValue).Where(change => change.State is not ChangeState.Undone).Reverse()];

    /// <summary>Goes through them on a draft: each finds what the ones before it have left.</summary>
    /// <param name="skipsWhatIsSo">True to say nothing of a change that would find everything done, such as one of an item that was turned on again by hand.</param>
    private (SeveralPlan Plan, IRegistry Registry, IMenuFiles Files) PlanOn(IEnumerable<Change> changes, bool ofAllUsers, bool skipsWhatIsSo = false)
    {
        var (draft, draftOfFiles) = (new RegistryDraft(registry), new FilesDraft(files));
        var writer = new ChangeWriter(draft, draftOfFiles);
        List<Change> wanted = [];
        List<LeftChange> left = [];
        foreach (var change in changes)
        {
            if (!change.CanBeUndone)
            {
                left.Add(new LeftChange(change, LeftBecause.ItHasNoWayBack));
                continue;
            }

            if (!ofAllUsers && change.Writes.NeedAdministrator)
            {
                left.Add(new LeftChange(change, LeftBecause.ItIsForAllUsers));
                continue;
            }

            try
            {
                var replay = ChangeRunner.Plan(change, draft, draftOfFiles);
                if (ReasonOf(replay) is { } reason)
                {
                    left.Add(new LeftChange(change, reason));
                    continue;
                }

                writer.Write(replay.Writes);
                if (replay.Writes.Count > 0 || !skipsWhatIsSo)
                    wanted.Add(change);
            }
            catch (ProtectedMenuException)
            {
                left.Add(new LeftChange(change, LeftBecause.WindowsKeepsIt));
            }
        }

        return (new SeveralPlan(wanted, left), draft, draftOfFiles);
    }

    private static LeftBecause? ReasonOf(Replay replay) => replay.Overwrites ? LeftBecause.ItWasChangedSince : replay.IsOfNothing ? LeftBecause.NothingIsLeft : null;

    /// <returns>Null when nothing else is in it.</returns>
    private static Change? Without(Change change, Func<ChangeWrite, bool> isLeftOut) =>
        change.Writes.Where(write => !isLeftOut(write)).ToList() is { Count: > 0 } rest ? rest.Count == change.Writes.Count ? change : change with { Writes = rest } : null;

    /// <summary>True for a write to what the user made with this app.</summary>
    private static bool IsOwn(ChangeWrite write) => write is RegistryWrite { Key: var key }
        && (MenuKeys.IsAtOrIn(key, RegistryLocation.ModernMenu) || key.Path.Split('\\').Any(name => name.StartsWith(OwnCommand.KeyPrefix, StringComparison.OrdinalIgnoreCase)));
}
