using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Names;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

internal sealed class ClassicMenuReader(IRegistry registry, ComClasses classes, ItemTexts texts, FileOwners owners, BlockedClasses blocked, ItemNames names, FileClassNames classNames)
{
    /// <summary>Windows prints by it what is dragged to a printer, and shows it in no menu.</summary>
    private const string ForPrinters = "printto";

    /// <param name="gaps">Takes the keys that could not be listed.</param>
    public IEnumerable<ClassicMenuItem> Read(MenuPlace place, ICollection<ReadProblem> gaps)
    {
        var named = classNames.Named(place);
        return
        [
            .. ItemKeys($@"{RegistryLocation.Classes}\{place.ClassKey}\shell", gaps).Where(key => !EntryNames.Order.Equals(key.Location.Name, ForPrinters)).Select(key => names.Named(Verb(named, key))),
            .. Extensions(named, HandlerFolder.OfMenu, gaps),
        ];
    }

    /// <summary>What the place adds to the menu of dragging.</summary>
    public IEnumerable<ShellExtension> ReadDragging(MenuPlace place, ICollection<ReadProblem> gaps) => Extensions(place, HandlerFolder.OfDragging, gaps);

    private IEnumerable<ShellExtension> Extensions(MenuPlace place, string folder, ICollection<ReadProblem> gaps) =>
        new[] { false, true }.SelectMany(isMovedAside =>
            ItemKeys($@"{RegistryLocation.Classes}\{place.ClassKey}\shellex\{(isMovedAside ? HandlerFolder.Aside(folder) : folder)}", gaps)
                .Select(key => names.Named(Extension(place, key, isMovedAside) with { IsForDragging = folder == HandlerFolder.OfDragging })));

    private ShellVerb Verb(MenuPlace place, ItemKey key)
    {
        var verb = MergedKey.Read(registry, key.Location.Path);
        var command = verb.Child("command");
        var explorerCommand = StoredCommand.ClassIn(verb.Text(VerbMarks.Handler));
        var (handlerId, handler, program, problem, startsNothing) = BehindOf(verb);
        var nothing = startsNothing ? new ReadProblem(ReadProblemKind.NoAction, key.Location.ToString()) : null;
        var shiftKeys = verb.All(CommandValues.Shift).Select(stored => stored.Key).ToList();

        return new ShellVerb
        {
            Place = place,
            Key = key.Location,
            OtherHiveKey = key.OtherHive,
            Name = texts.Shown(verb.Text("MUIVerb"))
                ?? texts.Shown(verb.Text(""))
                // Such a handler gives the text by its code, so the name of its class comes closest.
                ?? (explorerCommand is null ? null : handler?.Name)
                ?? texts.OfSystemVerb(key.Location.Name)
                ?? key.Location.Name,
            Owner = KeyMaker.OwnerOf(registry, [key.Location, key.OtherHive], handler?.App ?? program?.App ?? OwnerOfText(verb) ?? OwnerApp.Unknown, problem ?? nothing),
            Icon = owners.IconFrom(verb.Text("Icon")) ?? handler?.Icon ?? program?.Icon,
            Command = command.Text(""),
            HandlerClassId = handlerId,
            IsRunByCode = MenuKeys.IsRunByCode(verb) || MenuKeys.IsRunByCode(command),
            IsNamedByCode = explorerCommand is not null,
            OpensSubmenu = OpensSubmenu(verb),
            AsAdministrator = !OpensSubmenu(verb) && CommandLine.Parse(command.Text("") ?? "").AsAdministrator,
            Condition = verb.Text(CommandValues.Condition),
            NeedsShift = shiftKeys.Count > 0,
            ShiftKeys = shiftKeys,
            IsOnlyMark = key.OtherHive is null && shiftKeys.Contains(key.Location) && UserMarks.AreAllAt(registry, key.Location) && key.Location.Hive is Hive.CurrentUser,
            DisableMarks = VerbMarks.Of(verb),
            AreMarksComplete = verb.Problems.Count == 0,
            WorksAlone = problem is not null && BehindOf(MergedKey.Read(registry, key.Location.Path, key.Location.Hive), OnlyFor(key.Location)) is { Problem: null, StartsNothing: false },
            Problems =
            [
                .. verb.Problems,
                .. command.Problems,
                .. new[] { problem, nothing }.OfType<ReadProblem>(),
            ],
        };
    }

