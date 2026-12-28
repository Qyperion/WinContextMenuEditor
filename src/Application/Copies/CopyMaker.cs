using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.OpenWith;
using WinContextMenuEditor.Application.Policies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Copies;

/// <param name="LeftOut">The names of the items that could not be read whole, or could not be put back from a copy.</param>
public sealed record MadeCopy(MenuCopy Copy, IReadOnlyList<string> LeftOut);

/// <summary>Makes a copy of what the menus hold.</summary>
/// <param name="appMenus">What the extensions of apps add by the settings of these apps.</param>
/// <param name="profile">The folder of the user.</param>
public sealed class CopyMaker(IRegistry registry, IMenuFiles files, IShortcuts shortcuts, AppMenuSettings appMenus, string profile)
{
    private static readonly Hive[] Hives = [Hive.CurrentUser, Hive.LocalMachine];

    private readonly CopyForm _form = new(profile, shortcuts);

    /// <param name="catalog">Read with the items of all types.</param>
    public MadeCopy Make(MenuCatalog catalog, CopyOrigin origin)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        List<string> leftOut = [], leftOutIds = [];
        var blocked = BlockedMarks();
        var items = new List<CopiedItem>();

        // What this app does not change is no part of a copy: what opens the files, and what programs and shortcuts have for all users. Of the latter it is
        // whether this user has turned it off.
        foreach (var same in catalog.AllItems.Where(item => (item.Lock is null or ItemLock.TooLarge || item.IsLockedForAll) && item is not SwitchedCommand && CopyIds.Of(item) is not null).GroupBy(item => CopyIds.Of(item)!, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if (CopyOf([.. same], blocked) is { } copy && CopyCheck.Allows(copy))
                {
                    items.Add(copy);
                    continue;
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A part of it would look like the whole.
            }

            leftOut.Add(same.First().Name);
            leftOutIds.Add(same.Key);
        }

        AddModernMenu(items);
        var known = items.SelectMany(BlockedBy).ToHashSet();
        items.AddRange(blocked.Where(marks => !known.Contains(marks.Key)).Select(marks => new CopiedBlock([.. marks])));
        items.AddRange(catalog.AllItems.Select(appMenus.Read).OfType<AppMenuState>().DistinctBy(state => state.Menu.App).Select(CopyOf));
        items.AddRange(SwitchesIn(catalog));
        items.AddRange(Enum.GetValues<MenuPolicy>().Select(policy => new CopiedPolicy(policy, policy.IsSetIn(registry))));
        items.Add(new CopiedFirstMenu(new FirstMenu(registry).Registered));
        items.Add(new CopiedOrder([.. catalog.NewFiles.Extensions.Distinct(StringComparer.OrdinalIgnoreCase).Where(extension => extension == NewFileKeys.Folder || FileFilter.IsExtension(extension))], catalog.NewFiles.IsKept));
        return new MadeCopy(new MenuCopy(origin, items) { HasArrangedMenu = catalog.Arrangement is not null, HasItemsLockedForAll = items.OfType<CopiedClassic>().Any(CopyCheck.IsLockedForAll), LeftOut = leftOutIds is [] ? null : leftOutIds }, leftOut);
    }

    /// <summary>Makes a copy of single commands of the user.</summary>
    /// <exception cref="IOException">One of them is gone.</exception>
    /// <exception cref="UnauthorizedAccessException"/>
    public MenuCopy MakeOf(IReadOnlyList<OwnCommand> commands, CopyOrigin origin)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(origin);

