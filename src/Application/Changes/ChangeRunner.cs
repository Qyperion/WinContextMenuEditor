using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Application.Changes;

/// <summary>Makes changes and undoes them. Every change is recorded before the first write: whatever happens later, there is
/// something to undo it by.</summary>
/// <remarks>Each method that writes fails as <see cref="IChangeWriter.Write"/> does. After an
/// <see cref="IncompleteChangeException"/> the change stays in the history as started, and undoing it finishes the way back.</remarks>
/// <param name="ofUser">Writes to the hive and the files of the user.</param>
/// <param name="ofAllUsers">Writes to the hive of the machine.</param>
public sealed class ChangeRunner(IRegistry registry, IMenuFiles files, IChangeWriter ofUser, IChangeWriter ofAllUsers, IChangeLog log, TimeProvider clock)
{
    /// <exception cref="DoubleClickException">A double-click would do something else after it.</exception>
    /// <exception cref="ProtectedMenuException"/>
    public Change Make(ChangePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);

        if (plan.Writes.Any(ArrangedMenu.MovesSwitch) && new ArrangedMenu(registry).IsProtected)
            throw new ProtectedMenuException();
        if (!plan.IsForRemoval && !DoubleClick.IsKept(registry, plan.Writes))
            throw new DoubleClickException();

        var change = plan.ToKeep(Guid.NewGuid(), clock.GetLocalNow());
        log.Save(change);
        try
        {
            Write(change.Writes);
        }
        catch (Exception exception) when (exception is not IncompleteChangeException || Plan(change).Writes.Count == 0)
        {
            Record(() => log.Remove(change.Id));
            throw;
        }

