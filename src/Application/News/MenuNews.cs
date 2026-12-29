using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.OpenWith;
using WinContextMenuEditor.Application.Settings;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.News;

/// <param name="Catalog">The menus as they are now, with the items of all types of files.</param>
/// <param name="News">Everything the user has not looked at yet, what they were told of before as well.</param>
/// <param name="Untold">What of it they are to be told now. It is told once: the next look does not have it here.</param>
/// <param name="HasUnfinished">True when an item was left out because its program is not there yet, as in the middle of an
/// installation: it is time to look again.</param>
public sealed record NewsLook(MenuCatalog Catalog, IReadOnlyList<NewsEntry> News, IReadOnlyList<NewsEntry> Untold, bool HasUnfinished);

/// <summary>What of the news is turned off before the user is asked, as they wish it.</summary>
/// <param name="New">What was not there before.</param>
/// <param name="Again">What the user had turned off, and something else has turned on again.</param>
/// <param name="LeftOn">What the user wishes to be turned off again as well, but is left on: see <see cref="MenuNews.KeepsComingBack"/> and
/// <see cref="NewsEntry.IsRegisteredAnew"/>.</param>
public sealed record NewsDecision(IReadOnlyList<NewsEntry> New, IReadOnlyList<NewsEntry> Again, IReadOnlyList<NewsEntry> LeftOn);

/// <summary>Finds what other programs have added to the menus since the app looked last.</summary>
/// <remarks>
/// An item is new when it was not there at the last look, and was not gone for less than <see cref="TimeToComeBack"/>: a program that is
/// updated may take its items away for a while. An item with another command, file or version is the same one. So is one that is registered
/// in another place of the same menu, when one of the same name and app is gone in return: some programs have their version in the name of
/// a key. An item that was turned off is told of when something else turns it on.
/// What the user did with this app is told by its history, and is never news.
/// </remarks>
/// <param name="reader">One that nobody else waits for: a look takes seconds.</param>
public sealed class MenuNews(MenuCatalogReader reader, IRegistry registry, IMenuFiles files, IChangeLog log, ISeenMenus seen, TimeProvider clock)
{
    private static readonly TimeSpan TimeToComeBack = TimeSpan.FromDays(7);

    /// <summary>The clock of the disk may be a little behind.</summary>
    private static readonly TimeSpan LagOfDisk = TimeSpan.FromSeconds(1);

    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    /// <summary>An update may turn an item on twice: once when it installs, and once more when the program starts after it.</summary>
    private const int MostTimesInADay = 2;

    /// <summary>Everything the user has not looked at yet.</summary>
    public IReadOnlyList<NewsEntry> Read() => seen.Read() is { } kept ? There(kept) : [];

    /// <summary>Reads the menus and compares them with what is kept. The first time there is nothing to compare with, and nothing is
    /// told. It takes seconds: not for the thread of a window.</summary>
    /// <param name="waitsForPrograms">False to tell also of an item whose program is not there.</param>
    /// <exception cref="IOException">What is seen could not be kept.</exception>
    /// <exception cref="UnauthorizedAccessException"/>
    public NewsLook Look(bool waitsForPrograms)
    {
        var started = clock.GetUtcNow();
        var catalog = reader.Read(new CatalogScope(HasAllTypes: true));
        var look = new NewsLook(catalog, [], [], HasUnfinished: false);
        seen.Change(before =>
        {
            if (before is null)
            {
                var history = HistoryOfAll();
                return catalog.KnowsPackages ? new SeenMenus(started, [.. ItemsOf(catalog).Select(item => Remember(new ComparedItem(item, Last: null, Left: null), started, history))], []) : null;
            }

            // Another copy of the app may have looked after this one: then it knows better. A time to come is no time.
            var isOlder = started <= before.Time && before.Time <= clock.GetUtcNow();
            var (after, hasUnfinished) = isOlder ? (before, false) : Compare(before, catalog, started, waitsForPrograms);
            after = after with { News = AsLeft(catalog, after.News) };
            var there = There(after);
            look = new NewsLook(catalog, there, [.. there.Where(entry => !entry.IsTold)], hasUnfinished);
            return after with { News = [.. after.News.Select(entry => there.Contains(entry) ? entry with { IsTold = true } : entry)] };
        });
        return look;
    }

