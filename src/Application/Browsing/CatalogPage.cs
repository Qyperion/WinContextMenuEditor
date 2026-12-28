using WinContextMenuEditor.Application.Advice;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Clicked;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Browsing;

/// <summary>What one page of the window lists.</summary>
/// <param name="HiddenCount">The turned-off items that belong here and are left out.</param>
public sealed record CatalogPage(IReadOnlyList<ItemGroup> Groups, int HiddenCount)
{
    public int Count => Groups.Sum(group => group.Items.Count);

    public static CatalogPage Of(MenuCatalog catalog, ClickTarget target, bool hidesTurnedOff)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return ByMenu(catalog.Items.Where(item => target.Shows(item)), hidesTurnedOff);
    }

    public static CatalogPage Of(MenuCatalog catalog, SearchQuery query, bool hidesTurnedOff)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(query);

        return ByMenu(catalog.AllItems.Where(query.Matches), hidesTurnedOff);
    }

    /// <summary>Everything that was read, turned off or not.</summary>
    public static CatalogPage OfAll(MenuCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        // The parts of a command of the user are one item, which is listed in their place.
        return ByMenu(catalog.AllItems.Where(item => !item.IsOwn).Concat(catalog.OwnCommands), hidesTurnedOff: false);
    }

    /// <summary>What the menu of one type of files has of its own, by the keys it comes from.</summary>
    public static CatalogPage OfType(MenuCatalog catalog, bool hidesTurnedOff)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        if (catalog.Type is not { } type)
            return new CatalogPage([], HiddenCount: 0);

        // Packages name an extension as a place of its own. Of the commands of Windows itself some are only for certain types.
        var named = catalog.Items.Where(item => (item is PackagedItem or ActionsMenu && item.Places.Any(type.Type.IsNamedBy)) || (item is SwitchedCommand command && type.Has(command))).ToList();
        var ofType = ByMenu(named, hidesTurnedOff);
        var ofKeys = Build(type.Items, hidesTurnedOff, items => type.Keys.Select(key => new TypeGroup(key, [.. items.Where(item => item.Places.Contains(key.Place))])).Where(group => group.Items.Count > 0));
        return new CatalogPage([.. ofType.Groups, .. ofKeys.Groups], ofType.HiddenCount + ofKeys.HiddenCount);
    }

    /// <summary>The menus of a single file, folder or drive, in the order Windows goes through the places their items come from.</summary>
    public static CatalogPage OfClicked(MenuCatalog catalog, bool hidesTurnedOff)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        if (catalog.Clicked is not { } menu)
            return new CatalogPage([], HiddenCount: 0);

        var shown = menu.Items.Concat(menu.OfTarget).Where(entry => !hidesTurnedOff || entry.Item.State is not MenuItemState.Disabled).ToHashSet();
        ClickedGroup[] groups =
        [
            .. menu.Items.Where(shown.Contains).GroupBy(entry => entry.Item.Menu is MenuKind.Modern).OrderByDescending(part => part.Key)
                .Select(part => new ClickedGroup(part.Key ? MenuKind.Modern : MenuKind.Classic, [.. part])),
            .. menu.OfTarget.Any(shown.Contains) ? [new ClickedGroup(Menu: null, [.. menu.OfTarget.Where(shown.Contains)])] : Array.Empty<ClickedGroup>(),
        ];
        return new CatalogPage(groups, menu.Items.Count + menu.OfTarget.Count - shown.Count);
    }

    /// <summary>The submenu that makes new files, in its order. What packages add has no place in that, and stands at the end of its part.</summary>
    public static CatalogPage OfNewFiles(MenuCatalog catalog, bool hidesTurnedOff)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var ofKeys = NewFilePlanner.InOrder(catalog.Items.OfType<NewFileItem>(), catalog.NewFiles);
        return Build(ofKeys.Concat<MenuItem>(catalog.Items.OfType<PackagedNewFile>()), hidesTurnedOff, items => items
            .GroupBy(item => item is NewFileItem { IsAboveLine: true }).Select(part => new NewFileGroup(part.Key, [.. part])));
    }

    /// <summary>The submenu "Send to".</summary>
    public static CatalogPage OfSendTo(MenuCatalog catalog, bool hidesTurnedOff)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return Build(catalog.Items.Where(item => item is SendToItem), hidesTurnedOff, items =>
            [new MenuGroup(MenuKind.SendTo, [.. items.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)])]);
    }

    /// <summary>The programs of "Open with".</summary>
    public static CatalogPage OfOpenWith(MenuCatalog catalog, bool hidesTurnedOff)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return Build(catalog.Items.Where(item => item is OpenWithItem), hidesTurnedOff, items =>
            [new MenuGroup(MenuKind.OpenWith, [.. items.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)])]);
    }

    /// <summary>The menu under Win+X by its groups, from its top.</summary>
    public static CatalogPage OfWinX(MenuCatalog catalog, bool hidesTurnedOff)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return Build(catalog.Items.Where(item => item is WinXItem), hidesTurnedOff, items =>
            items.Cast<WinXItem>().GroupBy(item => item.Group, StringComparer.OrdinalIgnoreCase).Select(group => new WinXGroup(group.Key, [.. group])));
    }

    /// <summary>What the user made with this app.</summary>
    public static CatalogPage OfOwn(MenuCatalog catalog, bool hidesTurnedOff)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return ByMenu(catalog.OwnCommands, hidesTurnedOff);
    }

    /// <summary>Everything, by the app it belongs to. The items of Windows come last: there are the most of them, and they are
    /// rarely what the user looks for.</summary>
    /// <param name="hasTypes">True for the items of single types of files as well.</param>
    public static CatalogPage ByApp(MenuCatalog catalog, bool hidesTurnedOff, bool hasTypes = false)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return Build(OfApps(catalog, hasTypes), hidesTurnedOff, items => items
            .GroupBy(item => item.Owner.Name, StringComparer.OrdinalIgnoreCase)
            .Select(app => new AppGroup(
                app.Key,
                app.Select(item => item.Owner.Publisher).FirstOrDefault(publisher => publisher is not null),
                // A program opens a hundred types of files, and what does that cannot be changed: it must not hide the rest.
                [.. app.OrderBy(item => item.Menu).ThenBy(item => !item.CanBeSwitched).ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)]))
            .OrderBy(group => OrderOf(group.Items[0].Owner)).ThenBy(group => group.Name, StringComparer.CurrentCultureIgnoreCase));
    }

    /// <summary>All items of an app that are turned off together.</summary>
    /// <returns>None when the item is of Windows or of an unknown app: these have nothing else in common.</returns>
    public static IReadOnlyList<MenuItem> OfSameApp(MenuCatalog catalog, MenuItem item, bool hasTypes)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(item);

        return item.Owner is { Name: { } app, IsWindows: false } ? [.. OfApps(catalog, hasTypes).Where(other => string.Equals(other.Owner.Name, app, StringComparison.OrdinalIgnoreCase))] : [];
    }

    /// <summary>What removed apps have left behind, turned off or not.</summary>
    /// <param name="hasTypes">True for the items of single types of files as well.</param>
    public static CatalogPage OfLeftovers(MenuCatalog catalog, bool hasTypes)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return new CatalogPage([.. Leftovers.In(ItemsOf(catalog, hasTypes).Select(catalog.WholeOf).DistinctBy(item => item.Id, StringComparer.OrdinalIgnoreCase))], HiddenCount: 0);
    }

    /// <summary>What one of the known items stands for in the menus of this computer.</summary>
    public static CatalogPage OfKnown(MenuCatalog catalog, KnownItem known, bool hidesTurnedOff) => ByMenu(Adviser.ItemsOf(catalog, known), hidesTurnedOff);

    /// <summary>What is new in the menus, by the app it belongs to. What is turned off stays in the list: the user has just done that.</summary>
    public static CatalogPage OfNews(MenuCatalog catalog, IReadOnlyList<NewsEntry> news)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(news);

        var items = MenuNews.ById(catalog);
        return new CatalogPage(
            [
                .. news.Select(entry => (Entry: entry, Item: items.GetValueOrDefault(entry.Id))).Where(found => found.Item is not null)
                    .Select(found => new NewItem(found.Item!, found.Entry))
                    .GroupBy(item => item.Item.Owner.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(app => new NewsGroup(
                        app.Key,
                        app.Select(item => item.Item.Owner.Publisher).FirstOrDefault(publisher => publisher is not null),
                        [.. app.OrderBy(item => item.Item.Menu).ThenBy(item => item.Item.Name, StringComparer.CurrentCultureIgnoreCase)]))
                    .OrderBy(group => OrderOf(group.Items[0].Owner)).ThenBy(group => group.Name, StringComparer.CurrentCultureIgnoreCase),
            ],
            HiddenCount: 0);
    }

    /// <summary>To be offered for a file is no item of the app: turning off all of an app leaves that as it is.</summary>
    private static IEnumerable<MenuItem> OfApps(MenuCatalog catalog, bool hasTypes) => ItemsOf(catalog, hasTypes).Where(item => item is not OpenWithItem);

    private static IEnumerable<MenuItem> ItemsOf(MenuCatalog catalog, bool hasTypes) =>
        hasTypes ? catalog.Items.Concat(catalog.ItemsOfTypes).DistinctBy(item => item.Id, StringComparer.OrdinalIgnoreCase) : catalog.Items;

    private static CatalogPage ByMenu(IEnumerable<MenuItem> items, bool hidesTurnedOff) => Build(items, hidesTurnedOff, shown => shown
        .GroupBy(item => item.Menu)
        .OrderBy(menu => menu.Key is MenuKind.Both ? -1 : (int)menu.Key)
        .Select(menu => new MenuGroup(menu.Key,
        [
            .. menu.OrderBy(item => OrderOf(item.Owner))
                .ThenBy(item => item.Owner.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase),
        ])));

    private static CatalogPage Build(IEnumerable<MenuItem> items, bool hidesTurnedOff, Func<IEnumerable<MenuItem>, IEnumerable<ItemGroup>> group)
    {
        // What Windows shows another item for is none that anybody would find in a menu.
        var all = items.Where(item => item is not NewFileItem { IsTakenByPackage: true }).ToList();
        var shown = hidesTurnedOff ? all.FindAll(item => item.State is not MenuItemState.Disabled) : all;
        return new CatalogPage([.. group(shown).Where(part => part.Items.Count > 0)], all.Count - shown.Count);
    }

    private static int OrderOf(OwnerApp owner) => owner.IsWindows ? 2 : owner.Name is null ? 1 : 0;
}

