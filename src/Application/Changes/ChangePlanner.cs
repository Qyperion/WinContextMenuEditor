using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.OpenWith;
using WinContextMenuEditor.Application.Policies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Changes;

/// <summary>Turns what the user asks for into writes. It reads the registry anew: the catalog may be older than the last change of
/// another program.</summary>
/// <remarks>Each method fails with an <see cref="UnauthorizedAccessException"/> when a key it would move or delete cannot be read
/// whole, since it could not be brought back.</remarks>
public sealed class ChangePlanner(IRegistry registry, IMenuFiles files, IShortcuts shortcuts, IFileTypes types, MenuCatalog catalog)
{
    private readonly Lazy<HashSet<string>> _opening = new(() => ClassesThatOpen(registry, types, catalog.Extensions));

    public CommandPlanner Commands { get; } = new(registry);

    public NewFilePlanner NewFiles { get; } = new(registry, [.. catalog.Items.OfType<NewFileItem>()]);

    public SendToPlanner SendTo { get; } = new(registry, files, shortcuts);

    public WinXPlanner WinX { get; } = new(registry, files, shortcuts, [.. catalog.Items.OfType<WinXItem>()]);

    public OpenWithPlanner OpenWith { get; } = new(registry);

    public ChangePlan Set(MenuPolicy policy, bool isSet) => policy.Set(registry, isSet);

    /// <summary>Moves one of the switches of the menu that the user can arrange.</summary>
    /// <exception cref="ProtectedMenuException"/>
    public ChangePlan Switch(MenuSwitch option, bool isOn) => new ArrangedMenu(registry).Switch(option, isOn);

    /// <summary>Puts a command of an app into the main menu, or under "App extensions". Windows has one switch for all commands of a package, so they go
    /// together.</summary>
    /// <exception cref="ProtectedMenuException"/>
    public ChangePlan Place(PackagedCommand command, bool isInMainMenu)
    {
        ArgumentNullException.ThrowIfNull(command);

        var others = catalog.OthersOfPackage(command);
        return new ArrangedMenu(registry).Place(command.Package.FamilyName, isInMainMenu, others.Count == 0 ? command.Name : command.Package.DisplayName, [command, .. others]);
    }

    /// <summary>Puts the commands of the user into the main menu, or under "App extensions".</summary>
    /// <param name="familyName">That of the registered package of this app.</param>
    /// <exception cref="ProtectedMenuException"/>
    public ChangePlan PlaceOwnCommands(string familyName, bool isInMainMenu) => new ArrangedMenu(registry).Place(familyName, isInMainMenu, subject: "", items: []);

    /// <summary>Has the modern menu open again where the value of a switch keeps it from that. What is switched on or off stays so.</summary>
    /// <exception cref="ProtectedMenuException"/>
    public ChangePlan PutRight(MenuSwitch option)
    {
        ArgumentNullException.ThrowIfNull(option);

        var isOwn = option.FamilyName is { } family && OwnPackage.IsFamily(family);
        return new ArrangedMenu(registry).PutRight(option, isOwn ? "" : catalog.NameOf(option) ?? option.Name, [.. catalog.ItemsOf(option)]);
    }

    /// <summary>Does the same to several items as a single change. Those it cannot be done to are only named in the plan: one of them must not
    /// keep all the others from it.</summary>
    /// <param name="kind">To turn them on or off, for this user or for all, to have them shown only with Shift or always, or to delete them.</param>
    /// <param name="items">Of a command of the user a part is enough. What is on or off already, or gone, is left out. One that was a leftover when
    /// it was read, and is none in the catalog, is left alone: its app was only being updated then.</param>
    /// <param name="app">The app all of them belong to; null when they have nothing in common but that the user has picked them.</param>
    public ChangePlan ForSeveral(ChangeKind kind, IReadOnlyList<MenuItem> items, string? app = null) => ForSeveral(new Wish(kind), items, app);