    /// <summary>The news as the user has left them since: one that they have turned on is none any more that they wish to be off. It reads the history: not
    /// for the thread of a window.</summary>
    public IReadOnlyList<NewsEntry> AsLeft(MenuCatalog catalog, IReadOnlyList<NewsEntry> news)
    {
        ArgumentNullException.ThrowIfNull(news);

        if (!news.Any(entry => entry.WasOffByUser))
            return news;

        var items = ById(catalog);
        var since = news.Where(entry => entry.WasOffByUser).Select(entry => entry.Found).Distinct()
            .ToDictionary(found => found, found => new OwnChanges(log.ReadSavedSince(found - LagOfDisk), registry, files));
        return [.. news.Select(entry => entry.WasOffByUser && items.TryGetValue(entry.Id, out var item) && since[entry.Found].On(entry.Id, item, wasThere: true) is { IsOff: false } ? entry with { WasOffByUser = false } : entry)];
    }

    /// <summary>The user has looked at these.</summary>
    /// <exception cref="IOException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    public void Forget(IReadOnlyCollection<NewsEntry> looked)
    {
        ArgumentNullException.ThrowIfNull(looked);

        // To change what is not there would make a file and a folder for it.
        if (looked.Count == 0 || seen.Read() is null)
            return;

        var ids = looked.Select(entry => (entry.Id, entry.Found)).ToHashSet();
        seen.Change(kept => kept is null || !kept.News.Any(entry => ids.Contains((entry.Id, entry.Found))) ? null : kept with { News = [.. kept.News.Where(entry => !ids.Contains((entry.Id, entry.Found)))] });
    }

    /// <summary>True for a file in a folder of the user: a program may have put it there, or the user.</summary>
    public static bool IsFile(NewsEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return Enum.GetValues<MenuFolder>().Any(folder => NewsIds.AreOfSameMenu(entry.Id, $@"{folder}\"));
    }

    /// <summary>True for a new item that may be turned off before the user was asked. It is one that can be turned off for them alone, and Windows heeds
    /// the change at once. Files may have been put there by the user, and the items of packages stay in the menu until Explorer is started again. For one
    /// that a program has turned on again see <see cref="CanBeTurnedOffAgain"/>.</summary>
    public static bool CanWait(NewsEntry entry, MenuItem item)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return entry.Kind is NewsKind.Added && CanBeOffForUserAlone(item);
    }

    /// <summary>True for an item that may be turned off again before the user was asked. Beside what <see cref="CanWait"/> says, it is one that they
    /// had turned off themselves, that its program has registered again, and that does not keep coming back.</summary>
    public static bool CanBeTurnedOffAgain(NewsEntry entry, MenuItem item)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return entry is { WasOffByUser: true, IsRegisteredAnew: true } && !KeepsComingBack(entry) && CanBeOffForUserAlone(item);
    }

    /// <summary>True for an item that is turned on again however often it is turned off: the app and the other program would go on without an
    /// end.</summary>
    public static bool KeepsComingBack(NewsEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return entry.TimesInADay > MostTimesInADay;
    }

    /// <summary>The items among the news that the user had turned off and that are on again.</summary>
    public static IReadOnlyList<MenuItem> OnAgain(MenuCatalog catalog, IEnumerable<NewsEntry> news)
    {
        var items = ById(catalog);
        return [.. news.Where(entry => entry.WasOffByUser).Select(entry => items.GetValueOrDefault(entry.Id)).OfType<MenuItem>().Where(item => item is { CanBeSwitched: true, State: not MenuItemState.Disabled })];
    }

