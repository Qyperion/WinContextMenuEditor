using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Clicked;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>Says what the catalog holds in the words of the user.</summary>
internal static class Wording
{
    private const int NamedTypes = 3;
    private const int NamedItems = 4;

    public static (string Title, string Hint) Of(ClickTarget target) => target switch
    {
        ClickTarget.Files => (UiText.Files, UiText.FilesHint),
        ClickTarget.Folders => (UiText.Folders, UiText.FoldersHint),
        ClickTarget.FolderBackground => (UiText.FolderBackground, UiText.FolderBackgroundHint),
        ClickTarget.Desktop => (UiText.Desktop, UiText.DesktopHint),
        ClickTarget.Drives => (UiText.Drives, UiText.DrivesHint),
        ClickTarget.ThisPC => (UiText.ThisPC, UiText.ThisPCHint),
        ClickTarget.RecycleBin => (UiText.RecycleBin, UiText.RecycleBinHint),
        ClickTarget.Libraries => (UiText.Libraries, UiText.LibrariesHint),
        ClickTarget.Dragging => (UiText.Dragging, UiText.DraggingHint),
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, message: null),
    };

    public static string Of(MenuKind menu) => menu switch
    {
        MenuKind.Modern => UiText.ModernMenu,
        MenuKind.Classic => UiText.ClassicMenu,
        MenuKind.OfType => UiText.FileTypes,
        MenuKind.Dragging => UiText.Dragging,
        MenuKind.New => UiText.NewFiles,
        MenuKind.SendTo => UiText.SendTo,
        MenuKind.OpenWith => UiText.OpenWith,
        MenuKind.WinX => UiText.WinX,
        _ => UiText.BothMenus,
    };

    public static string Of(FileType type) => type.Key switch
    {
        ['.', ..] extension => UiText.FilesWithExtension(extension),
        "text" => UiText.TypeText,
        "document" => UiText.TypeDocument,
        "image" => UiText.TypeImage,
        "video" => UiText.TypeVideo,
        "audio" => UiText.TypeAudio,
        "compressed" => UiText.TypeCompressed,
        "system" => UiText.TypeSystem,
        "Directory.Document" => UiText.TypeFolderDocument,
        "Directory.Image" => UiText.TypeFolderImage,
        "Directory.Video" => UiText.TypeFolderVideo,
        "Directory.Audio" => UiText.TypeFolderAudio,
        "lnkfile" => UiText.TypeShortcut,
        "Launcher.ImmersiveApplication" => UiText.TypeAppShortcut,
        "Launcher.DesktopPackagedApplication" => UiText.TypeDesktopAppShortcut,
        "exefile" => UiText.TypeProgram,
        "Unknown" => UiText.TypeUnknown,
        var other => other,
    };

    public static string HintOf(TypeKeyRole role) => role switch
    {
        TypeKeyRole.Program => UiText.KeyOfProgramHint,
        TypeKeyRole.NoProgram => UiText.KeyWithoutProgramHint,
        TypeKeyRole.Type => UiText.KeyOfTypeHint,
        _ => UiText.KeyOfKindHint,
    };

    /// <summary>Why the menu of a single thing has the item, and what may keep it out.</summary>
    public static string SourceOf(ClickedItem entry) => string.Join(" · ", new[]
    {
        // Windows has these for certain files, and not for the place.
        entry.Item is SwitchedCommand { Files: not SwitchedFor.AllFiles } ? PlacesOf(entry.Item, isWhole: false)
            // Shortcuts and programs are types of Windows itself, and open by themselves.
            : entry.From.Role is TypeKeyRole.Program && FileType.Of(entry.From.Place) is null ? UiText.FromProgram
            : PlacesOf(FileFilter.Narrowed(new[] { entry.From.Place }, entry.Item.OnlyExtensions), isWhole: false),
        entry.Item is ShellVerb { NeedsShift: true } ? UiText.OnlyWithShift : "",
        // One about the extension was checked.
        entry.Item is ShellVerb { Condition: not null, OnlyExtensions.Count: 0 } ? UiText.OnlyIfConditionHolds : "",
        entry.CoveredBy is not null ? UiText.ShownByAnother : "",
    }.Where(text => text.Length > 0));

    /// <summary>What the user should know of the thing and of what is listed for it.</summary>
    /// <param name="isMeasured">True when each extension and app was asked: then its line says whether it adds anything.</param>
    public static IEnumerable<string> NotesOf(ClickedThing thing, bool isMeasured)
    {
        if (thing.LeadsTo is { } target)
            yield return target.IsGuessed ? UiText.ThingLeadsToGone(target.Path) : UiText.ThingLeadsTo(target.Path);
        if (thing.IsGuessed)
            yield return UiText.ThingGuessed;
        if (string.Equals(thing.Path, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), StringComparison.OrdinalIgnoreCase))
            yield return UiText.ThingIsDesktop;
        if (!isMeasured)
            yield return UiText.ThingDecides;
    }

    public static string GlyphOf(ClickedThing thing) => thing.Kind switch
    {
        ClickedKind.File => "\uE8A5",
        ClickedKind.Folder => "\uE8B7",
        ClickedKind.Drive => "\uEDA2",
        _ => "\uE8F1",
    };

    /// <summary>Why the item cannot be changed; empty when it can.</summary>
    public static string LockOf(MenuItem item) => item.Lock switch
    {
        null => "",

        // Nothing opens without it either way.
        ItemLock.OpensFiles when Leftovers.ReasonOf(item) is not null => UiText.LockOpensGone,
        ItemLock.OpensFiles => UiText.LockOpensFiles,
        ItemLock.RunsPrograms => WithWayOut(UiText.LockRunsPrograms, item),
        ItemLock.OfAllUsers => WithWayOut(UiText.LockOfAllUsers, item),
        ItemLock.TooLarge => UiText.LockTooLarge,
        ItemLock.OnlyInWindows => UiText.OnlyInWindows,
        ItemLock.OnlyWithItsApp => UiText.LockOnlyWithItsApp(AppOf(item)),
        ItemLock.KeptByWindows => UiText.LockKeptByWindows,
        ItemLock.UntilItsAppsAreOff => UiText.LockUntilItsAppsAreOff,
        _ => throw new ArgumentOutOfRangeException(nameof(item), item.Lock, message: null),
    };

    /// <summary>An extension that no switch turns off is kept out of the menus by blocking its class, which the user may do for themselves.</summary>
    private static string WithWayOut(string reason, MenuItem item) => item is { MayBeBlocked: true, State: not MenuItemState.Disabled } ? UiText.Sentences(reason, UiText.BlockInstead(UiText.BlockForUser)) : reason;

    /// <summary>What the switch does not do, where nothing says so already: it is only for this user, or all there is to change. Empty when neither is so.</summary>
    public static string LimitOf(MenuItem item) => item switch
    {
        { IsLockedForAll: true, Lock: ItemLock.RunsPrograms } => UiText.OnlyForYouRunsPrograms,
        { IsLockedForAll: true } => UiText.OnlyForYouOfAllUsers,
        { IsOfAllUsers: true } when !item.NeedsAdministrator && item.Parts.Any(part => part.IsHiddenByMark) => UiText.SwitchIsForYou,
        _ => "",
    };

    /// <summary>What else goes or stays with the item; empty when there is nothing of that. With its class more is gone than the switch takes away.</summary>
    public static string ExtentOf(MenuItem item) => item.IsShare && item.DisableMarks.All(mark => mark.Kind is not DisableMarkKind.Blocked) ? UiText.ShareIsInBothMenus : "";

    /// <summary>The menu an item is in, for where only one of the two rows of "Share" is told of.</summary>
    public static string MenuOf(MenuItem item) => Of(item.IsShare ? MenuKind.Both : item.Menu);

    /// <summary>How the user gets to the menu.</summary>
    /// <param name="first">The menu a right-click opens; null when it cannot be told, and then what Windows does by itself counts.</param>
    /// <param name="arrangement">That of the modern menu, if it can be arranged: that one opens with Shift+F10 as well.</param>
    /// <param name="isOwn">True when the group has nothing but what the user made: that is in no menu it was not made for.</param>
    public static string HintOf(MenuKind menu, MenuKind? first, MenuArrangement? arrangement, bool isOwn) => (menu, first) switch
    {
        (MenuKind.Both, _) => UiText.BothMenusHint,
        (MenuKind.OfType, _) => UiText.FileTypesGroupHint,
        (MenuKind.Dragging, _) => UiText.DraggingGroupHint,
        (MenuKind.New or MenuKind.SendTo or MenuKind.OpenWith or MenuKind.WinX, _) => "",
        (MenuKind.Modern, MenuKind.Classic) when isOwn => UiText.ModernMenuReplacedForOwn,
        (MenuKind.Modern, MenuKind.Classic) => UiText.ModernMenuReplaced,
        (MenuKind.Modern, _) => UiText.ModernMenuHint,
        (_, MenuKind.Classic) => UiText.ClassicMenuOpensFirst,
        _ when arrangement is null => UiText.ClassicMenuHint,
        _ => arrangement.HasMoreOptions ? UiText.ClassicMenuShiftOrMoreHint : UiText.ClassicMenuShiftHint,
    };

    /// <summary>Which part of the modern menu has the item, in a few words; empty for one that is off, and where the menu has no parts.</summary>
    public static string ArrangedIn(MenuItem item, MenuCatalog catalog) => (catalog.PlaceOf(item), item.Menu) switch
    {
        (null, _) => "",
        _ when item.State is MenuItemState.Disabled => "",
        (ArrangedPlace.Nowhere, MenuKind.Both) => UiText.OnlyInClassicMenuNow,
        (ArrangedPlace.Nowhere, _) => UiText.NotShownNow,
        // Neither is a part of the classic menu.
        (_, MenuKind.Both) => "",
        (ArrangedPlace.MainMenu, _) => UiText.InMainMenu,
        _ => UiText.AppExtensions,
    };

    public static string Of(MenuItemState state) => state switch
    {
        MenuItemState.Enabled => UiText.StateOn,
        MenuItemState.Disabled => UiText.StateOff,
        _ => UiText.StateUnknown,
    };

    public static string AppOf(MenuItem item) => item.Owner.Name ?? (item.IsOwn ? UiText.MadeByYou : UiText.UnknownApp);

    /// <param name="isWhole">False for a list, where a few types of files stand for all of them.</param>
    public static string PlacesOf(MenuItem item, bool isWhole) => item switch
    {
        SwitchedCommand { Files: SwitchedFor.Pictures } => UiText.TypeImage,
        SwitchedCommand { Files: SwitchedFor.Printable } => UiText.PrintableFiles,
        _ when item.Places.Contains(MenuPlace.AllFiles) && item.Parts.All(part => part is ModernVerb { NamePattern: not null }) => $"{PlacesOf(item.Places, isWhole)} · {UiText.OnlyIfConditionHolds}",
        _ when item.Parts.All(part => part is ShellVerb { NeedsShift: true }) => $"{PlacesOf(item.NarrowedPlaces, isWhole)} · {UiText.OnlyWithShift}",
        _ => PlacesOf(item.NarrowedPlaces, isWhole),
    };

    /// <inheritdoc cref="PlacesOf(MenuItem, bool)"/>
    public static string PlacesOf(IReadOnlyList<MenuPlace> places, bool isWhole)
    {
        // Packages name an extension by itself, and so does a list of several.
        var types = places.Where(place => place.IsFileType).Select(place => FileType.Of(place) is { IsExtension: true, Key: var extension } ? extension : Of(place))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var named = isWhole || types.Count <= NamedTypes ? types : types[..NamedTypes];
        var text = UiText.Listed(places.Where(place => !place.IsFileType).Select(Of).Concat(named));
        return named.Count < types.Count ? UiText.MoreTypes(text, types.Count - named.Count) : text;
    }

    /// <summary>The places of the same item. Only the first few types of files are named: "Images" says more than an extension, and that more than the class of a
    /// program.</summary>
    public static string PlacesOf(IEnumerable<MenuItem> items) =>
        PlacesOf(items.SelectMany(item => item.NarrowedPlaces).Distinct().OrderBy(place => FileType.Of(place) switch { null => 2, { IsExtension: true } => 1, _ => 0 }).ToList(), isWhole: false);

    /// <summary>What tells the item from the others beside its app: where it is shown, or what it is about.</summary>
    public static string SubjectOf(MenuItem item) => item switch
    {
        NewFileItem file => file.Extension,
        PackagedNewFile file => file.Extension,
        WinXItem { IsOfWindows: true } shortcut => shortcut.AsAdministrator ? UiText.AsAdministrator : "",
        FileItem { Target.Length: > 0, AsAdministrator: true } shortcut => $"{shortcut.Target} · {UiText.AsAdministrator}",
        FileItem { Target.Length: > 0 } shortcut => shortcut.Target,
        FileItem file => file.File.Name,
        OpenWithItem program => program.Key.Name,
        _ => PlacesOf(item, isWhole: false),
    };

    /// <summary>What a new file has in it.</summary>
    public static string Of(NewFileTemplate template) => template.Content switch
    {
        NewFileContent.Empty => UiText.ContentEmpty,
        NewFileContent.Text => template.Detail,
        NewFileContent.Copy => UiText.CopyOf(template.Detail),
        NewFileContent.Folder => UiText.ContentFolder,
        _ => template.Detail.Length > 0 ? template.Detail : UiText.ContentOfApp,
    };

    /// <summary>Tells that the item is on several pages, or nothing when it is on one.</summary>
    public static string PagesOf(MenuItem item) =>
        item.Targets is [_, _, ..] targets ? UiText.ActsIn(UiText.Listed(targets.Select(target => Of(target).Title))) : "";

    public static string KindOf(MenuItem item) => item switch
    {
        PackagedCommand => UiText.KindPackaged,
        SystemCommand or SwitchedCommand => UiText.KindSystem,
        ShellExtension or PackagedExtension => UiText.KindExtension,
        NewFileItem or PackagedNewFile => UiText.KindNewFile,
        FileItem { Target.Length: > 0 } => UiText.KindShortcut,
        FileItem => UiText.KindFile,
        OpenWithItem => UiText.KindProgram,
        ActionsMenu => UiText.KindSubmenu,
        _ when item.OpensSubmenu => UiText.KindSubmenu,
        _ => UiText.KindCommand,
    };

    public static string ScopeOf(MenuItem item) => item switch
    {
        IOfPackage => UiText.ScopePackage,
        FileItem or SwitchedCommand => UiText.ScopeUser,
        NewFileItem { Keys: var keys } when keys.Any(key => key.Hive is Hive.LocalMachine) => UiText.ScopeAllUsers,
        _ when item.RegisteredIn?.Hive is Hive.CurrentUser => UiText.ScopeUser,
        _ => UiText.ScopeAllUsers,
    };

    public static string Of(DisableMark mark) => mark.Kind switch
    {
        DisableMarkKind.LegacyDisable => UiText.MarkLegacyDisable,
        DisableMarkKind.ProgrammaticAccessOnly => UiText.MarkProgrammaticAccessOnly,
        DisableMarkKind.HideBasedOnVelocityId => UiText.MarkHiddenByFeature(mark.ValueName ?? ""),
        DisableMarkKind.CommandFlags => UiText.MarkCommandFlags,
        DisableMarkKind.MovedAside => UiText.MarkMovedAside,
        DisableMarkKind.ClassHidden => UiText.MarkClassHidden,
        DisableMarkKind.Blocked => UiText.MarkBlocked,
        DisableMarkKind.TurnedOff => UiText.MarkTurnedOff,
        DisableMarkKind.NoOpenWith => UiText.MarkNoOpenWith,
        DisableMarkKind.SwitchedOff => UiText.MarkSwitchedOff,
        DisableMarkKind.OffByDefault => UiText.MarkOffByDefault,
        _ => throw new ArgumentOutOfRangeException(nameof(mark), mark.Kind, message: null),
    };

    public static string Of(FileSignature signature) => signature switch
    {
        { State: SignatureState.None } => UiText.NotSigned,
        { IsOfStore: true } => UiText.SignedByStore,
        { State: SignatureState.Valid, Signer: { } signer } => UiText.SignedBy(signer),
        { State: SignatureState.Unconfirmed, Signer: { } signer } => UiText.SignedAs(signer),
        { State: SignatureState.Valid } => UiText.SignedByNobody,
        _ => UiText.SignatureInvalid,
    };

    /// <summary>Who has set it, and where; empty when nobody has.</summary>
    public static string PlaceOf(DisableMark mark) =>
        mark.Kind is DisableMarkKind.OffByDefault ? ""
        : mark.Key.Hive is Hive.CurrentUser ? UiText.SetForUser(mark.Key.ToString()) : UiText.SetForAllUsers(mark.Key.ToString());

    /// <summary>What the user should know of the item, as long as it is so.</summary>
    public static IEnumerable<string> WarningsOf(MenuItem item) => item.Problems.Select(Of).Concat(
        ((item as PackagedCommand)?.LeftOut ?? []).GroupBy(left => left.Because, left => left.Place)
            .Select(places => UiText.LeftOut(PlacesOf(places.ToList(), isWhole: false), places.Key)));

    /// <summary>What changes with the items the user asked for.</summary>
    public static string AffectedBy(ChangePlan plan) => Affected(plan, plan.AlsoAffected.Select(item => (item, PlacesOf(item, isWhole: false))));

    /// <summary>The commands that disappear from the classic menu, each with the places it disappears from.</summary>
    public static string LeftOutBy(ChangePlan plan) =>
        Affected(plan, plan.LeftOut.Select(command => ((MenuItem)command, PlacesOf(command.LeftOut.Select(left => left.Place).ToList(), isWhole: false))));

    private static string Affected(ChangePlan plan, IEnumerable<(MenuItem Item, string Places)> items) => UiText.Listed(
        items.Select(entry => UiText.AffectedItem(plan.NameOf(entry.Item), entry.Item.Owner.Name ?? UiText.UnknownApp, entry.Places)));

    /// <summary>The first few names, each once.</summary>
    public static string NamesOf(IEnumerable<string> all)
    {
        var names = all.Distinct(StringComparer.CurrentCultureIgnoreCase).ToList();
        var named = UiText.Listed(names.Take(NamedItems));
        return names.Count > NamedItems ? UiText.NamesAndMore(named, names.Count - NamedItems) : named;
    }

    /// <summary>Why an item is a leftover, in a few words.</summary>
    public static string OfGone(ReadProblem reason) => reason.Kind switch
    {
        ReadProblemKind.FileMissing => UiText.GoneFile(Path.GetFileName(reason.Detail)),
        ReadProblemKind.NoAction => UiText.GoneCommand,
        _ => UiText.GoneClass,
    };

    public static string Of(ReadProblem problem) => problem.Kind switch
    {
        ReadProblemKind.KeyUnreadable => UiText.ProblemKeyUnreadable(problem.Detail),
        ReadProblemKind.NoClassId => UiText.ProblemNoClassId(problem.Detail),
        ReadProblemKind.ClassNotRegistered => UiText.ProblemClassNotRegistered(problem.Detail),
        ReadProblemKind.ClassOutOfReach => UiText.ProblemClassOutOfReach(problem.Detail),
        ReadProblemKind.ClassOnlyFor32Bit => UiText.ProblemClassOnlyFor32Bit(problem.Detail),
        ReadProblemKind.FileMissing => UiText.ProblemFileMissing(problem.Detail),
        ReadProblemKind.FileOutOfReach => UiText.ProblemFileOutOfReach(problem.Detail),
        ReadProblemKind.FileForOtherProcessor => UiText.ProblemFileForOtherProcessor(problem.Detail),
        ReadProblemKind.NoAction => UiText.ProblemNoAction(problem.Detail),
        ReadProblemKind.NotInModernMenu => UiText.ProblemNotInModernMenu,
        ReadProblemKind.TextMissing => UiText.ProblemTextMissing(problem.Detail),
        ReadProblemKind.NotInKeptOrder => UiText.ProblemNotInKeptOrder,
        ReadProblemKind.FolderUnreadable => UiText.ProblemFolderUnreadable(problem.Detail),
        ReadProblemKind.NotForWinX => UiText.ProblemNotForWinX,
        ReadProblemKind.BrokenSwitch => UiText.Sentences(UiText.ProblemBrokenSwitch(problem.Detail), UiText.SwitchItOnce),
        ReadProblemKind.BrokenPlace => UiText.Sentences(UiText.ProblemBrokenSwitch(problem.Detail), UiText.PutItRightInDetails),
        ReadProblemKind.PackageUnreadable => UiText.ProblemPackageUnreadable(problem.Detail),
        _ => throw new ArgumentOutOfRangeException(nameof(problem), problem.Kind, message: null),
    };

    /// <summary>What the page of Windows calls a switch of the menu itself.</summary>
    public static string Of(MenuSwitch option) =>
        option == MenuSwitch.ShowExtensions ? UiText.SwitchShowExtensions
        : option == MenuSwitch.ShowMore ? UiText.SwitchShowMore
        : option == MenuSwitch.DemoteTopBar ? UiText.SwitchDemoteTopBar
        : option == MenuSwitch.CloudStorageActions ? UiText.SwitchCloudStorageActions
        : option == MenuSwitch.MoveProperties ? UiText.SwitchMoveProperties
        : option == MenuSwitch.ShowCustomizeMenu ? UiText.SwitchShowCustomizeMenu
        : option.Name;

    /// <summary>What it does, where the name does not say all of it.</summary>
    public static string HintOf(MenuSwitch option) =>
        option == MenuSwitch.ShowExtensions ? UiText.SwitchShowExtensionsHint
        : option == MenuSwitch.ShowMore ? UiText.SwitchShowMoreHint
        : option == MenuSwitch.DemoteTopBar ? UiText.SwitchDemoteTopBarHint
        : option == MenuSwitch.CloudStorageActions ? UiText.SwitchCloudStorageActionsHint
        : option == MenuSwitch.ShowCustomizeMenu ? UiText.SwitchShowCustomizeMenuHint
        : "";

    public static string Of(MenuPlace place) =>
        place == MenuPlace.AllFiles ? UiText.PlaceAllFiles
        : place == MenuPlace.AllObjects ? UiText.PlaceAllObjects
        : place == MenuPlace.Directory ? UiText.PlaceDirectory
        : place == MenuPlace.Folder ? UiText.PlaceFolder
        : place == MenuPlace.DirectoryBackground ? UiText.PlaceDirectoryBackground
        : place == MenuPlace.DesktopBackground ? UiText.PlaceDesktopBackground
        : place == MenuPlace.Drive ? UiText.PlaceDrive
        : place == MenuPlace.ThisPC ? UiText.ThisPC
        : place == MenuPlace.RecycleBin ? UiText.RecycleBin
        : place == MenuPlace.LibraryFolder ? UiText.PlaceLibraryFolder
        : place == MenuPlace.LibraryBackground ? UiText.PlaceLibraryBackground
        : place == MenuPlace.UserLibraryFolder ? UiText.PlaceUserLibraryFolder
        : FileType.Of(place) is { } type ? Of(type)
        : place.Name ?? place.ClassKey;
}
