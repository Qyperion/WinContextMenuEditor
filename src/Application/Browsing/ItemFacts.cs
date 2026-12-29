using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Browsing;

public enum MenuKind
{
    /// <summary>The menu Windows 11 opens first.</summary>
    Modern,

    /// <summary>The one under "Show more options".</summary>
    Classic,

    /// <summary>Only for a command the user made: it is one, though each of the menus has it.</summary>
    Both,

    /// <summary>The classic menu of one type of files or folders.</summary>
    OfType,

    /// <summary>The menu that opens where something is dropped that was dragged with the right button.</summary>
    Dragging,

    /// <summary>The submenu that makes new files.</summary>
    New,
    SendTo,

    /// <summary>The programs that are offered to open a file with.</summary>
    OpenWith,
    WinX,
}

/// <summary>What the kinds of items have in common, though each of them keeps it in its own way.</summary>
public static class ItemFacts
{
    private static readonly HashSet<string> CanBeSigned = new(StringComparer.OrdinalIgnoreCase)
        { ".exe", ".dll", ".com", ".cpl", ".ocx", ".scr", ".msi", ".ps1", ".vbs", ".js", ".wsf" };

    extension(MenuItem item)
    {
        public MenuKind Menu => item switch
        {
            OwnCommand own when own.Parts.Select(part => part.Menu).Distinct().ToList() is var menus => menus is [var only] ? only : MenuKind.Both,
            PackagedCommand or SystemCommand or SwitchedCommand or ActionsMenu or ModernVerb => MenuKind.Modern,
            NewFileItem or PackagedNewFile => MenuKind.New,
            SendToItem => MenuKind.SendTo,
            OpenWithItem => MenuKind.OpenWith,
            WinXItem => MenuKind.WinX,
            ShellExtension { IsForDragging: true } or PackagedExtension { IsForDragging: true } => MenuKind.Dragging,
            ClassicMenuItem { Place.IsFileType: true } when !item.IsOwn => MenuKind.OfType,
            _ => MenuKind.Classic,
        };

        /// <summary>The key the item is registered by; null for an item of a package, and for a command of Windows that has no more than a switch.</summary>
        public RegistryLocation? RegisteredIn => item switch
        {
            ClassicMenuItem classic => classic.Key,
            SystemCommand command => command.MadeBy?.Key ?? command.Key,
            ModernVerb verb => verb.Key,
            OwnCommand own => own.Key,
            NewFileItem file => file.Key,
            OpenWithItem program => program.Key,
            _ => null,
        };