    private ChangePlan ForSeveral(Wish wish, IReadOnlyList<MenuItem> items, string? app)
    {
        ArgumentNullException.ThrowIfNull(items);

        var kind = wish.Kind;
        var (back, unsure) = kind is ChangeKind.Delete ? NoLeftoversOf(items) : ([], []);
        var asked = items.Except(back).Except(unsure).Select(catalog.WholeOf).DistinctBy(item => item.Id, StringComparer.OrdinalIgnoreCase).Where(item => wish.Of(item) switch
        {
            ChangeKind.TurnOff => item.State is not MenuItemState.Disabled,
            // One that only this user has is off for everybody once it is off for them.
            ChangeKind.TurnOffForAllUsers => item.State is not MenuItemState.Disabled || item.CanBeTurnedOffForAll,
            ChangeKind.TurnOn => item.State is MenuItemState.Disabled,
            ChangeKind.ShowOnlyWithShift => item.State is not MenuItemState.Disabled && item is not ShellVerb { NeedsShift: true },
            ChangeKind.ShowAlways => item is ShellVerb { NeedsShift: true },
            ChangeKind.Delete => true,
            _ => throw new ArgumentOutOfRangeException(nameof(wish), kind, message: null),
        }).ToList();

        List<MenuItem> changed = [], left = [];
        foreach (var item in asked)
        {
            if (!MayBe(wish.Of(item), item))
                left.Add(item);
            else if (asked.Count == 1 && !(kind is ChangeKind.Delete && ChangesDoubleClick(wish, item)))
                changed.Add(item); // what keeps it from being changed is told as for any other, but nobody is asked whether to delete what stays
            else if (WritesAlone(wish, item) is not { } alone)
                left.Add(item);
            else if (alone.Count > 0)
                changed.Add(item);
        }

        // What none of them does alone they may do together.
        var together = changed.Count > 1 && ChangesDoubleClick(wish, changed);
        if (together)
        {
            List<MenuItem> kept = [];
            foreach (var item in changed)
                (ChangesDoubleClick(wish, [.. kept, item]) ? left : kept).Add(item);
            changed = kept;
        }

        left.AddRange(unsure.Where(item => WritesAlone(wish, item) is not { Count: 0 }));

        // What lies in a key that is deleted goes with it, though it would not be deleted alone.
        var writes = WritesFor(wish, changed);
        var deleted = writes.Writes.OfType<KeyWrite>().Where(write => kind is ChangeKind.Delete && write.After is null).Select(write => write.Key).ToList();
        changed.AddRange(left.FindAll(item => item.RegisteredIn is { } key && deleted.Exists(other => MenuKeys.IsAtOrIn(key, other))));

        return Plan(kind, changed is [var only] ? only.Name : app ?? "", changed, writes) with
        {
            LeftAlone = left = [.. left.Except(changed)],
            CameBack = back,
            KeepsDoubleClick = together || left.Exists(item => item.Parts.Any(part => part.Lock is ItemLock.OpensFiles)
                || (kind is ChangeKind.Delete && OpensFiles(item)) || ChangesDoubleClick(wish, item)),
        };
    }

    /// <summary>False when this app does not do that to the item.</summary>
    private bool MayBe(ChangeKind kind, MenuItem item) => kind switch
    {
        ChangeKind.Delete => item.CanBeDeleted && !OpensFiles(item),
        ChangeKind.TurnOffForAllUsers => item.Lock is null && !item.HasLockedHalf,
        ChangeKind.ShowOnlyWithShift => item.CanBeShownOnlyWithShift,
        ChangeKind.ShowAlways => item.CanBeShownAlways,
        _ => item.CanBeSwitched,
    };

    /// <summary>The items that were leftovers when they were read, and are none now.</summary>
    /// <returns>Those that work again, and those of which that cannot be told.</returns>
    private (List<MenuItem> Back, List<MenuItem> Unsure) NoLeftoversOf(IReadOnlyList<MenuItem> items)
    {
        List<MenuItem> back = [], unsure = [];
        var gone = items.Where(item => Leftovers.ReasonOf(item) is not null).ToList();
        var known = gone.Count == 0 ? null : catalog.AllItems.Concat(catalog.OwnCommands).ToLookup(item => item.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var item in gone)
        {
            var now = known![item.Id].FirstOrDefault() ?? catalog.Find(item);
            if (now is { LacksItsProgram: false } && now.Problems.All(problem => problem.Kind is not ReadProblemKind.KeyUnreadable))
                back.Add(item);
            else if (now is null || Leftovers.ReasonOf(now) is null)
                unsure.Add(item);
        }

        return (back, unsure);
    }

    /// <summary>True for a program that a double-click opens files with by its own key. What cannot start them any more opens none.</summary>
    private bool OpensFiles(MenuItem item) => item is OpenWithItem program && Leftovers.ReasonOf(item) is null && _opening.Value.Contains($@"{OpenWithPrograms.Folder}\{program.Key.Name}");