        var blocked = BlockedMarks();
        return new MenuCopy(origin with { Computer = "" }, [.. commands.SelectMany(command => command.Parts).Select(part => CopyOf([part], blocked) ?? throw new ChangeConflictException(part.Id))]) { IsPartial = true };
    }

    private static IEnumerable<Guid> BlockedBy(CopiedItem item) => (item switch
    {
        CopiedClassic classic => classic.Blocked,
        CopiedPackaged packaged => packaged.Blocked,
        _ => [],
    }).Select(mark => ClassIds.Parse(mark.Value.Name)).OfType<Guid>();

    /// <param name="same">The halves of one item in both hives.</param>
    private CopiedItem? CopyOf(IReadOnlyList<MenuItem> same, ILookup<Guid, CopiedMark> blocked) => same[0] switch
    {
        ClassicMenuItem classic => CopyOf(classic, [.. same.Cast<ClassicMenuItem>()], blocked),
        ModernVerb verb when RegistryTree.Read(registry, verb.Key) is { } tree => new CopiedModern(verb.Key.Name, _form.Of(tree)),
        PackagedItem packaged => new CopiedPackaged(packaged.Id, packaged.ClassId, packaged.RegisteredName, packaged.Owner.Name, [.. blocked[packaged.ClassId]]),
        SystemCommand command => new CopiedStoreCommand(
            command.Key.Name, command.State is MenuItemState.Disabled ? [new CopiedMark(IsForAll: true, _form.Of(VerbMarks.HideByFeature, RegistryValue.OfNumber(VerbMarks.HiddenFeature)))] : []),
        NewFileItem file => CopyOf(file),
        FileItem { File: var file } when files.Read(file) is { } content => _form.Of(file, content, FileNames.Read(files.Read(file.Beside(MenuFile.Names))).Of(FileItemReader.ActivePathOf(file.Name))),
        OpenWithItem program => new CopiedOpenWith(
            program.Key.Name,
            // What programs register themselves is no part of the menus: it may be what opens a type of files.
            program.Key.Hive is Hive.CurrentUser && program.OtherHiveKey is null && RegistryTree.Read(registry, program.Key) is { } tree ? _form.Of(tree) : null,
            MarksOf(program.Key.Path, OpenWithPrograms.Mark)),
        _ => null,
    };

    private CopiedClassic CopyOf(ClassicMenuItem item, IReadOnlyList<ClassicMenuItem> halves, ILookup<Guid, CopiedMark> blocked)
    {
        var copy = new CopiedClassic(item.Place.ClassKey, CopyIds.FolderOf(item), item.Key.Name, Parts: [], Blocked: []);
        copy = copy with
        {
            Parts =
            [
                .. from half in halves.Where(half => !half.IsLockedForAll)
                   let isAside = half is ShellExtension && half.DisableMarks.Any(mark => mark.Kind is DisableMarkKind.MovedAside)
                   select new CopiedPart(half.Key.Hive is Hive.LocalMachine, isAside, _form.Of(TreeAt(half.Key))),
                .. halves.SelectMany(UserMarks.KeysOf).Distinct().Where(key => !halves.Any(half => half.Key.IsSameAs(key))).Select(key => new CopiedPart(IsForAll: false, IsAside: false, _form.Of(TreeAt(key)))),
            ],
        };
        if (copy.Parts.Count == 0)
            copy = copy with { Parts = [new CopiedPart(IsForAll: false, IsAside: false, new CopiedKey("", [], []))] };
        return copy with { Blocked = [.. CopyCheck.ClassesOf(copy).SelectMany(classId => blocked[classId])] };
    }

    private CopiedNewFile CopyOf(NewFileItem file)
    {
        // An installer may have registered the item again since it was turned off, so all the places are asked.
        var parts = from isInClass in new[] { true, false }
                    from isAside in new[] { false, true }
                    let path = NewFileKeys.PathsOf(file.Extension, isInClass ? file.Class : null, isAside ? NewFileKeys.Aside : NewFileKeys.Template).First()
                    from key in NewFileKeys.There(registry, path)
                    select new CopiedTemplate(key.Hive is Hive.LocalMachine, isInClass, isAside, _form.Of(TreeAt(key)));
        var name = CopyKeys.IsOwnClass(file.Class) ? "" : NewFileKeys.TypeName;
        return new CopiedNewFile(
            file.Extension, file.Class,
            registry.Read(new RegistryLocation(Hive.CurrentUser, $@"{RegistryLocation.Classes}\{file.Class}"))?.Values.GetValueOrDefault(name) is { } own ? _form.Of(name, own) : null,
            [.. parts]);
    }

    private static CopiedAppMenu CopyOf(AppMenuState state) => new(state.Menu.App,
    [
        .. state is { IsInSubmenu: { } isInSubmenu, Menu.Submenu: { } submenu } ? [new CopiedSwitch(submenu.Value, submenu.Bits, isInSubmenu)] : Array.Empty<CopiedSwitch>(),
        .. state.Entries.Select(entry => new CopiedSwitch(entry.Entry.Value, entry.Entry.Bits, entry.IsOn)),
    ]);

    private IEnumerable<CopiedMenuSwitch> SwitchesIn(MenuCatalog catalog)
    {
        if (catalog.Arrangement is null)
            return [];

        return new ArrangedMenu(registry).SetByUser().Select(state => new CopiedMenuSwitch(state.Switch.Name, state.IsOn, catalog.NameOf(state.Switch))).Where(CopyCheck.Allows);
    }

    private void AddModernMenu(List<CopiedItem> items)
    {
        var values = registry.Read(RegistryLocation.ModernMenu)?.Values ?? new Dictionary<string, RegistryValue>(StringComparer.Ordinal);
        var menu = new CopiedModernMenu([.. CopyKeys.OfModernMenu.Where(values.ContainsKey).Select(name => _form.Of(name, values[name]))]);
        if (CopyCheck.Allows(menu))
            items.Add(menu);
    }

    private RegistryTree TreeAt(RegistryLocation key) => RegistryTree.Read(registry, key) ?? throw new KeyGoneException(key);

    private ILookup<Guid, CopiedMark> BlockedMarks() => Hives
        .SelectMany(hive => (registry.Read(new RegistryLocation(hive, RegistryLocation.BlockedClasses))?.Values ?? new Dictionary<string, RegistryValue>(StringComparer.Ordinal))
            .Select(value => (Class: ClassIds.Parse(value.Key), Mark: new CopiedMark(hive is Hive.LocalMachine, _form.Of(value.Key, value.Value)))))
        // Under any other name Windows does not find the class.
        .Where(entry => entry.Class is { } classId && string.Equals(entry.Mark.Value.Name, ClassIds.Text(classId), StringComparison.OrdinalIgnoreCase))
        .ToLookup(entry => entry.Class!.Value, entry => entry.Mark);

    private List<CopiedMark> MarksOf(string path, string name) =>
    [
        .. from hive in Hives
           let value = registry.Read(new RegistryLocation(hive, path))?.Values.GetValueOrDefault(name)
           where value is not null
           select new CopiedMark(hive is Hive.LocalMachine, _form.Of(name, value)),
    ];
}
