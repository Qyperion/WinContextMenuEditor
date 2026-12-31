using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Clicked;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Application.Names;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.OpenWith;
using WinContextMenuEditor.Application.Policies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>What to read beside the common places.</summary>
/// <param name="Type">The type of files the user looks at.</param>
/// <param name="HasAllTypes">True for the items of every type as well.</param>
/// <param name="Clicked">The single file, folder or drive the user looks at.</param>
public sealed record CatalogScope(FileType? Type = null, bool HasAllTypes = false, ClickedThing? Clicked = null);

public sealed class MenuCatalogReader(
    IRegistry registry, ITextResources texts, IFiles files, IPackages packages, IFileTypes types, IWindowsFeatures features, IMenuFiles menuFiles, IShortcuts shortcuts, ItemNames names)
{
    // One reading at a time: they share what is known of files and classes.
    private readonly Lock _reading = new();

    // Whose class is which does not change while the user goes from one type to another, and takes the most time to read.
    private Sources? _last;

    /// <summary>What was known at the last reading.</summary>
    private Sources Known => _last ??= Sources.Open(registry, texts, files, packages, names, []);

    /// <summary>Reads the menus anew. It takes noticeable time: not for the thread of a window.</summary>
    public MenuCatalog Read(CatalogScope? scope = null)
    {
        lock (_reading)
            return ReadAll(scope ?? new CatalogScope());
    }

    /// <summary>Reads another registry and other files in the same way.</summary>
    /// <param name="isTrusted">False for what somebody else wrote: then nothing it names on other computers is looked for.</param>
    internal MenuCatalogReader Over(IRegistry otherRegistry, IMenuFiles otherFiles, bool isTrusted)
    {
        var local = isTrusted ? null : new WithoutNetwork(files, texts);
        return new MenuCatalogReader(otherRegistry, local ?? texts, local ?? files, packages, types, features, otherFiles, shortcuts, names);
    }

    /// <summary>The same catalog for another type of files or another thing. Only that is read.</summary>
    public MenuCatalog With(MenuCatalog catalog, CatalogScope scope)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(scope);

        lock (_reading)
            return ReadTypes(catalog, scope);
    }

    /// <summary>Finds out what the types of files have by the names of the keys. Nobody has to wait for that who wants something else meanwhile.</summary>
    public TypePlaces ReadTypePlaces(MenuCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return new TypePlaces(registry, types, catalog.Extensions);
    }

    /// <summary>Finds where else files have an item.</summary>
    /// <inheritdoc cref="SameItemReader.Read"/>
    public SameItems? SameAs(MenuCatalog catalog, TypePlaces places, MenuItem item)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(places);

        lock (_reading)
            return new SameItemReader(registry, new FileTypeReader(registry, types, Known.Classic, Known.ClassNames)).Read(catalog, places, item);
    }

    /// <summary>The items of a place that no type of files has, so that the catalog does not tell of them.</summary>
    internal IReadOnlyList<ClassicMenuItem> ReadAlone(MenuPlace place)
    {
        lock (_reading)
        {
            var classic = Known.Classic;
            return [.. classic.Read(place, []), .. classic.ReadDragging(place, [])];
        }
    }

    /// <summary>The place as the items here have it.</summary>
    internal MenuPlace Named(MenuPlace place)
    {
        lock (_reading)
            return Known.ClassNames.Named(place);
    }

    private MenuCatalog ReadAll(CatalogScope scope)
    {
        var gaps = new List<ReadProblem>();
        var sources = Sources.Open(registry, texts, files, packages, names, gaps);
        var (packaged, classic) = (new PackagedMenuReader(sources.Manifests, sources.Owners, sources.Blocked, names), sources.Classic);

        var commands = packaged.Commands().ToLookup(command => command.ClassId == OwnPackage.Class);
        var extensions = ReadExtensions();
        var order = Try(() => NewFileOrder.Read(registry), new NewFileOrder([], IsKept: false, IsThere: false), NewFileOrder.Key.ToString(), gaps);
        var ofFiles = new FileItemReader(registry, menuFiles, shortcuts, sources.Texts, sources.Owners);
        var own = new ModernMenuReader(registry, sources.Owners, sources.Blocked, hasPackage: commands[true].Any(command => !command.IsInNoMenu));
        var (arrangement, ofApps, ofWindows) = Try(
            () => ReadArranged(sources, [.. commands[false]], commands[true].FirstOrDefault()?.Package.FamilyName), (null, [.. commands[false]], []), ArrangedMenu.Key.ToString(), gaps);
        _last = sources;

        // Share of the modern menu is told of by an extension of the classic one.
        var common = ReadCommon(classic, gaps).ToList();
        var actions = arrangement is null ? new ActionsMenuReader(registry, files, features, sources.Manifests, names).Read() : null;
        return ReadTypes(
            new MenuCatalog(
                [
                    // The package of this app stands for the commands of the user, which are listed each on its own.
                    .. ofApps,
                    .. own.Read().Select(verb => arrangement?.OwnCommands?.Problem is { } problem ? verb with { Problems = [.. verb.Problems, problem] } : verb),
                    .. new SystemCommandReader(registry, sources.Classes, sources.Texts, sources.Owners, names).Read(isArranged: arrangement is not null, common.OfType<ShellExtension>()),
                    .. actions is null ? [] : new[] { actions },
                    .. ofWindows,
                    .. packaged.Extensions(),
                    .. common,
                    .. MenuPlace.Common.SelectMany(place => classic.ReadDragging(place, gaps)),
                    .. PlacesWithOwn().SelectMany(place => classic.Read(place, [])).Where(item => item is ShellVerb { IsOwn: true }),
                    .. ReadNewFiles(sources, extensions, order),
                    .. ofFiles.SendTo(gaps),
                    .. ofFiles.WinX(gaps),
                    .. new OpenWithPrograms(registry, sources.Texts, sources.Owners).Read(gaps),
                ],
                gaps)
            {
                KnowsPackages = sources.Manifests.AreListed,
                Extensions = extensions,
                Arrangement = arrangement,
                NewFiles = order,
                Policies = [.. Enum.GetValues<MenuPolicy>().Where(policy => Try(() => policy.IsSetIn(registry), otherwise: false, policy.KeyIn(Hive.LocalMachine).Path, gaps))],
            },
            scope);
    }

    /// <summary>The items of "New". Of what both a key and a package have, Windows takes that of the package.</summary>
    private IEnumerable<MenuItem> ReadNewFiles(Sources sources, IReadOnlyList<string> extensions, NewFileOrder order)
    {
        var reader = new NewFileReader(registry, sources.Texts, sources.Owners);
        var ofPackages = reader.ReadPackaged(sources.Manifests).ToList();
        return [.. reader.Read(extensions, order, types, ofPackages), .. ofPackages];
    }

    /// <summary>Tells of the commands of apps where the menu that the user can arrange has them, and finds those of Windows that only that menu has.</summary>
    /// <param name="ownFamilyName">See <see cref="ArrangedMenu.Read"/>.</param>
    private (MenuArrangement? Arrangement, IReadOnlyList<PackagedCommand> OfApps, IReadOnlyList<SwitchedCommand> OfWindows) ReadArranged(
        Sources sources, IReadOnlyList<PackagedCommand> commands, string? ownFamilyName)
    {
        var menu = new ArrangedMenu(registry);
        if (menu.Read(ownFamilyName) is not { } arrangement)
            return (null, commands, []);

        var reader = new ArrangedMenuReader(menu, sources.Texts, sources.Owners);
        return (arrangement, [.. commands.Select(reader.Placed)], [.. reader.Commands()]);
    }

    /// <summary>The items of the common places. Folders and drives are opened by one of them, and that one stays on.</summary>
    private IEnumerable<ClassicMenuItem> ReadCommon(ClassicMenuReader classic, List<ReadProblem> gaps) =>
        MenuPlace.Common.SelectMany(place => classic.Read(place, gaps)).Select(item =>
            // Turned off by another program it may come back, but not for all users: the helper leaves it alone.
            item is not ShellVerb verb || (verb.Key.Hive is Hive.CurrentUser && verb.State is MenuItemState.Disabled) || !DoubleClick.OpensFolders(registry, verb) ? item
                : item with { Lock = verb.State is MenuItemState.Disabled && !verb.IsOffForAll ? ItemLock.OfAllUsers : ItemLock.OpensFiles });

    private MenuCatalog ReadTypes(MenuCatalog catalog, CatalogScope scope)
    {
        var reader = new FileTypeReader(registry, types, Known.Classic, Known.ClassNames);
        return catalog with
        {
            Type = scope.Type is { } type ? reader.Read(type) : null,
            ItemsOfTypes = scope.HasAllTypes ? reader.ReadAll(catalog.Extensions) : [],
            Clicked = scope.Clicked is { } thing ? new ClickedMenuReader(registry, reader, catalog.Items).Read(thing) : null,
        };
    }

    /// <summary>A setting nobody may read keeps the items from nobody.</summary>
    private static T Try<T>(Func<T> read, T otherwise, string key, List<ReadProblem> gaps)
    {
        try
        {
            return read();
        }
        catch (UnauthorizedAccessException)
        {
            gaps.Add(new ReadProblem(ReadProblemKind.KeyUnreadable, key));
            return otherwise;
        }
    }

    private List<string> ReadExtensions() =>
    [
        .. SubKeysOf(RegistryLocation.Classes).Where(FileFilter.IsExtension).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase),
    ];

    /// <summary>The types of files the user has made commands for. All of those are listed with the other commands of the user, though
    /// the rest of these places is not.</summary>
    private IEnumerable<MenuPlace> PlacesWithOwn() =>
        SubKeysOf($@"{RegistryLocation.Classes}\{FileType.Associations}").Distinct(StringComparer.OrdinalIgnoreCase).Select(name => new FileType(name)).Concat(FileType.Special)
            .Select(type => new MenuPlace(FileType.Special.Contains(type) ? type.Key : $@"{FileType.Associations}\{type.Key}")).Distinct()
            .Where(place => SubKeysOf($@"{RegistryLocation.Classes}\{place.ClassKey}\shell").Any(name => name.StartsWith(OwnCommand.KeyPrefix, StringComparison.OrdinalIgnoreCase)));

    private IEnumerable<string> SubKeysOf(string path)
    {
        foreach (var hive in new[] { Hive.CurrentUser, Hive.LocalMachine })
        {
            IReadOnlyList<string> subKeys;
            try
            {
                subKeys = registry.Read(new RegistryLocation(hive, path))?.SubKeys ?? [];
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var name in subKeys)
                yield return name;
        }
    }

    private sealed record Sources(BlockedClasses Blocked, FileOwners Owners, ItemTexts Texts, PackageManifests Manifests, ComClasses Classes, FileClassNames ClassNames, ClassicMenuReader Classic)
    {
        public static Sources Open(IRegistry registry, ITextResources texts, IFiles files, IPackages packages, ItemNames names, ICollection<ReadProblem> gaps)
        {
            var blocked = BlockedClasses.Read(registry, gaps);
            var owners = new FileOwners(files);
            var itemTexts = new ItemTexts(texts);
            var manifests = PackageManifests.Read(packages, gaps);
            var classes = new ComClasses(registry, itemTexts, owners, manifests);
            var classNames = new FileClassNames(registry, files, texts);
            return new Sources(blocked, owners, itemTexts, manifests, classes, classNames, new ClassicMenuReader(registry, classes, itemTexts, owners, blocked, names, classNames));
        }
    }
}