    /// <summary>Tells what does the work of a command.</summary>
    /// <param name="classesOnly">The hive that classes are looked for in; null for both.</param>
    private Behind BehindOf(MergedKey verb, Hive? classesOnly = null)
    {
        var command = verb.Child("command");
        var commandLine = command.Text("");
        // An entry of a submenu may be a command of a class of files as well, and has a dash there once it is turned off.
        var (explorerCommand, stateHandler) = (StoredCommand.ClassIn(verb.Text(VerbMarks.Handler)), ClassIds.Parse(verb.Text("CommandStateHandler")));
        var ownHandler = explorerCommand ?? ClassIds.Parse(command.Text("DelegateExecute"));
        var handlerId = ownHandler ?? ClassIds.Parse(verb.Child("DropTarget").Text("CLSID"));
        var opensSubmenu = OpensSubmenu(verb);
        var hasCommandLine = !string.IsNullOrWhiteSpace(commandLine);

        // What would run a command is of no use to a submenu, and Windows does not ask for it. It asks the class that is all of the item.
        // Without the class of its drop target Windows runs the command line. Without one of the others the command does nothing.
        var handler = handlerId is { } id ? classes.Read(id, classesOnly, isOfCommand: true) : null;
        if (handler is { Problem: not null } && explorerCommand is null && (opensSubmenu || (ownHandler is null && hasCommandLine)))
            handler = null;
        var program = handler is null && hasCommandLine ? owners.OfCommand(commandLine!) : null;
        if (opensSubmenu && program is { Problem: not null })
            program = null;

        var problem = handler?.Problem ?? program?.Problem ?? (stateHandler is { } state ? classes.Read(state, classesOnly, isOfCommand: true).Problem : null); // no command is shown without it
        var startsNothing = handler is null && !opensSubmenu && !hasCommandLine && verb.Problems.Count == 0 && command.Problems.Count == 0;
        return new Behind(handlerId, handler, program, problem, startsNothing);
    }

    private static bool OpensSubmenu(MergedKey verb) => verb.Has("SubCommands") || verb.Has("ExtendedSubCommandsKey") || verb.HasSubKey("ExtendedSubCommandsKey");

    /// <summary>The classes that count for a key alone. Whoever else uses the computer has none of those of this user.</summary>
    private static Hive? OnlyFor(RegistryLocation key) => key.Hive is Hive.LocalMachine ? Hive.LocalMachine : null;