    /// <summary>The user may have chosen a program also for files that are registered nowhere else.</summary>
    internal static HashSet<string> ClassesThatOpen(IRegistry registry, IFileTypes types, IReadOnlyList<string> extensions)
    {
        var chosen = registry.Read(new RegistryLocation(Hive.CurrentUser, RegistryLocation.ChosenPrograms))?.SubKeys ?? [];
        return extensions.Concat(chosen).Where(FileFilter.IsExtension).Distinct(StringComparer.OrdinalIgnoreCase).Select(types.ClassOf).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <param name="subject">The item, or the app all of the items belong to.</param>
    public ChangePlan TurnOff(IReadOnlyList<MenuItem> items, string subject) => Plan(ChangeKind.TurnOff, subject, items, WritesFor(new Wish(ChangeKind.TurnOff), items));

    /// <summary>Removes every mark, whichever program set it and for whomever.</summary>
    public ChangePlan TurnOn(IReadOnlyList<MenuItem> items, string subject) => Plan(ChangeKind.TurnOn, subject, items, WritesFor(new Wish(ChangeKind.TurnOn), items));

    /// <summary>Turns off what the user had turned off before, of however many apps.</summary>
    /// <param name="items">A command of the user is turned off as a whole when a part of it is among them.</param>
    /// <param name="forAll">The ids of those that they had turned off for all users; null to turn all of them off for this one alone.</param>
    public ChangePlan TurnOffAgain(IReadOnlyList<MenuItem> items, IReadOnlySet<string>? forAll = null)
    {
        ArgumentNullException.ThrowIfNull(items);

        List<MenuItem> whole = [.. items.Select(catalog.WholeOf).DistinctBy(item => item.Id, StringComparer.OrdinalIgnoreCase)];
        return ForSeveral(new Wish(ChangeKind.TurnOff, forAll), whole, app: null) with { Kind = ChangeKind.TurnOffAgain };
    }

    private WriteList WritesFor(Wish wish, IReadOnlyList<MenuItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        var writes = new WriteList(registry, files);
        switch (wish.Kind)
        {
            case ChangeKind.TurnOff or ChangeKind.TurnOffForAllUsers:
                TurnOff(writes, items, item => wish.Of(item) is ChangeKind.TurnOffForAllUsers);
                break;
            case ChangeKind.TurnOn:
                TurnOn(writes, items);
                break;
            case ChangeKind.ShowOnlyWithShift:
                // One that is gone by now would leave nothing but the mark.
                foreach (var verb in items.OfType<ShellVerb>().Where(verb => registry.Read(verb.Key) is not null))
                    UserMarks.AskForShift(writes, verb.Key);
                break;
            case ChangeKind.ShowAlways:
                foreach (var verb in items.OfType<ShellVerb>())
                    UserMarks.AskForShiftNoMore(writes, verb.Key);
                break;
            default:
                Delete(writes, items);
                break;
        }

        return writes;
    }

    /// <returns>None for an item that is so already, or gone. Null for one that would have the whole change fail: a part of it cannot be read, the
    /// helper does not take its keys, or a double-click would do something else afterwards.</returns>
    private IReadOnlyList<ChangeWrite>? WritesAlone(Wish wish, MenuItem item)
    {
        try
        {
            var writes = WritesFor(wish, [item]).Writes;
            return MenuKeys.Allow(registry, [.. writes.Where(write => write.IsOfMachine).Cast<RegistryWrite>()]) && DoubleClick.IsKept(registry, writes) ? writes : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private bool ChangesDoubleClick(Wish wish, params IReadOnlyList<MenuItem> items)
    {
        try
        {
            return !DoubleClick.IsKept(registry, WritesFor(wish, items).Writes);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <param name="isToBeForAll">True for one of the items to turn it off for all users, when it is there for them. By itself that is done for this user alone,
    /// wherever Windows heeds it.</param>
    private static void TurnOff(WriteList writes, IReadOnlyList<MenuItem> items, Func<MenuItem, bool> isToBeForAll)
    {
        var turnedOff = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (item, isForAll) in items.SelectMany(item => item.Parts, (item, part) => (Part: part, IsForAll: isToBeForAll(item))).Where(IsWanted).OrderBy(entry => HiveOf(entry.Part)))
        {
            switch (item)
            {
                // A mark in one hive is enough for the keys of the same name in both.
                case ShellVerb verb when isForAll && verb.KeyOfAll is { } ofAll && turnedOff.Add(verb.Key.Path):
                    Mark(writes, ofAll, VerbMarks.ForPrograms, RegistryValue.OfText(""));
                    break;
                // One that is gone by now would leave nothing but the mark.
                case ShellVerb verb when turnedOff.Add(verb.Key.Path) && writes.Registry.Read(verb.Key) is not null:
                    UserMarks.Add(writes, verb.Key);
                    break;
                case ShellExtension extension when turnedOff.Add(extension.Key.Path):
                    TurnOff(writes, extension, isForAll);
                    break;
                case ModernVerb verb:
                    Mark(writes, verb.Key, CommandValues.TurnedOff, RegistryValue.OfText(""));
                    break;
                case OpenWithItem program:
                    Mark(writes, program.Key, OpenWithPrograms.Mark, RegistryValue.OfText(""));
                    break;
                case NewFileItem file:
                    NewFilePlanner.TurnOff(writes, file);
                    break;
                case SendToItem target:
                    SendToPlanner.TurnOff(writes, target);
                    break;
                case WinXItem shortcut:
                    WinXPlanner.TurnOff(writes, shortcut);
                    break;
                case SystemCommand command when writes.Registry.Read(command.Key) is not null:
                    StoredCommand.TurnOff(writes, command.Key);
                    break;
                case SwitchedCommand command:
                    Switch(writes, command, isOn: false);
                    break;
                case PackagedItem packaged:
                    Block(writes, packaged.ClassId, isForAll && packaged.MayBeBlocked ? Hive.LocalMachine : Hive.CurrentUser);
                    break;
            }
        }

        // What is off for this user may still be turned off for the others.
        static bool IsWanted((MenuItem Part, bool IsForAll) entry) => entry.IsForAll
            ? entry.Part.Lock is null && (entry.Part.State is not MenuItemState.Disabled || entry.Part.CanBeTurnedOffForAll)
            : entry.Part.CanBeSwitched && entry.Part.State is not MenuItemState.Disabled;
    }

    private static void TurnOff(WriteList writes, ShellExtension extension, bool isForAll)
    {
        var ofUser = HandlerFolder.ActiveKeyOf(extension.Key).In(Hive.CurrentUser);
        var ofAll = ofUser.In(Hive.LocalMachine);
        if (isForAll || extension.IsNamedByClass)
        {
            foreach (var key in new[] { extension.Key, extension.OtherHiveKey }.OfType<RegistryLocation>())
                writes.Move(key, HandlerFolder.AsideKeyOf(key));
            return;
        }

        // What the user has there of their own is put aside, and then the mark takes its place: that of all users would come forward otherwise.
        if (!UserMarks.AreAllAt(writes.Registry, ofUser))
            writes.Move(ofUser, HandlerFolder.AsideKeyOf(ofUser));
        if (writes.Registry.Read(ofAll) is not null)
            UserMarks.Add(writes, ofAll, extension.ClassId);
    }

    private static void TurnOn(WriteList writes, IReadOnlyList<MenuItem> items)
    {
        foreach (var item in items.SelectMany(item => item.Parts).Where(item => item.CanBeSwitched))
        {
            switch (item)
            {
                case ShellVerb verb:
                    if (UserMarks.AreAllAt(writes.Registry, verb.Key))
                        UserMarks.TakeAway(writes, verb.Key);

                    // Where that mark counts, a dash may stand before the class: see StoredCommand. With the class back the mark would not be told any more.
                    var marks = VerbMarks.Of(MergedKey.Read(writes.Registry, verb.Key.Path));
                    if (marks.Any(mark => mark.Kind is DisableMarkKind.HideBasedOnVelocityId))
                        StoredCommand.NameClass(writes, verb.Key);
                    Unmark(writes, marks);
                    break;
                case ModernVerb verb:
                    writes.Set(verb.Key, CommandValues.TurnedOff, value: null);
                    Unmark(writes, BlockedClasses.Read(writes.Registry, []).MarksOf(OwnPackage.Class));
                    break;
                case NewFileItem file:
                    NewFilePlanner.TurnOn(writes, file);
                    break;
                case OpenWithItem program:
                    Unmark(writes, program.DisableMarks);
                    break;
                case SendToItem target:
                    SendToPlanner.Show(writes, target.File);
                    break;
                case WinXItem shortcut:
                    WinXPlanner.TurnOn(writes, shortcut);
                    break;
                case SystemCommand command when writes.Registry.Read(command.Key) is not null:
                    StoredCommand.TurnOn(writes, command.Key, SystemCommandReader.ClassOf(command.Key.Name));
                    break;
                case SwitchedCommand command:
                    Switch(writes, command, isOn: true);
                    break;
                case ShellExtension extension:
                    TurnOn(writes, extension);
                    break;
            }

            if (item is ShellExtension or PackagedItem && item.ClassOfCode is { } classId)
                Unmark(writes, BlockedClasses.Read(writes.Registry, []).MarksOf(classId));
        }
    }

    private static void TurnOn(WriteList writes, ShellExtension extension)
    {
        // Where the key of all users is in its place, whatever lies aside there keeps nothing out of the menu.
        var back = new[] { extension.Key, extension.OtherHiveKey is { Hive: Hive.LocalMachine } ? extension.HalfAsideForAll : extension.OtherHiveKey }.OfType<RegistryLocation>()
            .Where(key => key.Hive is Hive.CurrentUser || key == HandlerFolder.AsideKeyOf(key)).ToHashSet();
        var active = HandlerFolder.ActiveKeyOf(extension.Key).In(Hive.CurrentUser);
        var aside = HandlerFolder.AsideKeyOf(active);
        var hidden = UserMarks.ClassIn(writes.Registry.Read(active)?.Values.GetValueOrDefault(""));
        var isMarked = !extension.IsNamedByClass && UserMarks.TakeOut(writes, active);

        // What the user has of their own was put aside for the mark, and comes back in its place. An older one of another class stays where it is.
        if (isMarked && writes.Registry.Read(aside) is { } own && (ClassIds.Parse(own.Values.GetValueOrDefault("")?.Text) is not { } itsClass || itsClass == hidden))
            back.Add(aside);
        if (isMarked && UserMarks.AreAllAt(writes.Registry, active))
            writes.Delete(active);
        foreach (var key in back)
            MoveBack(writes, key);
        if (isMarked)
        {
            UserMarks.DeleteEmpty(writes, aside.Parent!);
            UserMarks.DeleteEmpty(writes, active.Parent!);
        }
    }

    /// <summary>Forbids the class of an extension or of a packaged command, in both menus and in all places at once.</summary>
    public ChangePlan Block(MenuItem item, Hive hive)
    {
        ArgumentNullException.ThrowIfNull(item);

        var writes = new WriteList(registry, files);
        if (item.ClassOfCode is { } classId && (hive is Hive.LocalMachine ? item.MayBeBlockedForAll : item.MayBeBlocked))
            Block(writes, classId, hive);

        return Plan(hive is Hive.LocalMachine ? ChangeKind.BlockForAllUsers : ChangeKind.Block, item.Name, [item], writes);
    }

    private static void Delete(WriteList writes, IReadOnlyList<MenuItem> items)
    {
        List<RegistryLocation> hidden = [];

        // Its own commands go with the key of a program, and none of them is what a double-click does once the program is gone.
        foreach (var part in items.SelectMany(item => item.Parts).Where(part => part.CanBeDeleted).OrderByDescending(part => part is OpenWithItem))
        {
            switch (part)
            {
                case NewFileItem file:
                    NewFilePlanner.Delete(writes, file);
                    break;
                case WinXItem shortcut:
                    WinXPlanner.Delete(writes, shortcut);
                    break;
                case FileItem target:
                    writes.Set(target.File, content: null);
                    break;
                case { RegisteredIn: { } key }:
                    if (part is ShellVerb && IsHidden(key))
                        hidden.Add(key);
                    writes.Delete(key);
                    if (part is ClassicMenuItem { Key.Hive: Hive.LocalMachine })
                        UserMarks.TakeAwayOfGone(writes, key);
                    break;
            }
        }

        // Of a command in both hives one key may have the mark. That is deleted, and what the other hive has of it is still off: what an installer writes for all
        // users goes to the key of the user where there is one for the mark, so whoever deletes one half need not know of the other.
        foreach (var key in hidden.Where(key => MergedKey.Read(writes.Registry, key.Path).Exists && !IsHidden(key)))
            UserMarks.Add(writes, key);

        bool IsHidden(RegistryLocation key) => VerbMarks.Of(MergedKey.Read(writes.Registry, key.Path)).Count > 0;
    }

    private static Hive HiveOf(MenuItem item) => item.RegisteredIn?.Hive ?? Hive.CurrentUser;

    private static void Block(WriteList writes, Guid classId, Hive hive)
    {
        var list = new RegistryLocation(hive, RegistryLocation.BlockedClasses);
        if (BlockedClasses.Read(writes.Registry, []).MarksOf(classId).All(mark => mark.Key != list))
            writes.Set(list, ClassIds.Text(classId), RegistryValue.OfText(""));
    }

    /// <summary>An item that is gone by now would come back as a key with nothing but the mark.</summary>
    private static void Mark(WriteList writes, RegistryLocation key, string name, RegistryValue value)
    {
        if (writes.Registry.Read(key) is not null)
            writes.Set(key, name, value);
    }

    private static void Switch(WriteList writes, SwitchedCommand command, bool isOn)
    {
        if (ArrangedMenu.SwitchAt(command.Key) is { } option)
            ArrangedMenu.Set(writes, option, isOn);
    }

    private static void Unmark(WriteList writes, IReadOnlyList<DisableMark> marks)
    {
        foreach (var (kind, key, name) in marks)
        {
            if (name is null)
                continue;

            // The other flags of a command are its own.
            var value = kind is DisableMarkKind.CommandFlags ? writes.Registry.Read(key)?.Values.GetValueOrDefault(name) : null;
            writes.Set(key, name, value?.WithoutBits(VerbMarks.Separator));
        }
    }

    private static void MoveBack(WriteList writes, RegistryLocation key)
    {
        var (aside, active) = (HandlerFolder.AsideKeyOf(key), HandlerFolder.ActiveKeyOf(key));

        // An installer may have registered the extension again since it was turned off. What it wrote is newer.
        if (writes.Registry.Read(active) is null)
            writes.Move(aside, active);
        else
            writes.Delete(aside);
    }

    /// <summary>What is to be done to each of several items.</summary>
    /// <param name="ForAll">The ids of those that are turned off for all users, as far as they are there for them, while the others are turned off for this one alone.</param>
    private readonly record struct Wish(ChangeKind Kind, IReadOnlySet<string>? ForAll = null)
    {
        public ChangeKind Of(MenuItem item) =>
            Kind is ChangeKind.TurnOff && ForAll is { } ids && item.CanBeTurnedOffForAll && item.Parts.Any(part => ids.Contains(part.Id)) ? ChangeKind.TurnOffForAllUsers : Kind;
    }

    private ChangePlan Plan(ChangeKind kind, string subject, IReadOnlyList<MenuItem> items, WriteList writes) =>
        new(kind, subject, items, writes.Writes, AlsoAffectedBy(writes, items)) { LeftOut = LeftOutBy(registry, catalog, writes, items) };

    /// <summary>The commands that disappear from the classic menu with the classes the writes block.</summary>
    /// <param name="items">Those the user asks to change.</param>
    internal static IReadOnlyList<PackagedCommand> LeftOutBy(IRegistry registry, MenuCatalog catalog, WriteList writes, IReadOnlyList<MenuItem> items)
    {
        if (!writes.Writes.Any(write => write is ValueWrite { Key.IsBlockedClasses: true }))
            return [];

        var others = catalog.Items.OfType<PackagedCommand>().ToList();
        var before = LeftOutCommands.Find(others, BlockedClasses.Read(registry, []));
        var after = LeftOutCommands.Find(others, BlockedClasses.Read(writes.Registry, []));
        var asked = items.Select(item => item.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return
        [
            .. others.Where(command => !asked.Contains(command.Id))
                .Select(command => command with { LeftOut = [.. after[command.Id].ExceptBy(before[command.Id].Select(left => left.Place), left => left.Place)] })
                .Where(command => command.LeftOut.Count > 0),
        ];
    }

    /// <summary>The other items of the classes the writes block or let go.</summary>
    private List<MenuItem> AlsoAffectedBy(WriteList writes, IReadOnlyList<MenuItem> items)
    {
        var classes = writes.Writes.OfType<ValueWrite>()
            .Where(write => write.Key.IsBlockedClasses)
            .Select(write => ClassIds.Parse(write.Name)).ToHashSet();
        var asked = items.Select(item => item.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. catalog.AllItems.Where(item => item.CanBeBlocked && classes.Contains(item.ClassOfCode) && !asked.Contains(item.Id))];
    }
}
