using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Application.Settings;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Removal;

/// <summary>What the app keeps on the computer outside of its folder: the user's commands in the menus, the history of changes, what it has
/// seen in the menus, the settings, the icons of apps for the commands, the package for the modern menu, and the icon that starts with every sign-in.
/// All of it is of one user, but for the commands made for all.</summary>
/// <remarks>What the user turned off or deleted of other programs stays as it is: it is how the user wants the menus. So do shortcuts
/// under "Send to" and Win+X and the programs of "Open with", which are theirs and need no app.</remarks>
public sealed class OwnData(
    MenuCatalogReader reader, IRegistry registry, IMenuFiles files, ChangeRunner runner, IChangeLog log, ISeenMenus seen, ISettingsStore settings, IAppIcons appIcons, IMenuPackage package, IWatchIcon icon)
{
    private static readonly RegistryLocation Folder = RegistryLocation.ModernMenu.Parent!; // in the hive, not at its root

    private readonly SeveralChanges _several = new(runner, registry, files, log);

    /// <summary>Plans to undo what the user has turned off or deleted, for those who want that before the history goes.</summary>
    /// <inheritdoc cref="SeveralChanges.PlanTurnedOff"/>
    public SeveralPlan PlanToBringBack(bool ofAllUsers) => _several.PlanTurnedOff(reader, ofAllUsers);

    /// <summary>Undoes it. A plan of what is to be removed has to be made anew after that: it may be about the same keys.</summary>
    /// <inheritdoc cref="SeveralChanges.Run"/>
    public SeveralOutcome BringBack(SeveralPlan plan, Action<int> next)
    {
        ArgumentNullException.ThrowIfNull(plan);

        return _several.Run(plan.Changes, next, plan.Wholes);
    }

    /// <summary>Lists what is deleted from the menus with the data. It takes noticeable time: not for the thread of a window.</summary>
    /// <param name="ofAllUsers">False to leave the commands made for all users, which takes no administrator rights.</param>
    /// <exception cref="UnauthorizedAccessException"/>
    public ChangePlan Plan(bool ofAllUsers)
    {
        var catalog = reader.Read();
        var writes = new WriteList(registry, files);
        List<MenuItem> items =
        [
            .. catalog.OwnCommands.Where(own => ofAllUsers || own.Key.Hive is Hive.CurrentUser),
            .. catalog.Items.OfType<NewFileItem>().Where(item => CopyKeys.IsOwnClass(item.Class) && item.Keys.All(key => key.Hive is Hive.CurrentUser)),
        ];
        foreach (var verb in items.SelectMany(item => item.Parts).OfType<ShellVerb>())
        {
            // One of all users where the helper writes nothing was not made here, whatever its name.
            foreach (var key in new[] { verb.Key, verb.OtherHiveKey }.OfType<RegistryLocation>().Where(key => key.Hive is Hive.CurrentUser || (ofAllUsers && MenuKeys.HoldsItem(key))))
                writes.Delete(key);

            // Whoever keeps those for all users keeps them turned off as well.
            if (verb.Key.Hive is Hive.LocalMachine && registry.Read(verb.Key) is not null && writes.Registry.Read(verb.Key) is null)
                UserMarks.TakeAwayOfGone(writes, verb.Key);
        }

        foreach (var file in items.OfType<NewFileItem>())
            NewFilePlanner.Delete(writes, file);

        // The commands of the modern menu, with the name of the submenu they share and their place among those of apps.
        writes.Delete(Folder);
        ArrangedMenu.ForgetOwn(writes);
        NewFileOrder.Release(writes);
        DeleteEmptyFolders(writes, items.Exists(item => item.IsOfAllUsers));
        return new ChangePlan(ChangeKind.Delete, OwnPackage.Name, items, writes.Writes, AlsoAffected: []) { IsForRemoval = true };
    }

    /// <summary>Makes the plan, takes the package out and forgets the history and the rest, in this order: as long as something is
    /// left in the menus, there is a history to undo it by.</summary>
    /// <remarks>Fails as <see cref="ChangeRunner"/>, <see cref="IMenuPackage"/> and <see cref="IWatchIcon"/> do. It can be called again then, with a new plan: what
    /// the old one names may be gone from the menus.</remarks>
    public void Remove(ChangePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);

        if (plan.Writes.Count > 0)
            runner.Make(plan);
        package.Remove();

        // As long as it is there it looks at what changes, and keeps what it sees.
        icon.Remove();
        log.Clear();
        seen.Clear();
        settings.Clear();
        appIcons.Clear();
    }

    /// <summary>A place that had no key of its own got one with the first command there. Only the history knows of these.</summary>
    /// <param name="ofAllUsers">False when there is nothing else to be written for them: nobody is asked for rights for an empty key.</param>
    private void DeleteEmptyFolders(WriteList writes, bool ofAllUsers)
    {
        var made = log.Read().Changes.SelectMany(change => change.Writes).OfType<KeyWrite>()
            .Where(write => write is { Before: null, After.IsEmpty: true } && (ofAllUsers || !write.IsOfMachine))
            .DistinctBy(write => write.Key.ToString(), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(write => write.Key.Path.Length);
        foreach (var write in made.Where(write => writes.Holds(write)))
            writes.Add(write.Reversed);
    }
}