    private ShellExtension Extension(MenuPlace place, ItemKey key, bool isMovedAside)
    {
        // The user may only have a mark there, which says nothing of the item itself.
        var hidden = key.Location.Hive is Hive.LocalMachine ? UserMarks.OfExtension(registry, HandlerFolder.ActiveKeyOf(key.Location)) : null;
        var handler = MergedKey.Read(registry, key.Location.Path, hidden is null ? null : Hive.LocalMachine);
        var stored = handler.Text("");
        var isNamedByClass = ClassIds.Parse(key.Location.Name) is not null;
        var classId = ClassIds.Parse(key.Location.Name) ?? ClassIds.Parse(stored);
        var comClass = classId is { } id ? classes.Read(id) : null;
        var classAlone = comClass is { Problem: not null } ? ClassIds.Parse(key.Location.Name) ?? ClassIds.Parse(MergedKey.Read(registry, key.Location.Path, key.Location.Hive).Text("")) : null;

        // Either the key is named by the class and its value describes it, or the other way round.
        var givenName = isNamedByClass ? texts.Shown(ClassIds.Parse(stored) is null ? stored : null) : key.Location.Name;

        return new ShellExtension
        {
            Place = place,
            Key = key.Location,
            OtherHiveKey = key.OtherHive,
            Name = comClass?.Name ?? givenName ?? comClass?.FileDescription ?? key.Location.Name,
            Owner = KeyMaker.OwnerOf(registry, [key.Location, key.OtherHive], comClass?.App ?? OwnerApp.Unknown, comClass?.Problem),
            Icon = comClass?.Icon,
            ClassId = classId,
            Fit = comClass?.Fit ?? LibraryFit.Fits,
            DisableMarks =
            [
                .. isMovedAside ? [new DisableMark(DisableMarkKind.MovedAside, key.Location, ValueName: null)] : Array.Empty<DisableMark>(),
                .. hidden is not null ? [hidden] : Array.Empty<DisableMark>(),
                .. classId is { } blockable ? blocked.MarksOf(blockable) : [],
            ],
            AreMarksComplete = handler.Problems.Count == 0 && blocked.IsComplete,
            WorksAlone = classAlone is { } alone && classes.Read(alone, OnlyFor(key.Location)).Problem is null,
            Problems =
            [
                .. handler.Problems,
                .. classId is null && handler.Problems.Count == 0
                    ? [new ReadProblem(ReadProblemKind.NoClassId, key.Location.ToString())]
                    : new[] { comClass?.Problem }.OfType<ReadProblem>(),
            ],
        };
    }

    /// <summary>A submenu runs nothing itself; the library its text comes from still tells whose it is.</summary>
    private OwnerApp? OwnerOfText(MergedKey verb)
    {
        var reference = verb.Text("MUIVerb") ?? verb.Text("");
        return reference is ['@', not '{', ..] && reference.LastIndexOf(',') is > 1 and var comma
            && owners.OfFile(reference[1..comma]) is { Problem: null } owner
                ? owner.App
                : null;
    }

    private IEnumerable<ItemKey> ItemKeys(string path, ICollection<ReadProblem> gaps)
    {
        var allOfUser = SubKeys(new RegistryLocation(Hive.CurrentUser, path), gaps);
        var ofMachine = SubKeys(new RegistryLocation(Hive.LocalMachine, path), gaps);
        var ofUser = allOfUser.Where(key => !MakesNoItem(key, isBesideOther: OfSameName(key, ofMachine) is not null)).ToList();

        return
        [
            .. ofUser.Select(key => new ItemKey(key, OfSameName(key, ofMachine))),
            .. ofMachine.Select(key => new ItemKey(key, OfSameName(key, ofUser))),
        ];

        static RegistryLocation? OfSameName(RegistryLocation key, IReadOnlyList<RegistryLocation> others) =>
            others.FirstOrDefault(other => string.Equals(other.Name, key.Name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>True for a key of the user that has only to do with the item of all users.</summary>
    private bool MakesNoItem(RegistryLocation key, bool isBesideOther)
    {
        try
        {
            return registry.Read(key) is { } content && UserMarks.MakesNoItem(key, content, isBesideOther);
        }
        catch (UnauthorizedAccessException)
        {
            // It is told as an item that nobody can read.
            return false;
        }
    }

    private IReadOnlyList<RegistryLocation> SubKeys(RegistryLocation location, ICollection<ReadProblem> gaps)
    {
        try
        {
            return [.. (registry.Read(location)?.SubKeys ?? []).Select(location.Child)];
        }
        catch (UnauthorizedAccessException)
        {
            gaps.Add(new ReadProblem(ReadProblemKind.KeyUnreadable, location.ToString()));
            return [];
        }
    }

    private readonly record struct ItemKey(RegistryLocation Location, RegistryLocation? OtherHive);

    /// <param name="Problem">Why it does not work; null when it does, as far as anybody can tell.</param>
    private sealed record Behind(Guid? HandlerId, ComClass? Handler, FileOwner? Program, ReadProblem? Problem, bool StartsNothing);
}
