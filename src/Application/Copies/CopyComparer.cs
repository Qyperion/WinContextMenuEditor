using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Copies;

/// <summary>Tells how the menus differ from a copy, and plans what makes them the same again.</summary>
/// <param name="reader">Reads the menus of the same registry and files.</param>
/// <param name="appMenus">What the extensions of apps add by the settings of these apps.</param>
/// <param name="profile">The folder of the user.</param>
/// <param name="icons">See <see cref="IAppIcons.IsMissing"/>.</param>
public sealed class CopyComparer(IRegistry registry, IMenuFiles files, IShortcuts shortcuts, IFileTypes types, MenuCatalogReader reader, AppMenuSettings appMenus, string profile, IAppIcons? icons = null)
{
    private static readonly CatalogScope Everything = new(HasAllTypes: true);

    private readonly CopyForm _form = new(profile, shortcuts);

    /// <summary>It takes a few seconds: not for the thread of a window.</summary>
    /// <param name="copy">One that <see cref="CopyCheck"/> let through.</param>
    /// <param name="isOwn">True when this user made it on this computer.</param>
    public CopyComparison Compare(MenuCopy copy, bool isOwn)
    {
        ArgumentNullException.ThrowIfNull(copy);

        copy = WithShareOfNow(copy);
        var catalog = reader.Read(Everything);
        var (now, submenus) = (ById(catalog), SubmenusIn(catalog, registry));
        AddAlone(now, copy.Items.OfType<CopiedClassic>(), reader, registry, submenus);
        var moved = CopiedFiles.Match(copy.Items, catalog.Items.OfType<WinXItem>(), (item, file) => files.Read(item.File) is { } content && _form.AreSame(content, file with { Attributes = content.Attributes }));

        // The settings of an app that is not here would be keys nobody reads.
        var apps = catalog.AllItems.Select(appMenus.Read).OfType<AppMenuState>().Select(state => state.Menu.App).ToHashSet(StringComparer.Ordinal);
        List<(CopiedItem Copied, MenuItem? Now, IReadOnlyList<MenuItem> OfClass, WriteList Writes, bool IsAllowed)> different = [];
        foreach (var copied in copy.Items.Where(copied => !IsInOlderMenuOnly(copied, catalog)))
        {
            var item = moved.GetValueOrDefault(copied.Id) ?? now.GetValueOrDefault(copied.Id);
            var ofClass = item is null && ClassOf(copied) is { } classId ? ItemsOf(catalog, classId) : [];
            var (writes, isKnown) = IsNotHere(copied) ? (new WriteList(registry, files), IsKnown: false) : WritesFor(copy, copied, moved, catalog);
            // A command of Windows itself is not among the items that can be changed as long as its switch is protected. One with a key is as it was when there is nothing to write.
            if (writes.Writes.Count > 0 || !isKnown || (item is null && ofClass.Count == 0 && IsItem(copied) && copied is not (CopiedMenuSwitch or CopiedClassic)) || (copied is CopiedOrder { IsKept: true } && !catalog.NewFiles.IsThere))
                different.Add((copied, item, ofClass, writes, writes.Writes.Count > 0 && CopyKeys.Allow(registry, writes.Writes)));
        }

        // The app reads the menus as they would be, and so tells of each item what it tells of any other.
        var restored = new WriteList(registry, files);
        Restore(restored, copy, different.Where(entry => entry.IsAllowed).Select(entry => entry.Copied), moved, catalog);
        var restoredReader = different.Count == 0 ? reader : reader.Over(restored.Registry, restored.Files, isOwn);
        var restoredCatalog = different.Count == 0 ? catalog : restoredReader.Read(Everything);
        var after = ById(restoredCatalog);
        var restoredSubmenus = SubmenusIn(restoredCatalog, restored.Registry);
        var chosen = new Lazy<HashSet<string>>(() => ChangePlanner.ClassesThatOpen(registry, types, []));
        AddAlone(after, different.Select(entry => entry.Copied).OfType<CopiedClassic>().Where(copied => now.ContainsKey(copied.Id) || IsShown(copied)), restoredReader, restored.Registry, restoredSubmenus);

        var copiedIds = copy.Items.Select(item => item.Id).Concat(copy.LeftOut ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var found = moved.Values.Select(item => item.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new CopyComparison(
            copy,
            [
                .. different.Select(entry => entry.OfClass.Count > 0
                    ? new CopyDifference(KindOf(entry.OfClass, restoredCatalog), entry.Copied, Item: null, entry.Writes.Writes, entry.IsAllowed) { OfClass = entry.OfClass }
                    : DifferenceOf(entry.Copied, entry.Now, after.GetValueOrDefault(entry.Copied.Id), entry.Writes, entry.IsAllowed, catalog) with { Submenus = SubmenusOf(entry.Copied) }),
                // Whether a command of Windows itself was on is not in every copy, but it is never new. A copy of the menu that lacks some says nothing of these.
                .. copy.IsPartial ? [] : now.Where(entry => !copiedIds.Contains(entry.Key) && !found.Contains(entry.Value.Id) && entry.Value is not SwitchedCommand && !(copy.HasArrangedMenu && IsOfOlderMenu(entry.Value)) && (copy.HasItemsLockedForAll || !entry.Value.IsLockedForAll))
                    .Select(entry => new CopyDifference(DifferenceKind.New, Copied: null, entry.Value, [], CanBeRestored: entry.Value is { CanBeSwitched: true, State: not MenuItemState.Disabled })),
            ],
            copy.Items.Count - different.Count,
            catalog,
            moved);

        bool IsNotHere(CopiedItem copied) => copied switch
        {
            CopiedAppMenu { App: var app } => !apps.Contains(app),
            CopiedMenuSwitch => catalog.Arrangement is null,
            _ => false,
        };

        // The copy may bring the submenu as well.
        IReadOnlyList<MenuItem> SubmenusOf(CopiedItem copied) => WithEntry(copied, submenus) is [_, ..] here ? here : WithEntry(copied, restoredSubmenus);

        // The user may have chosen a program for files that are registered nowhere else, and no catalog has their class.
        bool IsShown(CopiedClassic copied) => SubmenusOf(copied).Count > 0 || chosen.Value.Contains(copied.Place);
    }

    /// <summary>Older versions of this app wrote a mark to the command in the store when the user turned off Share of the modern menu, and copied it. Windows never heeded
    /// that mark, but it says what the user wanted, and now that is to turn off the extension which brings the command.</summary>
    private static MenuCopy WithShareOfNow(MenuCopy copy)
    {
        var share = copy.Items.OfType<CopiedStoreCommand>().Where(command => string.Equals(command.Name, SystemCommandReader.Share, StringComparison.OrdinalIgnoreCase)).ToList();
        return share.Count == 0 ? copy : copy with
        {
            Items = [.. copy.Items.Except(share).Select(item => share[0].IsOff && item is CopiedClassic { Parts: [{ IsForAll: true, IsAside: false } part], Blocked: [] } extension && SystemCommandReader.BringsShare(extension)
                ? extension with { Parts = [part with { IsAside = true }] } : item)],
        };
    }

    /// <summary>True for a command that the menu does not have any more where the user can arrange it. That is no change anybody has made.</summary>
    private static bool IsInOlderMenuOnly(CopiedItem copied, MenuCatalog catalog) =>
        catalog.Arrangement is not null && copied is CopiedStoreCommand { Name: var name } && SystemCommandReader.IsOfOlderMenu(name);

    private static bool IsOfOlderMenu(MenuItem item) => item is SystemCommand { Key.Name: var name } && SystemCommandReader.IsOfOlderMenu(name);

    /// <returns>Null for what is no class alone.</returns>
    private static Guid? ClassOf(CopiedItem copied) => copied switch
    {
        CopiedPackaged packaged => packaged.ClassId,
        CopiedBlock block => block.ClassId,
        _ => null,
    };

    /// <summary>The items of a class, whoever they belong to. That of this app stands behind the commands of the user in the modern menu.</summary>
    private static IReadOnlyList<MenuItem> ItemsOf(MenuCatalog catalog, Guid classId) =>
        [.. catalog.AllItems.Where(item => item.ClassOfCode == classId || (item is ModernVerb && classId == OwnPackage.Class)).DistinctBy(item => CopyIds.Of(item) ?? item.Id, StringComparer.OrdinalIgnoreCase)];

    /// <summary>What has become of the items of a class since, by what restoring makes of them.</summary>
    private static DifferenceKind KindOf(IReadOnlyList<MenuItem> items, MenuCatalog restored)
    {
        var changed = items.Select(item => (Now: item.State, After: restored.Find(item)?.State ?? item.State)).Where(states => (states.Now is MenuItemState.Disabled) != (states.After is MenuItemState.Disabled)).ToList();
        return changed.Count == 0 ? DifferenceKind.Changed : changed[0].Now is MenuItemState.Disabled ? DifferenceKind.TurnedOff : DifferenceKind.TurnedOn;
    }

    /// <summary>Makes all of the picked items what they are in the copy, and turns off the new ones among them.</summary>
    /// <param name="subject">What the copy is called in the history.</param>
    /// <exception cref="CopyException">Together they would write where a copy may not write to.</exception>
    /// <exception cref="UnauthorizedAccessException"/>
    /// <exception cref="IOException"/>
    public ChangePlan Plan(CopyComparison comparison, IReadOnlyCollection<CopyDifference> picked, string subject)
    {
        ArgumentNullException.ThrowIfNull(comparison);
        ArgumentNullException.ThrowIfNull(picked);

        var writes = new WriteList(registry, files);
        var restorer = Restore(writes, comparison.Copy, picked.Select(difference => difference.Copied).OfType<CopiedItem>(), comparison.Moved, comparison.Catalog);
        if (!CopyKeys.Allow(registry, writes.Writes))
            throw new CopyException(CopyFailure.Foreign);

        IReadOnlyList<Started> starts = [.. StartsOf.In(writes, shortcuts)];
        List<MenuItem> added = [.. picked.Where(difference => difference.Kind is DifferenceKind.New).Select(difference => difference.Item).OfType<MenuItem>()];
        restorer.Add(new ChangePlanner(writes.Registry, writes.Files, shortcuts, types, comparison.Catalog).TurnOff(added, subject));
        List<MenuItem> items = [.. picked.SelectMany(difference => difference.Item is { } item ? [item] : difference.OfClass)];
        var plan = new ChangePlan(ChangeKind.Restore, subject, items, writes.Writes, AlsoAffectedBy(writes, comparison.Catalog, items))
        {
            ItemCount = picked.Count,
            IsFromCopy = true,
            Starts = starts,
            LeftOut = ChangePlanner.LeftOutBy(registry, comparison.Catalog, writes, items),
            Names = picked.Where(difference => difference is { Item: not null, NameHere: not null }).DistinctBy(difference => difference.Item!.Id).ToDictionary(difference => difference.Item!.Id, difference => difference.NameHere!, StringComparer.Ordinal),
        };
        return comparison.Copy.IsPartial && OnlyCommandOf(picked) is { } name
            ? plan with { Kind = picked.All(difference => difference.Kind is DifferenceKind.Gone or DifferenceKind.NotHere) ? ChangeKind.Add : ChangeKind.Edit, Subject = name, ItemCount = 1 }
            : plan;
    }

    /// <summary>The other items of the classes the writes block or let go. An extension that is turned off or on has another key then, but is the same.</summary>
    /// <param name="items">Those the user has read of.</param>
    private static IReadOnlyList<MenuItem> AlsoAffectedBy(WriteList writes, MenuCatalog catalog, IReadOnlyList<MenuItem> items)
    {
        var asked = items.Select(CopyIds.Of).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. ClassesIn(writes).SelectMany(classId => ItemsOf(catalog, classId)).Where(item => item.CanBeBlocked && !asked.Contains(CopyIds.Of(item)))];
    }

    /// <summary>True when the writes do something even if the item they are for is of no use: others here have its class, or Windows itself.</summary>
    private static bool ReachOthers(WriteList writes, MenuCatalog catalog) => AlsoAffectedBy(writes, catalog, []).Count > 0 || ClassesIn(writes).Any(classId => ClassUses.Of(classId) is not null);

    /// <summary>The classes the writes block or let go.</summary>
    private static IEnumerable<Guid> ClassesIn(WriteList writes) => writes.Writes.OfType<ValueWrite>().Where(write => write.Key.IsBlockedClasses).Select(write => ClassIds.Parse(write.Name)).OfType<Guid>().Distinct();

    /// <summary>The command of the user that all of it belongs to: it is in the file once for each menu and each place.</summary>
    /// <returns>Null when there is more than one, or anything else.</returns>
    private static string? OnlyCommandOf(IReadOnlyCollection<CopyDifference> picked) =>
        picked.All(difference => difference.Item is ShellVerb { IsOwn: true } or ModernVerb) && picked.Select(difference => difference.Item!.Name).Distinct(StringComparer.Ordinal).ToList() is [var name] ? name : null;

    private static Dictionary<string, MenuItem> ById(MenuCatalog catalog)
    {
        var items = new Dictionary<string, MenuItem>(StringComparer.OrdinalIgnoreCase);
        // The halves of an item in both hives are one here. What cannot be changed is in no copy, not even for this user.
        foreach (var item in catalog.AllItems.Where(item => item.Lock is null || item.IsLockedForAll))
        {
            if (CopyIds.Of(item) is { } id)
                items.TryAdd(id, item);
        }

        return items;
    }

    /// <summary>Adds those of the copied items that are there, but in a place no type of files has: the catalog does not tell of them. An entry of a submenu is shown
    /// where that is, and nothing but the mark of entries turns it off.</summary>
    private static void AddAlone(Dictionary<string, MenuItem> items, IEnumerable<CopiedClassic> copied, MenuCatalogReader menus, IRegistry registry, ILookup<string, MenuItem> submenus)
    {
        foreach (var ofPlace in copied.Where(item => !items.ContainsKey(item.Id)).ToLookup(item => new MenuPlace(item.Place)))
        {
            // Of an app that is gone a key may be left with nothing but a mark in it.
            var there = menus.ReadAlone(ofPlace.Key).Where(item => item.Problems.All(problem => problem.Kind is not ReadProblemKind.NoAction)).ToLookup(CopyIds.Of, StringComparer.OrdinalIgnoreCase);
            foreach (var one in ofPlace)
            {
                if (there[one.Id].FirstOrDefault() is { } item)
                {
                    items.Add(one.Id, item is ShellVerb verb && WithEntry(one, submenus) is [var submenu, ..]
                        ? verb with { Place = submenu.Places.FirstOrDefault(verb.Place), DisableMarks = VerbMarks.OfStoredCommand(MergedKey.Read(registry, verb.Key.Path)) } : item);
                }
            }
        }
    }

    /// <summary>The submenus by the keys that they have their entries in, where these are not their own.</summary>
    private static ILookup<string, MenuItem> SubmenusIn(MenuCatalog catalog, IRegistry registry) =>
        catalog.AllItems.Where(item => item.OpensSubmenu).SelectMany(item => SubmenuFolder.SharedBy(registry, item.RegisteredIn!), (item, folder) => (Item: item, Folder: folder))
            .ToLookup(entry => entry.Folder, entry => entry.Item, StringComparer.OrdinalIgnoreCase);

    private static IReadOnlyList<MenuItem> WithEntry(CopiedItem copied, ILookup<string, MenuItem> submenus) =>
        copied is CopiedClassic { Folder: "shell" } command ? [.. submenus[command.KeyOf(isForAll: false, isAside: false).Parent!.Path]] : [];

    /// <summary>False for a setting and for a mark, which are never gone.</summary>
    private static bool IsItem(CopiedItem copied) =>
        copied is not (CopiedBlock or CopiedPolicy or CopiedFirstMenu or CopiedOrder or CopiedModernMenu or CopiedAppMenu) and not CopiedMenuSwitch { Option.IsOfCommand: not true };

    /// <returns>False with no writes when a part of what is there now may not be read, or a shortcut cannot be made: one such item must not
    /// keep the others from being compared.</returns>
    private (WriteList Writes, bool IsKnown) WritesFor(MenuCopy copy, CopiedItem item, IReadOnlyDictionary<string, WinXItem> moved, MenuCatalog catalog)
    {
        var writes = new WriteList(registry, files);
        try
        {
            Restore(writes, copy, [item], moved, catalog);
            return (writes, IsKnown: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return (new WriteList(registry, files), IsKnown: false);
        }
    }

    /// <param name="catalog">The menus as they are now.</param>
    private CopyRestorer Restore(WriteList writes, MenuCopy copy, IEnumerable<CopiedItem> items, IReadOnlyDictionary<string, WinXItem> moved, MenuCatalog catalog)
    {
        var restorer = new CopyRestorer(writes, _form, copy.Items.OfType<CopiedOrder>().FirstOrDefault()?.Extensions ?? [], [.. catalog.Items.OfType<PackagedNewFile>().Select(item => item.Extension)], icons);

        // The order of "New" is that of the items there are, so these come first.
        foreach (var item in items.OrderBy(item => item is CopiedOrder))
            restorer.Restore(item, item is CopiedFile file ? moved.GetValueOrDefault(file.Id)?.File ?? new MenuFile(file.Folder, file.Path) : null);
        return restorer;
    }

    private CopyDifference DifferenceOf(CopiedItem copied, MenuItem? now, MenuItem? after, WriteList writes, bool isAllowed, MenuCatalog catalog)
    {
        var (item, wasOff, isOff) = (after ?? now, after?.State is MenuItemState.Disabled, now?.State is MenuItemState.Disabled);
        var kind = copied is CopiedAppMenu && writes.Writes.Count == 0 ? DifferenceKind.NotHere
            : copied is CopiedMenuSwitch && writes.Writes.Count == 0 ? DifferenceKind.NoSuchSwitch
            : !IsItem(copied) ? DifferenceKind.Changed
            : now is null && ReachOthers(writes, catalog) ? (after is null ? DifferenceKind.Changed : DifferenceKind.Gone)
            : now is null ? (after is null || IsOfNoUse(after) ? DifferenceKind.NotHere : DifferenceKind.Gone)
            : after is null && isAllowed ? DifferenceKind.TurnedOn
            : after is null || wasOff == isOff ? DifferenceKind.Changed
            : isOff ? DifferenceKind.TurnedOff
            : DifferenceKind.TurnedOn;
        return new CopyDifference(kind, copied, item, writes.Writes, isAllowed)
        {
            Starts = [.. StartsOf.In(writes, shortcuts)],
            Place = copied is CopiedClassic { Place: var place } ? reader.Named(new MenuPlace(place)) : null,
            NameHere = copied is CopiedMenuSwitch { Option: { } option } ? catalog.NameOf(option) : now?.Name is { } name && name != item!.Name ? name : null,
        };
    }

    /// <summary>True for an item whose program is not here. One on a server starts from there, and that it was not looked for is no sign that it is gone; a class
    /// that is out of reach is known here at least.</summary>
    private static bool IsOfNoUse(MenuItem item) => item.Problems.Any(problem => problem.Kind is ReadProblemKind.FileMissing or ReadProblemKind.ClassNotRegistered or ReadProblemKind.NoAction
        || (problem.Kind is ReadProblemKind.FileOutOfReach && !WithoutNetwork.IsOnNetwork(problem.Detail)));
}