    /// <summary>The ids of those that the user had turned off for all users.</summary>
    public static IReadOnlySet<string> OnAgainForAll(MenuCatalog catalog, IEnumerable<NewsEntry> news) =>
        OnAgain(catalog, news.Where(entry => entry.WasOffForAll)).Select(item => item.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>The news without those whose items a change has left as they were.</summary>
    /// <param name="left">See <see cref="ChangePlan.LeftAlone"/>.</param>
    public static IReadOnlyList<NewsEntry> Without(IReadOnlyList<MenuItem> left, MenuCatalog catalog, IReadOnlyList<NewsEntry> news)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var (items, ids) = (ById(catalog), left.Select(item => item.Id).ToHashSet(StringComparer.OrdinalIgnoreCase));
        return [.. news.Where(entry => !items.TryGetValue(entry.Id, out var item) || !ids.Contains(catalog.WholeOf(item).Id))];
    }

    /// <summary>Decides what to turn off of what was just found. What the user has switched while the menus were being read is left to them.</summary>
    public NewsDecision Decide(NewsLook look, UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(settings);

        if (look.Untold.Count == 0 || settings is { TurnsOffNewItems: false, TurnsOffAgain: false })
            return new NewsDecision([], [], []);

        var items = ById(look.Catalog);
        var meanwhile = new OwnChanges(log.ReadSavedSince(look.Untold.Max(entry => entry.Found) - LagOfDisk), registry, files);
        var free = look.Untold.Where(entry => items.TryGetValue(entry.Id, out var item) && CanBeOffForUserAlone(item) && meanwhile.On(entry.Id, item, wasThere: true) is null or { IsOff: true }).ToList();
        var again = settings.TurnsOffAgain ? free.FindAll(entry => entry.WasOffByUser) : [];
        return new NewsDecision(
            settings.TurnsOffNewItems ? free.FindAll(entry => CanWait(entry, items[entry.Id])) : [],
            again.FindAll(entry => CanBeTurnedOffAgain(entry, items[entry.Id])),
            again.FindAll(entry => !CanBeTurnedOffAgain(entry, items[entry.Id])));
    }

    /// <summary>Of what is registered for all users that is so as well for whatever a mark of the user hides.</summary>
    private static bool CanBeOffForUserAlone(MenuItem item) => item is ShellVerb or ShellExtension or NewFileItem
        && item is { CanBeSwitched: true, State: MenuItemState.Enabled, IsOwn: false, NeedsAdministrator: false };

