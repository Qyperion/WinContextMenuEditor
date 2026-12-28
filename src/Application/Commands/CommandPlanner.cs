using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Commands;

/// <summary>Turns what the user makes of commands into writes.</summary>
/// <remarks>What it is given are the keys of one command, in the classic menu one for each place it is shown for, and one in the
/// modern menu: all of them are changed alike.
/// Each method fails as those of <see cref="ChangePlanner"/> do.</remarks>
public sealed class CommandPlanner(IRegistry registry)
{
    /// <summary>Makes a name for the keys of a new command that no other command has.</summary>
    public static string NewKeyName(MenuDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);

        return $"{OwnCommand.KeyPrefix}{draft.KeyName}.{Guid.NewGuid().ToString("N")[..8]}";
    }

    public static CommandKey KeyIn(MenuPlace place, Hive hive, string name)
    {
        ArgumentNullException.ThrowIfNull(place);

        return new CommandKey(place, new RegistryLocation(hive, $@"{RegistryLocation.Classes}\{place.ClassKey}\shell\{name}"));
    }

    /// <summary>The key of a command in the modern menu, by the name it has in the classic one.</summary>
    public static CommandKey ModernKey(string name) => new(Place: null, RegistryLocation.ModernCommands.Child(name));

    /// <summary>All keys of a new command.</summary>
    /// <param name="hive">That of the classic menu. The modern menu is each user's own.</param>
    public static IReadOnlyList<CommandKey> KeysIn(CommandMenus menus, IReadOnlyList<MenuPlace> places, Hive hive, string name) =>
    [
        .. menus.HasFlag(CommandMenus.Classic) ? places.Select(place => KeyIn(place, hive, name)) : [],
        .. menus.HasFlag(CommandMenus.Modern) ? [ModernKey(name)] : Array.Empty<CommandKey>(),
    ];

    /// <param name="keyName">The name of its keys. A command that has it already is replaced.</param>
    public ChangePlan Add(MenuDraft draft, IReadOnlyList<MenuPlace> places, Hive hive, string keyName, CommandMenus menus = CommandMenus.Classic)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(places);

        var writes = new WriteList(registry);
        foreach (var key in KeysIn(menus, places, hive, keyName))
            writes.Put(key.Location, Placed(writes, key, draft.ToTree(key.Place, registry), places));

        return Plan(ChangeKind.Add, draft.Subject, writes);
    }

    /// <param name="before">The settings the user was shown. Only what differs from them is written.</param>
    /// <param name="places">Where a command of the user is shown from now on; null to leave it as it is.</param>
    /// <param name="menus">The menus it is in from now on; null to leave it in those it is in.</param>
    /// <param name="item">The item the user has read of; null for an entry of a submenu.</param>
    /// <exception cref="ChangeConflictException">The command is gone.</exception>
    public ChangePlan Edit(
        IReadOnlyList<CommandKey> keys, CommandSettings before, CommandSettings after, IReadOnlyList<MenuPlace>? places = null, CommandMenus? menus = null, MenuItem? item = null)
    {
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        // One that was deleted meanwhile would come back with no more than what is changed here.
        if (keys.FirstOrDefault(key => registry.Read(key.Location) is null) is { } gone)
            throw new ChangeConflictException(gone.Location.ToString());

        var writes = new WriteList(registry);
        foreach (var key in keys)
            CommandValues.Write(writes, key, before, after);

        if (places is not null && keys is [var first, ..])
            Arrange(writes, keys, KeysIn(menus ?? CommandKey.MenusOf(keys), places, first.Location.Hive, first.Location.Name), after, places);

        // Its key may have a name that says nothing, and then the user knows it by another one.
        return item is not null && after.Name == before.Name ? new ChangePlan(ChangeKind.Edit, item.Name, [item], writes.Writes, AlsoAffected: [])
            : Plan(ChangeKind.Edit, MenuText.Shown(MenuText.ToStore(after.Name)), writes);
    }

    /// <summary>Makes another command like this one, in the same places and menus.</summary>
    /// <param name="keys">Those of a command of the user.</param>
    /// <param name="name">As the user would write it; see <see cref="CommandSettings.Name"/>.</param>
    /// <param name="keyName">The name of the new keys.</param>
    /// <exception cref="ChangeConflictException">The command is gone.</exception>
    public ChangePlan Duplicate(IReadOnlyList<CommandKey> keys, string name, string keyName)
    {
        ArgumentNullException.ThrowIfNull(keys);

        var writes = new WriteList(registry);
        foreach (var key in keys)
        {
            var tree = RegistryTree.Read(registry, key.Location) ?? throw new ChangeConflictException(key.Location.ToString());

            // Where the first came from is said by the first alone: what becomes of this one is not known yet.
            string[] own = key.IsModern ? ["MUIVerb", CommandValues.Order, CommandValues.TakenFrom] : ["MUIVerb"];
            var values = tree.Values.Where(value => !own.Contains(value.Name, EntryNames.Order)).Append(new NamedValue("MUIVerb", RegistryValue.OfText(MenuText.ToStore(name))));
            if (key.IsModern)
                values = values.Append(new NamedValue(CommandValues.Order, RegistryValue.OfNumber(SubmenuFolder.OfModernMenuItself.NextNumber(writes.Registry))));

            var copy = key.Location.Parent!.Child(keyName);
            writes.Put(copy, tree.WithoutRights with { Values = [.. values] });
            if (key.Location.Hive is Hive.LocalMachine && UserMarks.AreAt(registry, key.Location))
                UserMarks.Add(writes, copy);
        }

        return Plan(ChangeKind.Add, MenuText.Shown(MenuText.ToStore(name)), writes);
    }

    /// <param name="submenu">The keys of the submenu.</param>
    /// <param name="index">The place among the entries that are there.</param>
    public ChangePlan AddEntry(IReadOnlyList<CommandKey> submenu, MenuDraft draft, int index)
    {
        ArgumentNullException.ThrowIfNull(submenu);
        ArgumentNullException.ThrowIfNull(draft);

        var writes = new WriteList(registry);
        foreach (var (key, folder) in FoldersOf(submenu))
        {
            var names = folder.NamesIn(writes.Registry).ToList();
            var at = Math.Clamp(index, 0, names.Count);
            if (folder.IsList)
            {
                names.Insert(at, draft switch
                {
                    StoreCommandDraft command => command.Name,
                    SeparatorDraft => SubmenuFolder.SeparatorName,
                    _ => throw new ArgumentException("A list holds only names of the commands of Windows.", nameof(draft)),
                });
                writes.Set(folder.Location, CommandValues.SubCommands, SubmenuFolder.ListOf(names));
                continue;
            }

            names.Insert(at, draft.KeyName);
            writes.Put(folder.Location.Child(Arrange(writes, folder.Location, names, at, isNew: true)), draft.ToTree(key.Place, registry));
        }

        return Plan(ChangeKind.Add, draft.Subject, writes);
    }

    /// <param name="keyName">See <see cref="SubmenuEntry.KeyName"/>: by its place alone it might be another entry by now.</param>
    /// <param name="subject">What the entry is called; empty for a separator.</param>
    /// <exception cref="ChangeConflictException">The entry is no longer there.</exception>
    public ChangePlan MoveEntry(IReadOnlyList<CommandKey> submenu, int from, int to, string keyName, string subject)
    {
        ArgumentNullException.ThrowIfNull(submenu);

        var writes = new WriteList(registry);
        foreach (var (folder, names, at) in FoldersWith(submenu, from, keyName))
        {
            var place = at + to - from;
            if (place < 0 || place >= names.Count || place == at)
                continue;

            var name = names[at];
            names.RemoveAt(at);
            names.Insert(place, name);
            if (folder.IsList)
                writes.Set(folder.Location, CommandValues.SubCommands, SubmenuFolder.ListOf(names));
            else if (folder.IsOfModernMenu)
                folder.Arrange(writes, names, place);
            else
                Arrange(writes, folder.Location, names, place, isNew: false);
        }

        return Plan(ChangeKind.Move, subject, writes);
    }

    /// <param name="keyName">See <see cref="MoveEntry"/>.</param>
    /// <param name="subject">See <see cref="MoveEntry"/>.</param>
    /// <exception cref="ChangeConflictException">The entry is no longer there.</exception>
    public ChangePlan DeleteEntry(IReadOnlyList<CommandKey> submenu, int index, string keyName, string subject)
    {
        ArgumentNullException.ThrowIfNull(submenu);

        var writes = new WriteList(registry);
        foreach (var (folder, names, at) in FoldersWith(submenu, index, keyName))
        {
            if (!folder.IsList)
            {
                writes.Delete(folder.Location.Child(names[at]));
                continue;
            }

            names.RemoveAt(at);
            writes.Set(folder.Location, CommandValues.SubCommands, SubmenuFolder.ListOf(names));
        }

        return Plan(ChangeKind.Delete, subject, writes);
    }

    /// <param name="keyName">See <see cref="MoveEntry"/>. An entry of a list is no key of the submenu and stays as it is.</param>
    /// <exception cref="ChangeConflictException">The entry is no longer there.</exception>
    public ChangePlan SwitchEntry(IReadOnlyList<CommandKey> submenu, int index, string keyName, string subject, bool isOn)
    {
        ArgumentNullException.ThrowIfNull(submenu);

        var writes = new WriteList(registry);
        foreach (var (folder, names, at) in FoldersWith(submenu, index, keyName).Where(found => !found.Folder.IsList))
        {
            if (isOn != (folder.MarksOf(writes.Registry, names[at]).Count == 0))
                folder.Switch(writes, names[at], isOn);
        }

        return Plan(isOn ? ChangeKind.TurnOn : ChangeKind.TurnOff, subject, writes);
    }

    private static ChangePlan Plan(ChangeKind kind, string subject, WriteList writes) => new(kind, subject, Items: [], writes.Writes, AlsoAffected: []);

    /// <summary>Gives the keys the names that put them into the order.</summary>
    /// <param name="wanted">The names in the wanted order.</param>
    /// <param name="moved">The entry that is out of place; when it is new, there is no key of it yet.</param>
    /// <returns>The name for the moved one.</returns>
    private static string Arrange(WriteList writes, RegistryLocation folder, List<string> wanted, int moved, bool isNew)
    {
        if (!EntryNames.CanArrange(wanted))
            throw new ArgumentException("The names of these entries cannot be changed.", nameof(wanted));

        var names = EntryNames.Arrange(wanted, moved);
        for (var index = 0; index < names.Count; index++)
        {
            if (!isNew || index != moved)
                writes.Move(folder.Child(wanted[index]), folder.Child(names[index]));
        }

        return names[moved];
    }

    /// <summary>Makes the keys of a command that are missing, each as a copy of one that is there, and deletes those it no longer
    /// needs.</summary>
    /// <param name="settings">What the keys that are there hold by now.</param>
    private void Arrange(
        WriteList writes, IReadOnlyList<CommandKey> keys, IReadOnlyList<CommandKey> wanted, CommandSettings settings, IReadOnlyList<MenuPlace> places)
    {
        List<(CommandKey Key, RegistryTree Tree)> made = [];
        var isHidden = keys.Where(key => key.Location.Hive is Hive.LocalMachine).ToList() is [_, ..] ofAll && ofAll.TrueForAll(key => UserMarks.AreAt(registry, key.Location));
        foreach (var key in wanted.Except(keys))
        {
            // Within one menu a copy keeps what this app knows nothing of. The other menu knows nothing of it either.
            var source = keys.FirstOrDefault(other => other.IsModern == key.IsModern);
            made.Add((key, source is not null && RegistryTree.Read(writes.Registry, source.Location) is { } tree
                ? CommandValues.Over(MadeFor(key.Place, tree.WithoutRights), settings, key.Place)
                : WithMark(
                    MadeForOtherMenu(writes.Registry, keys[0].Location, key.Place, settings),
                    keys.All(other => IsOff(writes.Registry, other)) ? (key.IsModern ? CommandValues.TurnedOff : VerbMarks.ForPrograms, RegistryValue.OfText("")) : null)));
        }

        foreach (var key in keys.Except(wanted))
        {
            writes.Delete(key.Location);
            if (key.Location.Hive is Hive.LocalMachine)
                UserMarks.TakeAwayOfGone(writes, key.Location);
        }

        foreach (var (key, tree) in made)
        {
            writes.Put(key.Location, Placed(writes, key, tree, places));
            if (isHidden && key.Location.Hive is Hive.LocalMachine)
                UserMarks.Add(writes, key.Location);
        }

        foreach (var key in keys.Intersect(wanted).Where(key => key.IsModern))
            writes.Set(key.Location, CommandValues.Places, CommandValues.Of(places));
    }

    /// <summary>In the modern menu a command holds its places and its number, since it has but one key.</summary>
    private static RegistryTree Placed(WriteList writes, CommandKey key, RegistryTree tree, IReadOnlyList<MenuPlace> places)
    {
        if (!key.IsModern)
            return tree;

        var number = SubmenuFolder.OfModernMenuItself.NextNumber(writes.Registry);
        return tree with
        {
            Values = [.. tree.Values, new NamedValue(CommandValues.Places, CommandValues.Of(places)), new NamedValue(CommandValues.Order, RegistryValue.OfNumber(number))],
        };
    }

    /// <summary>A command or a submenu as the other menu keeps it. The entries keep their names, by which those of both menus are found
    /// together.</summary>
    /// <param name="settings">Null for those the key holds.</param>
    private static RegistryTree MadeForOtherMenu(IRegistry registry, RegistryLocation from, MenuPlace? place, CommandSettings? settings = null)
    {
        var key = MergedKey.Read(registry, from.Path);
        settings ??= CommandValues.Read(key);
        if (CommandReader.IsSubmenu(key) && SubmenuFolder.Of(registry, from) is { IsList: false } folder)
        {
            var entries = folder.NamesIn(registry).Select(name => (Name: name, Tree: MadeForOtherMenu(registry, folder.Location.Child(name), place)))
                .Select(entry => new NamedTree(entry.Name, folder.MarksOf(registry, entry.Name).Count == 0 ? entry.Tree : SubmenuFolder.TurnedOff(entry.Tree, isForLibrary: place is null)));
            return new RegistryTree(
                [.. CommandValues.Stored(settings, place), new NamedValue(CommandValues.SubCommands, RegistryValue.OfText(""))],
                [new NamedTree("shell", new RegistryTree([], [.. entries]))]);
        }

        // A separator, or a command that a class of Windows runs: there is nothing in it that is not the same in both.
        return settings.Line.Program.Length == 0
            ? StoredCommand.TurnedOn((RegistryTree.Read(registry, from) ?? RegistryTree.Empty).WithoutRights)
            : new CommandDraft(settings).ToTree(place, registry);
    }

    private static bool IsOff(IRegistry registry, CommandKey command) =>
        MergedKey.Read(registry, command.Location.Path) is var key && command.IsModern ? key.Has(CommandValues.TurnedOff) : VerbMarks.Of(key).Count > 0;

    /// <param name="mark">Turns the command off in its menu; null for one that is on.</param>
    private static RegistryTree WithMark(RegistryTree tree, (string Name, RegistryValue Value)? mark) =>
        mark is not var (name, value) ? tree : tree with { Values = [.. tree.Values.Where(other => !EntryNames.Order.Equals(other.Name, name)), new NamedValue(name, value)] };

    /// <summary>The same command for another place: only what it is started by is not the same everywhere.</summary>
    private static RegistryTree MadeFor(MenuPlace? place, RegistryTree tree) => tree with
    {
        SubKeys = [.. tree.SubKeys.Select(key => new NamedTree(key.Name, EntryNames.Order.Equals(key.Name, CommandValues.Command)
            ? key.Tree with { Values = [.. key.Tree.Values.Select(value => value is { Name: "", Value.Text: ['"', ..] text }
                ? value with { Value = CommandLine.Parse(text).For(place) }
                : value)] }
            : MadeFor(place, key.Tree)))],
    };

    /// <summary>The folders that have the entry, with the names in each and the place of it there.</summary>
    /// <param name="index">Its place in the first of them, which is the one the user sees.</param>
    private IEnumerable<(SubmenuFolder Folder, List<string> Names, int At)> FoldersWith(IReadOnlyList<CommandKey> submenu, int index, string keyName)
    {
        foreach (var (key, folder) in FoldersOf(submenu))
        {
            var names = folder.NamesIn(registry).ToList();
            var isThere = index < names.Count && EntryNames.Order.Equals(names[index], keyName);
            if (!isThere && key == submenu[0])
                throw new ChangeConflictException(folder.Location.ToString());

            // A list may have the same name twice.
            if ((isThere ? index : names.FindIndex(name => EntryNames.Order.Equals(name, keyName))) is >= 0 and var at)
                yield return (folder, names, at);
        }
    }

    /// <summary>Two places may share the entries of their submenus: those are changed once.</summary>
    private IEnumerable<(CommandKey Key, SubmenuFolder Folder)> FoldersOf(IReadOnlyList<CommandKey> submenu) =>
        submenu.Select(key => (Key: key, Folder: SubmenuFolder.Of(registry, key.Location))).DistinctBy(found => found.Folder.Location);
}