        var made = change with { State = ChangeState.Done };
        Record(() => log.Save(made));
        return made;
    }

    /// <summary>Finds out what it takes to undo the change, or to make it again when it is undone.</summary>
    /// <exception cref="ProtectedMenuException">The change is about nothing else than switches Windows protects by now.</exception>
    /// <exception cref="UnauthorizedAccessException"/>
    public Replay Plan(Change change) => Plan(change, registry, files);

    /// <summary>The same for a registry and files as they would be.</summary>
    internal static Replay Plan(Change change, IRegistry registry, IMenuFiles files)
    {
        ArgumentNullException.ThrowIfNull(change);

        var leavesSwitches = change.Writes.Any(ArrangedMenu.IsOfSwitches) && new ArrangedMenu(registry).IsProtected;
        if (leavesSwitches && change.Writes.All(ArrangedMenu.IsOfSwitches))
            throw new ProtectedMenuException();

        var isUndone = change.State is ChangeState.Undone;
        var writes = new WriteList(registry, files);
        List<string> conflicts = [];
        List<ChangeWrite> made = [];
        var (overwrites, isWithoutItem) = (false, false);
        foreach (var recorded in (isUndone ? change.Writes : change.Writes.Reversed).Where(write => !leavesSwitches || !ArrangedMenu.IsOfSwitches(write)))
        {
            // Other changes may have been made to the rest of the same number.
            var write = recorded is ValueWrite { Part: not null } value ? value.From(writes.Registry.Read(value.Key)?.Values.GetValueOrDefault(value.Name)) : StoredCommand.KeepingClass(ArrangedMenu.WithoutBreaking(recorded));
            if (writes.Holds(write) || IsOfSharedFolder(write, writes))
            {
                made.Add(write);
                continue;
            }

            var isOther = !writes.Holds(write.Reversed);
            if (isOther)
                conflicts.Add(write.Place);

            if (IsOfItemThatIsGone(write, writes.Registry))
            {
                isWithoutItem = true;
                continue;
            }

            overwrites |= isOther;

            // Once this app wrote nothing but the mark. Taken away under a class that was dashed since, it would leave a command without a name.
            var before = writes.Writes.Count;
            if (write is ValueWrite { After: null } gone && VerbMarks.IsByFeature(gone.Name)
                && (string.Equals(gone.Name, VerbMarks.HideByFeature, StringComparison.OrdinalIgnoreCase) || MergedKey.Read(writes.Registry, gone.Key.Path).Number(VerbMarks.HideByFeature) != VerbMarks.HiddenFeature))
            {
                StoredCommand.NameClass(writes, gone.Key);
            }

            Reach(writes, write);
            made.AddRange(writes.Writes.Skip(before));
        }

        if (isUndone && change.Kind is ChangeKind.TurnOff or ChangeKind.TurnOffForAllUsers or ChangeKind.TurnOffAgain)
            made.AddRange(Complete(change, writes));

        return new Replay(change, writes.Writes, [.. conflicts.Distinct()], change with
        {
            State = isUndone ? ChangeState.Done : ChangeState.Undone,
            Writes = isUndone ? made : made.Reversed,
        })
        {
            LeavesSwitches = leavesSwitches,
            Overwrites = overwrites,
            IsOfNothing = isWithoutItem && writes.Writes.Count == 0,
        };
    }

    /// <summary>Made again, a change that turns something off has to do what it says: by itself the mark hides nothing of what a class makes. One that found the mark there wrote only the
    /// dash, and that alone leaves a command without a name. What only brings a mark along, as a copy may, says nothing of that.</summary>
    /// <returns>What is written for it.</returns>
    private static IEnumerable<ChangeWrite> Complete(Change change, WriteList writes)
    {
        var before = writes.Writes.Count;
        foreach (var half in change.Writes.OfType<ValueWrite>().Where(write => ((write.After is not null && VerbMarks.IsByFeature(write.Name)) || StoredCommand.IsDash(write)) && writes.Registry.Read(write.Key) is not null))
            StoredCommand.Complete(writes, half.Key);
        return [.. writes.Writes.Skip(before)];
    }

    /// <summary>Has Windows ask for the rights that writes for all users take, before anything is written. Nothing is written by this.</summary>
    public void AskForRights() => ofAllUsers.Write([]);

    /// <param name="whole">What the history has, when the replay is only about a part of that; null otherwise. It stays as it is then: the rest can still be undone, and what is undone
    /// already takes nothing when it is undone once more.</param>
    public Change Run(Replay replay, Change? whole = null)
    {
        ArgumentNullException.ThrowIfNull(replay);

        var savedAt = log.SavedAt(replay.Change.Id);
        log.Save((whole ?? replay.Result) with { State = ChangeState.Started });
        try
        {
            Write(replay.Writes);
        }
        catch (Exception exception) when (exception is not IncompleteChangeException)
        {
            Record(() => log.Save(whole ?? replay.Change, savedAt));
            throw;
        }

        Record(() => log.Save(whole ?? replay.Result, whole is null ? null : savedAt));
        return whole ?? replay.Result;
    }

    /// <summary>A folder that was made for one item may hold others by now: it is there for them too.</summary>
    private static bool IsOfSharedFolder(ChangeWrite write, WriteList writes) => write switch
    {
        KeyWrite key => (key.Before ?? key.After) is { IsEmpty: true } && RegistryTree.Read(writes.Registry, key.Key) is { IsEmpty: false },
        GroupWrite { After: null, Group: var group } => writes.Files.FilesIn(group.Folder, group.Name).Count > 0,
        GroupWrite { Group: var group } => writes.Files.ReadGroup(group) is not null,
        _ => false,
    };

    /// <summary>Without its key a value would only leave a key behind that is no item. The list of blocked classes is no item: it
    /// comes and goes with what is in it, and so do the keys an app keeps its settings in and those of the switches of Windows.</summary>
    private static bool IsOfItemThatIsGone(ChangeWrite write, IRegistry registry) =>
        write is ValueWrite { Key.IsBlockedClasses: false, Part: null or { Missing: null } } or RightsWrite && !ArrangedMenu.IsOfSwitches(write) && registry.Read(((RegistryWrite)write).Key) is null;

    /// <summary>Brings the registry or the file to where the write leads, whatever is there now.</summary>
    private static void Reach(WriteList writes, ChangeWrite write)
    {
        switch (write)
        {
            case ValueWrite value:
                writes.Set(value.Key, value.Name, value.After, value.Part);
                break;
            case RightsWrite rights:
                writes.SetRights(rights.Key, rights.After);
                break;
            case FileWrite file:
                writes.Set(file.File, file.After);
                break;
            case KeyWrite { After: { } tree } key:
                writes.Put(key.Key, tree);
                break;
            case GroupWrite group:
                writes.Add(group with { Before = writes.Files.ReadGroup(group.Group) });
                break;
            // By now a folder made for an item has the rights of the place it lies in. The helper takes no folder with rights, so
            // it is deleted as the change made it.
            case KeyWrite when writes.Holds(write.Reversed):
                writes.Add(write);
                break;
            case KeyWrite key:
                writes.Delete(key.Key);
                break;
        }
    }

    /// <summary>The writes for all users come first: they may be refused, and then nothing is changed yet.</summary>
    private void Write(IReadOnlyList<ChangeWrite> writes)
    {
        var (machine, user) = (writes.Where(write => write.IsOfMachine).ToList(), writes.Where(write => !write.IsOfMachine).ToList());
        if (machine.Count > 0)
            ofAllUsers.Write(machine);
        if (user.Count == 0)
            return;

        try
        {
            ofUser.Write(user);
        }
        catch (Exception exception) when (machine.Count > 0 && exception is not IncompleteChangeException)
        {
            try
            {
                ofAllUsers.Write(machine.Reversed);
            }
            catch (Exception stuck) when (stuck is IOException or UnauthorizedAccessException)
            {
                throw new IncompleteChangeException($"{exception.Message} {stuck.Message}", exception);
            }

            throw;
        }
    }

    /// <summary>What there is is settled by now. A record that could not be brought up to date says that the change was
    /// not finished, and still undoes it: a lesser evil than to call a change a failure that was made.</summary>
    private static void Record(Action save)
    {
        try
        {
            save();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