        /// <summary>True for the same item as it was read at another time. An extension has another key once it is turned off or on.</summary>
        public bool IsSameAs(MenuItem other)
        {
            ArgumentNullException.ThrowIfNull(other);

            return string.Equals(item.Id, other.Id, StringComparison.OrdinalIgnoreCase) || (item is ShellExtension one && other is ShellExtension another
                && (one.Place, one.IsForDragging, one.Key.Hive) == (another.Place, another.IsForDragging, another.Key.Hive) && string.Equals(one.Key.Name, another.Key.Name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Every key that makes the item. A command of the user has one for each of its places, and Windows puts those of both
        /// hives together. One that only turns it off for this user makes nothing.</summary>
        public IReadOnlyList<RegistryLocation> AllKeys => item switch
        {
            OwnCommand own => [.. own.Parts.SelectMany(part => part.AllKeys)],
            NewFileItem file => file.Keys,
            _ => [.. new[] { item.RegisteredIn, item.OtherKey }.OfType<RegistryLocation>()],
        };

        /// <summary>That of them which is the same item in the other hive; null for an item of one hive, and for one that has several keys anyway.</summary>
        public RegistryLocation? OtherKey => ((item as SystemCommand)?.MadeBy ?? item as ClassicMenuItem)?.OtherHiveKey ?? (item as OpenWithItem)?.OtherHiveKey;

        /// <summary>The items it is made of, each registered on its own: more than one only for a command of the user. Of a command of Windows that an extension
        /// brings it is that one.</summary>
        public IReadOnlyList<MenuItem> Parts => item switch
        {
            OwnCommand own => own.Parts,
            SystemCommand { MadeBy: { } extension } => [extension],
            _ => [item],
        };

        /// <summary>True for "Share" of either menu: one extension brings both, so they are turned off and on together.</summary>
        public bool IsShare => item.Parts is [ShellExtension extension] && SystemCommandReader.BringsShare(extension);

        /// <summary>True when Windows checks the class against its list of blocked ones. For a command of a <c>shell</c> key that
        /// is not known.</summary>
        public bool CanBeBlocked => item is ShellExtension { ClassId: not null } or PackagedItem;

        /// <summary>False also for a class that Windows itself cannot do without.</summary>
        public bool MayBeBlocked => item.CanBeBlocked && item.ClassOfCode is { } classId && !ClassUses.IsNeverBlocked(classId);

        /// <summary>False for what this app leaves alone for all users: the user may block that for themselves and for nobody else.</summary>
        public bool MayBeBlockedForAll => item.MayBeBlocked && item.Lock is null && !(item is ClassicMenuItem { Place: var place } && MenuKeys.IsOfWhatRuns(place));

        /// <summary>True when it can be deleted. Of a type of files that belongs to all users the helper puts no command back that a class
        /// runs, so it does not take one away either.</summary>
        public bool CanBeDeleted => item is ClassicMenuItem or ModernVerb or OwnCommand or NewFileItem or FileItem or OpenWithItem { Key.Hive: Hive.CurrentUser, OtherHiveKey: null } && item.Lock is null
            && !(item is ShellVerb { Key.Hive: Hive.LocalMachine, Place.IsFileType: true, IsRunByCode: true, IsOwn: false });

        /// <summary>True for an item that a mark of the user alone turns off, whoever it belongs to. Windows heeds one for every command, and for an
        /// extension unless that has its class for a name.</summary>
        public bool IsHiddenByMark => item is ShellVerb or ShellExtension { IsNamedByClass: false };

        /// <summary>True for an item that this app leaves alone for all users, though this one may turn it off for themselves.</summary>
        public bool IsLockedForAll => item.Lock is ItemLock.RunsPrograms or ItemLock.OfAllUsers && item.IsHiddenByMark;

        /// <summary>True for an item of the user that all of them have as well, where this app does not change it for them.</summary>
        internal bool HasLockedHalf => item is ClassicMenuItem { OtherHiveKey: { Hive: Hive.LocalMachine } other } && !MenuKeys.HoldsItem(other);

        /// <summary>True when it can be turned on, or off when it is on, if only for this user. One that is locked for all users comes back when nothing is in the way
        /// but what this user has set, and the list of blocked classes, which belongs to no item.</summary>
        public bool CanBeSwitched => item.Lock is null || (item is ShellVerb or ShellExtension && item.Lock is ItemLock.RunsPrograms or ItemLock.OfAllUsers
            && (item.State is MenuItemState.Disabled ? item.DisableMarks.All(mark => mark.Key.Hive is Hive.CurrentUser || mark.Kind is DisableMarkKind.Blocked) : item.IsHiddenByMark));

        /// <summary>True for a command that this app can have shown to the user only while Shift is held down, whoever it belongs to. An extension and the item of a
        /// package decide that by their own code, and for a command made with this app it is one of its settings.</summary>
        public bool CanBeShownOnlyWithShift => item is ShellVerb { IsOwn: false, NeedsShift: false } && item is { CanBeSwitched: true, State: not MenuItemState.Disabled };

        /// <summary>True for one that needs Shift, and does so for nobody else. What a program has asked for in the key of all users stays.</summary>
        public bool CanBeShownAlways => item is ShellVerb { IsOwn: false, IsOnlyMark: false, NeedsShift: true } verb && verb.ShiftKeys.All(key => key.Hive is Hive.CurrentUser)
            && item is { CanBeSwitched: true, State: not MenuItemState.Disabled };

        /// <summary>True when something keeps it from the menus of all users.</summary>
        public bool IsOffForAll => item.Parts.All(part => part.DisableMarks.Any(mark => mark.Key.Hive is Hive.LocalMachine && mark.Kind is not DisableMarkKind.OffByDefault));

        /// <summary>True when it can be turned off for all users, where the switch does so for this one alone.</summary>
        public bool CanBeTurnedOffForAll => item.Lock is null && item.Parts.Any(part => !part.IsOffForAll && (part is PackagedItem ? part.MayBeBlocked : part.IsHiddenByMark && part.KeyOfAll is not null));

        /// <summary>The key by which the item is there for all users, if this app may change that.</summary>
        internal RegistryLocation? KeyOfAll => item is ClassicMenuItem classic ? new[] { classic.Key, classic.OtherHiveKey }.FirstOrDefault(key => key?.Hive is Hive.LocalMachine && MenuKeys.HoldsItem(key)) : null;

        /// <summary>True when turning the item on, or off when it is on, writes something that applies to all users.</summary>
        public bool NeedsAdministrator => item.State is MenuItemState.Disabled
            // What Windows leaves out for all, each user switches on for themselves.
            ? item.Parts.Any(part => part.DisableMarks.Any(mark => mark.Key.Hive is Hive.LocalMachine && mark.Kind is not DisableMarkKind.OffByDefault) || (part as ShellExtension)?.HalfAsideForAll is not null)
            : item.Parts.Any(part => part.State is not MenuItemState.Disabled && !part.IsHiddenByMark && (part.IsOfAllUsers || (part as ShellExtension)?.OtherHiveKey?.Hive is Hive.LocalMachine));

        /// <summary>True for an item that is registered for all users.</summary>
        public bool IsOfAllUsers => item.Parts.Any(part => part.RegisteredIn?.Hive is Hive.LocalMachine || (part as NewFileItem)?.Keys.Any(key => key.Hive is Hive.LocalMachine) is true);

        /// <summary>True for what the user made with this app.</summary>
        public bool IsOwn => item.Parts is [ShellVerb { IsOwn: true } or ModernVerb, ..];

        /// <summary>True for a command or a submenu with a key of its own: its settings are in the registry, for the user to
        /// change.</summary>
        public bool CanBeEdited => item is IKeyedCommand or OwnCommand && item.Lock is null;

        public bool OpensSubmenu => item.Parts is [IKeyedCommand { OpensSubmenu: true }, ..];

        /// <summary>True for an item that has nothing behind it that could do its work, for good or for now.</summary>
        public bool LacksItsProgram => item.Problems.Any(problem => problem.Kind is ReadProblemKind.FileMissing or ReadProblemKind.FileOutOfReach
            or ReadProblemKind.ClassNotRegistered or ReadProblemKind.ClassOutOfReach or ReadProblemKind.NoAction);

        /// <summary>True for what is registered for a menu and is in none: Windows shows the item of a package in its place, or Explorer cannot load the library that is
        /// all there is of it.</summary>
        public bool IsInNoMenu => item is NewFileItem { IsTakenByPackage: true }
            || (item is ShellExtension or PackagedCommand && item.Problems.Any(problem => problem.Kind is ReadProblemKind.FileForOtherProcessor));

        /// <summary>The only extensions of the files it is shown for; none when it is for files of any, and for a condition that nobody but Windows understands.</summary>
        public IReadOnlyList<string> OnlyExtensions => item switch
        {
            ShellVerb { Condition: { } condition } => FileFilter.Understood(condition)?.Extensions ?? [],
            ModernVerb verb => verb.Extensions,
            _ => [],
        };

        /// <summary>What it is shown for, with the types of files that a command is limited to in the place of all files.</summary>
        public IReadOnlyList<MenuPlace> NarrowedPlaces
        {
            get
            {
                // An extension of the classic menu is there for more than what it brings into the modern one.
                List<MenuPlace> places = [.. (item is SystemCommand ? [item] : item.Parts).SelectMany(part => FileFilter.Narrowed(part.Places, part.OnlyExtensions)).Distinct()];

                // One of the menus may have it for all of them.
                return places.Contains(MenuPlace.AllFiles) ? item.Places : places;
            }
        }

        /// <summary>The menus this item is in.</summary>
        public IReadOnlyList<ClickTarget> Targets => [.. Enum.GetValues<ClickTarget>().Where(target => target.Shows(item))];

        /// <summary>The program or the library of the item, if it is on this computer and of a kind that can be signed.</summary>
        public string? SignedFile =>
            item.Owner.File is { } file && item.Problems.All(problem => problem.Kind is not ReadProblemKind.FileMissing)
            // The library behind a class may be called anything.
            && (item.ClassOfCode is not null || CanBeSigned.Contains(Path.GetExtension(file)))
            && Path.IsPathFullyQualified(file) && !WithoutNetwork.IsOnNetwork(file) ? file : null;

        /// <summary>The class whose code stands behind the item, if it has one.</summary>
        public Guid? ClassOfCode => item switch
        {
            ShellVerb verb => verb.HandlerClassId,
            ShellExtension extension => extension.ClassId,
            PackagedItem packaged => packaged.ClassId,
            SystemCommand command => command.HandlerClassId,
            _ => null,
        };
    }

    extension(ShellExtension extension)
    {
        /// <summary>The key that all users have of an extension of this one, where it lies aside and this app may bring it back.</summary>
        internal RegistryLocation? HalfAsideForAll => extension.OtherHiveKey is { Hive: Hive.LocalMachine } other && other == HandlerFolder.AsideKeyOf(other) && MenuKeys.HoldsItem(other) ? other : null;
    }
}