    /// <summary>The items of the catalog by their entries.</summary>
    public static IReadOnlyDictionary<string, MenuItem> ById(MenuCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return ItemsOf(catalog).ToDictionary(item => item.Id, item => item.Shown, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>What is gone may come back within a while, and is news then as it was before.</summary>
    private static List<NewsEntry> There(SeenMenus menus)
    {
        var gone = menus.Items.Where(item => item.GoneSince is not null).Select(item => item.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. menus.News.Where(entry => !gone.Contains(entry.Id))];
    }

    private (SeenMenus After, bool HasUnfinished) Compare(SeenMenus before, MenuCatalog catalog, DateTimeOffset started, bool waitsForPrograms)
    {
        var now = ItemsOf(catalog);
        var there = now.Select(item => item.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var known = new Dictionary<string, SeenItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in before.Items)
            known.TryAdd(item.Id, item);
        var own = new OwnChanges(log.ReadSavedSince(before.Time - LagOfDisk), registry, files);
        var history = HistoryOfAll();

        var gone = known.Values.Where(item => !there.Contains(item.Id) && !own.Deleted(item.Id) && started - (item.GoneSince ?? started) < TimeToComeBack)
            // A package that could not be asked for is not gone.
            .Select(item => own.Left(item) with { GoneSince = catalog.KnowsPackages || !NewsIds.IsOfPackage(item.Id) ? item.GoneSince ?? started : item.GoneSince }).ToList();

        var predecessors = PredecessorsOf([.. now.Where(item => !known.ContainsKey(item.Id) && own.On(item.Id, item.Shown, wasThere: false) is null)], gone);
        List<SeenItem> items = [];
        List<NewsEntry> found = [];
        var moved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var hasUnfinished = false;
        foreach (var item in now)
        {
            var predecessor = predecessors.GetValueOrDefault(item.Id);
            var last = known.GetValueOrDefault(item.Id) ?? predecessor?.Item;
            var left = own.On(item.Id, item.Shown, wasThere: last is not null);
            if (predecessor is not null)
            {
                gone.Remove(predecessor.Item);
                moved[predecessor.Item.Id] = item.Id;
            }

            var compared = new ComparedItem(item, last, left) { IsRegisteredBeside = left?.Switch is { IsOff: true, Holds: true } off && IsRegisteredBeside(item, off, off.Time) };
            var remembered = Remember(compared, started, history);
            if (compared.News is { } news && !IsNoNews(item.Shown))
            {
                var since = last?.SeenAt ?? before.Time;
                if (waitsForPrograms && item.LacksItsProgram)
                {
                    // It is told of later, as what it is by now.
                    hasUnfinished = true;
                    if (last is not null && news is NewsKind.TurnedOn)
                        items.Add(last with { IsOff = true, IsOffByUser = IsOffByUser(compared, history), SeenAt = since });
                    continue;
                }

                var entry = new NewsEntry(item.Id, news, item.Shown.RegisteredName, item.Shown.Owner.Name, since, started) { KnownAs = item.Shown.KnownAs };
                var wasOffByUser = IsOffByUser(compared, history);
                found.Add(news is NewsKind.Added ? entry : entry with
                {
                    WasOffByUser = wasOffByUser,
                    WasOffForAll = wasOffByUser && history.Value.On(item.Id, item.Shown, wasThere: true)?.Switch is { IsOff: true, Hives: var hives } && hives.Contains(Hive.LocalMachine),
                    IsRegisteredAnew = predecessor is not { IsCertain: false } && IsRegisteredAnew(item, left?.Time > since ? left.Time : since, history),
                    TimesInADay = remembered.TurnedOn?.Count ?? 0,
                });
            }

            items.Add(remembered);
        }

        return (new SeenMenus(started, [.. items, .. gone], [.. Merge(before.News, found, moved, [.. items.Concat(gone).Select(item => item.Id)])]), hasUnfinished);
    }

    /// <summary>Finds which of the items that are gone the new ones were before, under another key.</summary>
    private static Dictionary<string, Predecessor> PredecessorsOf(IReadOnlyList<PresentItem> added, IReadOnlyList<SeenItem> gone)
    {
        var (found, free) = (new Dictionary<string, Predecessor>(StringComparer.OrdinalIgnoreCase), gone.ToList());

        // A program may have the same item in several places. Each is first looked for where it was.
        foreach (var isSamePlace in new[] { true, false })
        {
            foreach (var item in added.Where(item => !found.ContainsKey(item.Id)))
            {
                // Where it may have been one that was off, the user is told.
                if (free.Where(other => IsOf(item, other)).MaxBy(other => other.IsOff) is not { } old)
                    continue;

                free.Remove(old);
                found[item.Id] = new Predecessor(old, IsCertain: isSamePlace && gone.Count(other => IsOf(item, other)) == 1 && added.Count(other => IsOf(other, old)) == 1);
            }

            bool IsOf(PresentItem item, SeenItem other) => item.TakesThePlaceOf(other) && (!isSamePlace || NewsIds.AreOfSamePlace(item.Id, other.Id));
        }

        return found;
    }

    private static SeenItem Remember(ComparedItem compared, DateTimeOffset started, Lazy<OwnChanges> history)
    {
        var seen = compared.Item.Seen(compared.Last);
        List<DateTimeOffset> times = [.. compared.Last?.TurnedOn?.Where(time => time <= started && started - time < Day) ?? []];
        if (compared.News is NewsKind.TurnedOn)
            times.Add(started);
        return seen with { IsOffByUser = seen.IsOff ? IsOffByUser(compared, history) : null, TurnedOn = times.Count > 0 ? times : null };
    }

    /// <summary>Tells who has turned off an item that is off, or was until now: this app, which only does it for the user, or somebody else.</summary>
    /// <param name="history">What this app has ever done, for an item that was turned off before anybody kept who did it.</param>
    private static bool IsOffByUser(ComparedItem compared, Lazy<OwnChanges> history)
    {
        var (item, last, left) = compared;
        return left?.IsOff ?? (last is not { IsOff: false } && (last?.IsOffByUser ?? history.Value.On(item.Id, item.Shown, wasThere: true) is { IsOff: true }));
    }

    private Lazy<OwnChanges> HistoryOfAll() => new(() => new OwnChanges(log.ReadSavedSince(DateTimeOffset.MinValue), registry, files));

    /// <summary>True when the item is shown by a key in the hive that turning it off had not touched, and somebody has written to that since: a program that was there
    /// for this user is there for all of them now, or the other way round. Windows puts the keys of both together, but where the one of an extension was put
    /// aside, it takes the other.</summary>
    private bool IsRegisteredBeside(PresentItem item, OwnSwitch off, DateTimeOffset since) => item.IsShown
        && (item.Shown switch { ShellExtension extension => [extension.Key], NewFileItem file => file.Keys, _ => Array.Empty<RegistryLocation>() })
            .Any(key => !off.Hives.Contains(key.Hive) && registry.WrittenAt(key) > since);

    /// <summary>Tells an item its program has registered again from one that was only turned on. To do that, an editor takes the mark away or moves the
    /// key back, and leaves everything else as it was. An installer knows of neither.</summary>
    /// <param name="since">The item was off then.</param>
    /// <param name="history">See <see cref="IsOffByUser"/>.</param>
    private bool IsRegisteredAnew(PresentItem item, DateTimeOffset since, Lazy<OwnChanges> history)
    {
        if (item.Shown is ShellExtension or NewFileItem && history.Value.On(item.Id, item.Shown, wasThere: true)?.Switch is { IsOff: true } off)
        {
            // The user had nothing there but the mark, and an editor would only take that away. An installer puts a class in its place: what it has for all
            // of them goes to the key of the user where there is one.
            if (IsRegisteredBeside(item, off, since) || (item.Shown is ShellExtension { Key: var written } && !off.PutsAside && registry.WrittenAt(written) > since))
                return true;
        }

        switch (item.Shown)
        {
            // The key that was moved aside is still there.
            case ShellExtension { Key.Hive: var hive }:
                return item.Halves.Any(half => half.DisableMarks.Any(mark => mark.Kind is DisableMarkKind.MovedAside && mark.Key.Hive == hive));
            case NewFileItem file:
                return file.Keys.Any(key => NewFileKeys.There(registry, key.Named(NewFileKeys.Aside).Path).Any(aside => aside.Hive == key.Hive));
            // The mark was in the key of the command, and to take it out changes the time of that key alone.
            case ShellVerb { Key: var key }:
                return MergedKey.Read(registry, key.Path).SubKeys.Any(name => registry.WrittenAt(key.Child(name)) > since);
            default:
                return false;
        }
    }

    /// <summary>What the user has not looked at yet stays, as long as it is there or may come back.</summary>
    private static IEnumerable<NewsEntry> Merge(IEnumerable<NewsEntry> before, List<NewsEntry> found, Dictionary<string, string> moved, IEnumerable<string> remembered)
    {
        var (anew, kept) = (found.Select(entry => entry.Id).ToHashSet(StringComparer.OrdinalIgnoreCase), remembered.ToHashSet(StringComparer.OrdinalIgnoreCase));
        return before.Select(entry => moved.TryGetValue(entry.Id, out var id) ? entry with { Id = id } : entry)
            .Where(entry => kept.Contains(entry.Id) && !anew.Contains(entry.Id))
            .Concat(found);
    }

    /// <summary>What a double-click does cannot be turned off, and every program that opens files brings one. A program the user has picked
    /// under "Choose an app on your PC" is no program's doing either: Windows itself registers it then. And what this app had written for the user shows only once the
    /// program is gone.</summary>
    private bool IsNoNews(MenuItem item) =>
        item is { Lock: ItemLock.OpensFiles } or ShellVerb { IsOnlyMark: true } || (item is OpenWithItem program && OpenWithPrograms.IsPickedByUser(registry, program));

    private static IReadOnlyList<PresentItem> ItemsOf(MenuCatalog catalog) =>
    [
        // Windows shows the item of a package in the place of some, and they are in no menu.
        .. catalog.AllItems.Where(item => item is not NewFileItem { IsTakenByPackage: true }).Select(item => (Id: NewsIds.Of(item), Item: item)).Where(entry => entry.Id is not null)
            .GroupBy(entry => entry.Id!, entry => entry.Item, StringComparer.OrdinalIgnoreCase)
            .Select(halves => new PresentItem(halves.Key, [.. halves])),
    ];

    /// <summary>An item that is gone, for one that is new under another key.</summary>
    /// <param name="IsCertain">False when it was in another place, or when there are several it may have been.</param>
    private sealed record Predecessor(SeenItem Item, bool IsCertain);

    /// <summary>An item beside what is known of it.</summary>
    /// <param name="Last">Null for one that was not there.</param>
    /// <param name="Left">What this app has done to it since; null for nothing.</param>
    private sealed record ComparedItem(PresentItem Item, SeenItem? Last, OwnEffect? Left)
    {
        /// <inheritdoc cref="MenuNews.IsRegisteredBeside"/>
        public bool IsRegisteredBeside { get; init; }

        /// <summary>Null when there is nothing to tell.</summary>
        public NewsKind? News =>
            !Item.IsShown ? null
            : !(Left?.IsThere ?? Last is not null) ? Left is { Holds: true } ? null : NewsKind.Added
            // It may be shown all the same when the change that turned it off was cut short. That something else of it is as it was left says nothing.
            : (Left?.IsOff ?? Last?.IsOff ?? false) && (IsRegisteredBeside || Left?.Switch is not { Holds: true }) ? NewsKind.TurnedOn
            : null;
    }

    /// <summary>An item as it is now.</summary>
    /// <param name="Halves">It may be registered in both hives, or be turned off in one place and registered anew in the other.</param>
    private sealed record PresentItem(string Id, IReadOnlyList<MenuItem> Halves)
    {
        public bool IsShown { get; } = Halves.Any(half => half.State is MenuItemState.Enabled);

        /// <summary>The one of them that is in the menu.</summary>
        public MenuItem Shown { get; } = Halves.FirstOrDefault(half => half.State is not MenuItemState.Disabled) ?? Halves[0];

        public bool LacksItsProgram => Shown.LacksItsProgram;

        /// <param name="before">What tells whether it is off when nobody can say.</param>
        public SeenItem Seen(SeenItem? before) => new(Id, Shown.RegisteredName, Shown.Owner.Name, !IsShown && (Shown.State is MenuItemState.Disabled || before is { IsOff: true }));

        public bool TakesThePlaceOf(SeenItem other) =>
            NewsIds.AreOfSameMenu(Id, other.Id) && string.Equals(Shown.RegisteredName, other.Name, StringComparison.CurrentCultureIgnoreCase) && string.Equals(Shown.Owner.Name, other.App, StringComparison.OrdinalIgnoreCase);
    }
}