public abstract record ItemGroup(IReadOnlyList<MenuItem> Items);

public sealed record MenuGroup(MenuKind Menu, IReadOnlyList<MenuItem> Items) : ItemGroup(Items);

/// <summary>The items of one of the keys a type of files has.</summary>
public sealed record TypeGroup(TypeKey Key, IReadOnlyList<MenuItem> Items) : ItemGroup(Items);

/// <param name="Menu">Null for what Windows adds to the menu of a shortcut for the thing it leads to.</param>
public sealed record ClickedGroup(MenuKind? Menu, IReadOnlyList<ClickedItem> Entries) : ItemGroup([.. Entries.Select(entry => entry.Item)]);

/// <summary>The items of "New" on one side of the line in it.</summary>
public sealed record NewFileGroup(bool IsAboveLine, IReadOnlyList<MenuItem> Items) : ItemGroup(Items);

/// <param name="Folder">The name of its folder.</param>
public sealed record WinXGroup(string Folder, IReadOnlyList<MenuItem> Items) : ItemGroup(Items);

/// <summary>What is new of an app.</summary>
/// <param name="Name">Null for the items nobody knows the app of.</param>
public sealed record NewsGroup(string? Name, string? Publisher, IReadOnlyList<NewItem> News) : ItemGroup([.. News.Select(entry => entry.Item)]);

public sealed record NewItem(MenuItem Item, NewsEntry Entry);

/// <param name="Name">Null for the items nobody knows the app of.</param>
public sealed record AppGroup(string? Name, string? Publisher, IReadOnlyList<MenuItem> Items) : ItemGroup(Items)
{
    /// <summary>True when it makes sense to turn all of it off. The items of Windows and those of unknown apps have nothing else in
    /// common, and a single item has a switch of its own.</summary>
    public bool IsSeparateApp => Name is not null && Items is [{ Owner.IsWindows: false }, ..] && Items.Count(PickedItems.Allows) > 1;
}
