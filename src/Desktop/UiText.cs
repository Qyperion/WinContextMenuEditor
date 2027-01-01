using Microsoft.Windows.ApplicationModel.Resources;

using System.Globalization;
using System.Runtime.CompilerServices;

namespace WinContextMenuEditor.Desktop;

/// <summary>The texts that code sets, each named like its key in <c>Strings/&lt;language&gt;/Resources.resw</c>. Markup
/// finds its own through <c>x:Uid</c>.</summary>
internal static class UiText
{
    private static readonly ResourceManager Resources = new();
    private static readonly ResourceMap Texts = Resources.MainResourceMap.GetSubtree("Resources");

    private static ResourceContext _context = Resources.CreateResourceContext();

    // Both are read before anything else is: once the controls of Windows are told what to speak, that is taken for every text, whatever
    // language it is asked for in.
    private static readonly string OfWindows = Get(nameof(Language));

    /// <summary>Those there are texts in. Where there are none, those of another language come instead.</summary>
    public static string[] Languages { get; } = [.. Plural.Languages.Where(language => IsSame(Read(nameof(Language), ContextOf(language)), language))];

    /// <summary>The language these texts are in, which is not always the user's.</summary>
    public static string Language => Get();

    /// <summary>Has all that is read from now on in another language. What a window already shows stays as it is.</summary>
    /// <param name="language">See <see cref="Application.Settings.UserSettings.Language"/>.</param>
    public static void Speak(string? language) => _context = ContextOf(LanguageFor(language));

    /// <summary>The one that <see cref="Speak"/> makes of it.</summary>
    public static string LanguageFor(string? language) => Languages.FirstOrDefault(one => IsSame(one, language)) ?? OfWindows;

    public static string LanguageOfWindows => Get();

    public static string AppName => Get();

    public static string Files => Get();
    public static string FilesHint => Get();
    public static string Folders => Get();
    public static string FoldersHint => Get();
    public static string FolderBackground => Get();
    public static string FolderBackgroundHint => Get();
    public static string Desktop => Get();
    public static string DesktopHint => Get();
    public static string Drives => Get();
    public static string DrivesHint => Get();
    public static string ThisPC => Get();
    public static string ThisPCHint => Get();
    public static string RecycleBin => Get();
    public static string RecycleBinHint => Get();
    public static string Libraries => Get();
    public static string LibrariesHint => Get();
    public static string ByApp => Get();
    public static string ByAppHint => Get();
    public static string ByAppWithTypesHint => Get();
    public static string Leftovers => Get();
    public static string LeftoversHint => Get();
    public static string LeftoversDoubleClickHint => Get();
    public static string SearchResults => Get();
    public static string SearchAllMenus => Get();

    /// <summary>The same where there is little room.</summary>
    public static string Search => Get();

    public static string History => Get();

    public static string PlaceAllFiles => Get();
    public static string PlaceAllObjects => Get();
    public static string PlaceDirectory => Get();
    public static string PlaceFolder => Get();
    public static string PlaceDirectoryBackground => Get();
    public static string PlaceDesktopBackground => Get();
    public static string PlaceDrive => Get();
    public static string PlaceLibraryFolder => Get();
    public static string PlaceLibraryBackground => Get();
    public static string PlaceUserLibraryFolder => Get();

    public static string ModernMenu => Get();
    public static string ModernMenuHint => Get();
    public static string ModernMenuReplaced => Get();
    public static string ClassicMenu => Get();
    public static string ClassicMenuHint => Get();
    public static string ClassicMenuShiftHint => Get();
    public static string ClassicMenuShiftOrMoreHint => Get();
    public static string ClassicMenuOpensFirst => Get();
    public static string ClassicMenuLost => Get();
    public static string ClassicMenuLostHint => Get();
    public static string OpenClassicMenuFirst => Get();
    public static string KeepModernMenu => Get();
    public static string UnknownApp => Get();
    public static string MadeByYou => Get();

    public static string StateOn => Get();
    public static string StateOff => Get();
    public static string StateUnknown => Get();
    public static string StateUnknownHint => Get();

    public static string KindCommand => Get();
    public static string KindSubmenu => Get();
    public static string KindExtension => Get();
    public static string KindPackaged => Get();
    public static string KindSystem => Get();

    public static string ScopeUser => Get();
    public static string ScopeAllUsers => Get();
    public static string ScopePackage => Get();

    public static string MarkLegacyDisable => Get();
    public static string MarkProgrammaticAccessOnly => Get();
    private static string MarkHiddenByFeatureFormat => Get();
    public static string MarkCommandFlags => Get();
    public static string MarkMovedAside => Get();
    public static string MarkClassHidden => Get();
    public static string MarkBlocked => Get();

    public static string FactKind => Get();
    public static string FactPlaces => Get();
    public static string FactScope => Get();
    public static string FieldCommand => Get();
    public static string FieldFile => Get();
    public static string FieldKey => Get();
    public static string FieldOtherKey => Get();
    public static string FieldClass => Get();
    public static string FieldRegisteredName => Get();
    public static string FieldOtherName => Get();
    public static string FieldPackage => Get();
    public static string ReadingSignature => Get();
    public static string NotSigned => Get();
    public static string SignedByStore => Get();
    public static string SignedByNobody => Get();
    public static string SignatureInvalid => Get();

    public static string NeedsAdministrator => Get();
    public static string SwitchIsForYou => Get();
    public static string ShareIsInBothMenus => Get();
    public static string TurnOff => Get();
    public static string TurnOn => Get();
    public static string TurnOffForAllUsers => Get();
    public static string ShowOnlyWithShift => Get();
    public static string ShowAlways => Get();
    public static string PickOnlyWithShift => Get();
    public static string Block => Get();
    public static string BlockForUser => Get();
    public static string BlockForAllUsers => Get();
    public static string Delete => Get();
    public static string TurnAllOff => Get();
    public static string TurnAllOn => Get();
    public static string Cancel => Get();
    public static string Undo => Get();
    public static string Redo => Get();
    public static string RestartExplorer => Get();

    /// <summary>The answer to a question that names Explorer.</summary>
    public static string Restart => Get();

    public static string ChangeForUser => Get();
    public static string ChangeForAllUsers => Get();
    public static string ChangeForAllInPart => Get();
    public static string SeveralForUser => Get();
    public static string SeveralForAllUsers => Get();
    public static string SeveralForAllInPart => Get();
    public static string DoubleClickStays => Get();
    public static string DoubleClickWouldChange => Get();
    public static string PermissionOnce => Get();
    public static string OtherItemsChange => Get();
    public static string GoOnAnyway => Get();
    public static string ConflictTitle => Get();
    public static string ConflictHint => Get();
    public static string RestartExplorerTitle => Get();
    public static string RestartExplorerHint => Get();
    public static string ExplorerRestarted => Get();
    public static string AfterExplorerRestart => Get();
    public static string ClassicAfterExplorerRestart => Get();

    public static string ClassicMenuFirst => Get();
    public static string ModernMenuFirst => Get();
    public static string ChangeUndone => Get();
    public static string ChangeStays => Get();
    public static string ChangeUnfinished => Get();
    public static string KeyIsMoved => Get();
    public static string KeyIsAdded => Get();
    public static string KeyIsRemoved => Get();
    public static string DefaultValue => Get();
    public static string EmptyValue => Get();

    public static string NothingToChange => Get();
    public static string NothingToChangeHint => Get();
    public static string NothingChanged => Get();
    public static string RightsDeclined => Get();
    public static string NoAdministratorRights => Get();
    public static string HelperRefused => Get();
    public static string HelperUnavailable => Get();
    public static string HelperTooMuch => Get();
    public static string AccessDenied => Get();
    public static string ChangeIncomplete => Get();
    public static string ChangeIncompleteHint => Get();

    public static string OpenRegistryEditor => Get();
    public static string Export => Get();
    public static string ShowFile => Get();
    public static string FileProperties => Get();
    public static string OpenPackageFolder => Get();
    public static string AppSettings => Get();
    public static string InstalledApps => Get();
    public static string StorePage => Get();
    public static string WebSearch => Get();
    public static string Copy => Get();
    public static string Copied => Get();

    public static string NothingFound => Get();
    public static string NothingFoundHint => Get();
    public static string ClearSearch => Get();
    public static string AllHidden => Get();
    public static string AllHiddenHint => Get();
    public static string ShowTurnedOff => Get();
    public static string ShowAllItems => Get();
    public static string NothingOff => Get();
    public static string NothingOffHint => Get();
    public static string ShownAll => Get();
    public static string ShownOn => Get();
    public static string ShownOff => Get();
    public static string TurnedOffByOthers => Get();
    public static string SameTwice => Get();
    public static string ChooseProfiles => Get();
    public static string TerminalProfilesTitle => Get();
    public static string TerminalProfilesList => Get();
    public static string TerminalName => Get();
    public static string TerminalPreviewName => Get();
    public static string ProfileIsAdded => Get();
    public static string NoTerminalProfiles => Get();
    public static string UndoSinceTitle => Get();
    public static string NothingToUndo => Get();
    public static string UndoingChanges => Get();
    public static string RedoingChanges => Get();
    public static string RestIsInHistory => Get();
    public static string NotAllCameBack => Get();
    public static string NothingRemovedYet => Get();
    public static string LeftNoWayBack => Get();
    public static string LeftToWindows => Get();
    public static string LeftChangedSince => Get();
    public static string LeftNothing => Get();
    public static string LeftForAllUsers => Get();
    public static string LeftFromCopy => Get();
    public static string LeftFailed => Get();
    public static string NothingHere => Get();
    public static string NothingHereHint => Get();
    public static string ReadingFailed => Get();
    public static string TryAgain => Get();

    public static string ActionFailed => Get();
    public static string KeyGone => Get();
    public static string UnfitFile => Get();
    public static string SharedTemplate => Get();
    public static string ClipboardInUse => Get();
    public static string SettingsNotSaved => Get();
    public static string Exported => Get();
    public static string RegistrationFile => Get();
    public static string ShowInFolder => Get();
    public static string AllMenus => Get();
    public static string TableFile => Get();
    public static string WebPageFile => Get();
    public static string SavingList => Get();
    public static string ListSaved => Get();
    public static string ColumnName => Get();
    public static string ColumnApp => Get();
    public static string ColumnPublisher => Get();
    public static string ColumnMenu => Get();
    public static string ColumnState => Get();
    public static string ColumnReason => Get();
    public static string ColumnStarts => Get();
    public static string ColumnRegisteredName => Get();
    public static string ColumnRegistered => Get();
    public static string ColumnProblems => Get();
    public static string MarkFileHidden => Get();
    public static string MarkFileRenamed => Get();

    public static string MyCommands => Get();
    public static string MyCommandsHint => Get();
    public static string Duplicate => Get();
    public static string SaveCommand => Get();
    public static string CommandSavedHint => Get();
    public static string NotInMenus => Get();
    public static string NotInMenusHint => Get();
    public static string ReadyMadeCommands => Get();
    public static string ReadyMadeCommandsHint => Get();
    public static string AddReadyMadeCommand => Get();
    public static string AddReadyMadeCommandHint => Get();
    public static string NothingOwn => Get();
    public static string NothingOwnHint => Get();
    public static string NewCommand => Get();
    public static string NewSubmenu => Get();
    public static string EditSettings => Get();
    public static string AddToModernMenu => Get();
    public static string EditInModernMenu => Get();
    public static string TakenTitle => Get();
    public static string TakenHint => Get();
    public static string TakenSubmenuHint => Get();
    public static string TakenConditionOfCode => Get();
    public static string TakenNeedsShift => Get();
    public static string TakenKindOfFolder => Get();
    public static string TakenExtensionsOfNow => Get();
    public static string TakenExtensionsUntold => Get();
    public static string NotTakenRunByCode => Get();
    public static string NotTakenSentToApp => Get();
    public static string NotTakenNoProgram => Get();
    public static string NotTakenProgramMissing => Get();
    public static string NotTakenNeedsItem => Get();
    public static string NotTakenPlace => Get();
    public static string NotTakenNothingInside => Get();
    public static string ChooseClassicCommand => Get();
    public static string ChooseClassicCommandHint => Get();
    public static string CommandsOfTypesHint => Get();
    public static string CommandsOfClassicMenu => Get();
    public static string NothingToTake => Get();
    public static string NothingToTakeHint => Get();
    public static string EditEntries => Get();
    public static string Edit => Get();
    public static string Add => Get();
    public static string Save => Get();
    public static string Move => Get();
    public static string Discard => Get();
    public static string DiscardTitle => Get();
    public static string DiscardHint => Get();
    public static string Separator => Get();
    public static string CommandOfWindows => Get();
    public static string ChooseCommandOfWindows => Get();
    public static string CommandsOfWindowsHint => Get();
    public static string CommandsOfWindows => Get();
    public static string FilterCommands => Get();
    public static string Choose => Get();
    public static string ChooseApp => Get();
    public static string ChooseAppHint => Get();
    public static string FilterApps => Get();
    public static string AppOfTheStore => Get();

    public static string StoreAppWithFile => Get();

    public static string StoreAppOnlyOpens => Get();
    public static string IconOnlyForYou => Get();
    public static string PreviewNothing => Get();
    public static string StartedByPowerShell => Get();
    public static string NotInThisWindows => Get();
    public static string AddSeparator => Get();
    public static string DeleteSeparator => Get();
    public static string MoveSeparator => Get();
    public static string SeparatorAdded => Get();
    public static string SeparatorDeleted => Get();
    public static string SeparatorMoved => Get();
    public static string FieldCondition => Get();
    public static string ProblemNameMissing => Get();
    public static string ProblemNameIsReference => Get();
    public static string ProblemProgramMissing => Get();
    public static string ProblemProgramNotFound => Get();
    public static string ProblemProgramIsDocument => Get();
    public static string ProblemArgumentsUnused => Get();
    public static string ProblemNotForAdministrator => Get();

    public static string ProblemShortcutToBatchFile => Get();
    public static string ProblemQuotationNotClosed => Get();
    public static string ProblemPathNotQuoted => Get();
    public static string ProblemPromptNotUnderstood => Get();
    public static string ProblemFolderNotMarked => Get();
    public static string ProblemSecondPrompt => Get();
    public static string ProblemRoomForOnePath => Get();
    public static string ProblemMarksTakenAlong => Get();
    public static string ProblemItemOfBackground => Get();
    public static string ProblemIconNotFound => Get();
    public static string ProblemPlaceMissing => Get();
    public static string ReadyMadeGroupOpenHere => Get();
    public static string ReadyMadeGroupFilesAndFolders => Get();
    public static string ReadyMadeGroupPrograms => Get();
    public static string ReadyMadeGroupExplorer => Get();
    public static string ReadyMadeGroupWindows => Get();
    public static string BothMenus => Get();
    public static string BothMenusHint => Get();
    public static string ModernMenuReplacedForOwn => Get();
    public static string MarkTurnedOff => Get();
    public static string ProblemNotInModernMenu => Get();
    public static string ProblemMenuMissing => Get();
    public static string ProblemPlaceNotInModernMenu => Get();
    public static string ProblemItemOfModernMenu => Get();
    public static string ProblemExtensionMissing => Get();
    public static string ProblemExtensionInvalid => Get();
    public static string ProblemPatternInvalid => Get();
    public static string OnlyInClassicMenu => Get();
    public static string OnlyInModernMenu => Get();
    public static string MenuPackageNotIncluded => Get();
    public static string MenuPackageForOtherProcessor => Get();
    public static string EditionForOtherProcessor => Get();
    public static string EditionForOtherProcessorHint => Get();
    public static string MenuPackageNeedsDeveloperMode => Get();
    public static string MenuPackageRegistered => Get();
    public static string ClassicMenuOpensInstead => Get();
    public static string MenuPackageNotRegistered => Get();
    public static string RegisterPackageTitle => Get();
    public static string RegisterPackageHint => Get();
    public static string RegisterPackageMainMenu => Get();
    public static string RegisterPackageExtensions => Get();
    public static string RegisterPackage => Get();
    public static string RemovePackageTitle => Get();
    public static string RemovePackageHint => Get();
    public static string RemovePackage => Get();
    public static string PackageRemoved => Get();
    public static string PackageFailed => Get();
    public static string PackageNotDone => Get();
    public static string PackageNotDoneHint => Get();
    public static string PackageNotRenewed => Get();
    public static string PackageNotRenewedHint => Get();
    public static string PackageNotRenewedLostHint => Get();
    public static string PackageLetIn => Get();
    public static string OwnInModernMenu => Get();
    public static string OwnUnderExtensions => Get();
    public static string OpenDeveloperSettings => Get();
    public static string ModernMenuItselfHint => Get();
    public static string SubmenuInModernMenuHint => Get();
    public static string SubmenuHint => Get();
    public static string KeyIsLocked => Get();
    public static string KeyIsLockedHint => Get();
    public static string KeyIsUnlocked => Get();
    public static string KeyIsUnlockedHint => Get();
    public static string FileIsRenamed => Get();
    public static string FileIsAdded => Get();
    public static string FileIsRemoved => Get();
    public static string FileIsChanged => Get();
    public static string FileIsHidden => Get();
    public static string FileIsShown => Get();
    public static string GroupIsAdded => Get();
    public static string GroupIsRemoved => Get();
    public static string FileTypes => Get();
    public static string FileTypesHint => Get();
    public static string FileTypesHintOfFolders => Get();
    public static string FileTypesGroupHint => Get();
    public static string TypeText => Get();
    public static string TypeDocument => Get();
    public static string TypeImage => Get();
    public static string TypeVideo => Get();
    public static string TypeAudio => Get();
    public static string TypeCompressed => Get();
    public static string TypeSystem => Get();
    public static string TypeFolderDocument => Get();
    public static string TypeFolderImage => Get();
    public static string TypeFolderVideo => Get();
    public static string TypeFolderAudio => Get();
    public static string TypeShortcut => Get();
    public static string TypeAppShortcut => Get();
    public static string TypeDesktopAppShortcut => Get();
    public static string TypeProgram => Get();
    public static string TypeUnknown => Get();
    public static string KeyOfProgramHint => Get();
    public static string KeyWithoutProgramHint => Get();
    public static string KeyOfTypeHint => Get();
    public static string KeyOfKindHint => Get();
    public static string LockOpensFiles => Get();
    public static string LockOpensGone => Get();
    public static string LockRunsPrograms => Get();
    public static string LockOfAllUsers => Get();
    public static string OnlyForYouRunsPrograms => Get();
    public static string OnlyForYouOfAllUsers => Get();
    public static string SearchTypes => Get();
    public static string AlsoForAllFiles => Get();
    public static string AlsoForFilesAndFolders => Get();
    public static string AllFiles => Get();
    public static string AllFilesAndFolders => Get();
    public static string AskShown => Get();
    public static string AskShownHint => Get();
    public static string NothingFoundYet => Get();
    public static string NothingFoundYetHint => Get();
    public static string AskedAbout => Get();
    public static string DropToSearchHint => Get();
    public static string ShowItsMenu => Get();
    public static string ShowTypes => Get();
    public static string LeaveOutTypes => Get();
    public static string NoLeftovers => Get();
    public static string NoLeftoversHint => Get();
    public static string NoLeftoversWithTypesHint => Get();
    public static string UnknownFolder => Get();
    public static string GoneClass => Get();
    public static string GoneCommand => Get();
    public static string ReadingTypes => Get();
    public static string OneExtension => Get();
    public static string NothingOfTypeHint => Get();
    public static string Dragging => Get();
    public static string DraggingHint => Get();
    public static string DraggingGroupHint => Get();
    public static string NothingToDragHint => Get();
    public static string NewFiles => Get();
    public static string NewFilesHint => Get();
    public static string AddNewFile => Get();
    public static string KindNewFile => Get();
    public static string FieldNewFile => Get();
    public static string AboveLine => Get();
    public static string BelowLine => Get();
    public static string KeepOrder => Get();
    public static string KeepOrderHint => Get();
    public static string NoOrderYetHint => Get();
    public static string OrderKept => Get();
    public static string OrderLetGo => Get();
    public static string MoveItemUp => Get();
    public static string MoveItemDown => Get();
    public static string ContentEmpty => Get();
    public static string ContentText => Get();
    public static string ContentCopy => Get();
    public static string ContentOfApp => Get();
    public static string ContentFolder => Get();
    public static string ExtensionTaken => Get();
    public static string ProblemFileNotFound => Get();
    public static string ProblemNotInKeptOrder => Get();
    public static string ProblemNoExtension => Get();
    public static string SendTo => Get();
    public static string SendToHint => Get();
    public static string OpenWith => Get();
    public static string OpenWithHint => Get();
    public static string WinX => Get();
    public static string WinXHint => Get();
    public static string AddSendTo => Get();
    public static string AddOpenWith => Get();
    public static string AddWinX => Get();
    public static string DrivesInSendTo => Get();
    public static string DrivesInSendToHint => Get();
    public static string StoreInOpenWith => Get();
    public static string StoreInOpenWithHint => Get();
    public static string KindShortcut => Get();
    public static string KindFile => Get();
    public static string KindProgram => Get();
    public static string LockTooLarge => Get();
    private static string LockOnlyWithItsAppFormat => Get();
    public static string LockKeptByWindows => Get();
    public static string LockUntilItsAppsAreOff => Get();
    public static string MarkNoOpenWith => Get();
    public static string ProblemNotForWinX => Get();
    public static string OnlyInWindows => Get();
    public static string PlaceOnlyInWindows => Get();
    public static string SwitchItOnce => Get();
    public static string PutItRightInDetails => Get();
    public static string YourCommands => Get();
    public static string OwnIsPutRight => Get();
    public static string SwitchesStay => Get();
    public static string MarkSwitchedOff => Get();
    public static string MarkOffByDefault => Get();
    public static string OpenMenuSettings => Get();
    public static string SwitchShowExtensions => Get();
    public static string SwitchShowExtensionsHint => Get();
    public static string SwitchShowMore => Get();
    public static string SwitchShowMoreHint => Get();
    public static string SwitchDemoteTopBar => Get();
    public static string SwitchDemoteTopBarHint => Get();
    public static string SwitchCloudStorageActions => Get();
    public static string SwitchCloudStorageActionsHint => Get();
    public static string SwitchMoveProperties => Get();
    public static string SwitchShowCustomizeMenu => Get();
    public static string SwitchShowCustomizeMenuHint => Get();
    public static string InMainMenu => Get();
    public static string UnderAppExtensions => Get();
    public static string AppExtensions => Get();
    public static string NotShownNow => Get();
    public static string OnlyInClassicMenuNow => Get();
    public static string NotShownNowHint => Get();
    public static string NotShownNowAdvice => Get();
    public static string OwnNotShownNowHint => Get();
    public static string OwnNotShownNowAdvice => Get();
    public static string OwnEasilyMissedHint => Get();
    public static string OwnMoveTogether => Get();
    public static string OwnPutIntoMainMenu => Get();
    public static string OwnGoIntoMainMenu => Get();
    public static string OwnToBeInMainMenu => Get();
    public static string OwnTakenOutOfMainMenu => Get();
    public static string OwnGoIntoMainMenuNoMore => Get();
    public static string FieldLeadsTo => Get();
    public static string FieldArguments => Get();
    public static string FieldFileOfMenu => Get();
    public static string ShowMenuFile => Get();
    public static string SendToBroughtBack => Get();
    public static string WinXBroughtBack => Get();
    public static string DrivesHidden => Get();
    public static string DrivesShown => Get();
    public static string StoreHidden => Get();
    public static string StoreOffered => Get();
    public static string HideDrivesTitle => Get();
    public static string ShowDrivesTitle => Get();
    public static string HideStoreTitle => Get();
    public static string OfferStoreTitle => Get();
    public static string NewGroupAtTop => Get();
    public static string ProgramIsThere => Get();
    public static string AsAdministrator => Get();
    public static string LookAsk => Get();
    public static string LookAskAgain => Get();
    public static string Speed => Get();
    public static string MeasureMenus => Get();
    public static string SlowItemsHint => Get();
    public static string NoSlowItems => Get();
    public static string TryOnFile => Get();
    public static string TryOnFolder => Get();
    public static string TrialRefused => Get();
    public static string SampleText => Get();
    public static string SampleWithoutExtension => Get();
    public static string SampleShortcut => Get();
    public static string SampleProgram => Get();
    public static string SampleFolder => Get();
    public static string SampleSpace => Get();
    public static string SampleDesktop => Get();
    public static string SampleLibrary => Get();
    public static string SampleLibrarySpace => Get();
    public static string LookCrashed => Get();
    public static string LookCrashedInExplorer => Get();
    public static string LookNothingThere => Get();
    public static string LookLineDrawn => Get();
    public static string UnderAMillisecond => Get();
    public static string LookCrashedShort => Get();
    public static string LookTimedOutShort => Get();
    public static string LookNotLoadedShort => Get();
    public static string LookNothingShort => Get();
    public static string LookNothingThereShort => Get();
    public static string WithItsTarget => Get();
    public static string ThingNotThere => Get();
    public static string TargetNotThere => Get();
    public static string Measure => Get();
    public static string MeasureAgain => Get();
    public static string StopMeasuring => Get();
    public static string FactRights => Get();
    public static string RunsAsAdministrator => Get();
    public static string OneThing => Get();
    public static string OneThingHint => Get();
    public static string DropTitle => Get();
    public static string DropHint => Get();
    public static string DropCaption => Get();
    public static string ChooseFile => Get();
    public static string ChooseFolder => Get();
    public static string FromProgram => Get();
    public static string OnlyWithShift => Get();
    public static string PrintableFiles => Get();
    public static string OnlyIfConditionHolds => Get();
    public static string ShownByAnother => Get();
    public static string OfTarget => Get();
    public static string OfTargetHint => Get();
    public static string ThingDecides => Get();
    public static string ThingGuessed => Get();
    public static string ThingIsDesktop => Get();
    public static string NothingAt => Get();
    public static string NothingDropped => Get();
    public static string NothingDroppedHint => Get();
    public static string FirstOfSeveralHint => Get();
    public static string Copies => Get();
    public static string CopyFileKind => Get();
    public static string CopyMade => Get();
    public static string CopyNotMade => Get();
    public static string CopyNotOpened => Get();
    public static string CopyNotRestored => Get();
    public static string CopyIsNone => Get();
    public static string CopyIsNewer => Get();
    public static string CopyIsTooLarge => Get();
    public static string CopyIsDamaged => Get();
    public static string CopyIsForeign => Get();
    public static string ReadingMenus => Get();
    public static string ComparingMenus => Get();
    public static string EntriesInSubmenu => Get();
    public static string SinceTurnedOff => Get();
    public static string SinceTurnedOffHint => Get();
    public static string SinceTurnedOn => Get();
    public static string SinceTurnedOnHint => Get();
    public static string SinceChanged => Get();
    public static string SinceChangedHint => Get();
    public static string SinceGone => Get();
    public static string SinceGoneHint => Get();
    public static string SinceNotHere => Get();
    public static string SinceNotHereHint => Get();
    public static string SinceNoSuchSwitch => Get();
    public static string SinceNoSuchSwitchHint => Get();
    public static string SinceNew => Get();
    public static string SinceNewHint => Get();
    public static string Restore => Get();
    public static string StartsTitle => Get();
    public static string MoreStepsHint => Get();
    public static string CopiedFirstMenu => Get();
    public static string CopiedOrder => Get();
    public static string CopiedOwnMenu => Get();
    public static string CopiedOwnMenuHint => Get();
    public static string OrderWasKept => Get();
    public static string OrderWasNotKept => Get();
    public static string CannotPutBack => Get();
    public static string CannotWriteThere => Get();
    public static string CannotKeepOrderYet => Get();
    public static string IsOffAlready => Get();
    public static string UpdateAsking => Get();
    public static string UpdateNotAsked => Get();
    public static string UpdateCurrent => Get();
    public static string UpdateNoRelease => Get();
    public static string UpdateUnknown => Get();
    public static string CheckForUpdates => Get();
    public static string OpenReleasePage => Get();
    public static string NewerVersionHint => Get();
    public static string RemovalTitle => Get();
    public static string RemoveData => Get();
    public static string DataRemoved => Get();
    public static string DataRemovedInstalled => Get();
    public static string DataRemovedPortable => Get();
    public static string DataStays => Get();
    public static string DataStaysHint => Get();
    public static string DataStaysAtUninstallHint => Get();
    public static string NothingInMenus => Get();
    public static string OtherWindowIsOpen => Get();
    public static string AppStays => Get();
    public static string AppStaysHint => Get();
    public static string HelperUnprotected => Get();
    public static string News => Get();
    public static string NewsHint => Get();
    public static string NothingNew => Get();
    public static string NothingNewHint => Get();
    public static string NothingNewIgnoredHint => Get();
    public static string ShowNews => Get();
    public static string Yesterday => Get();
    public static string OpenApp => Get();
    public static string PauseWatching => Get();
    public static string QuitIcon => Get();
    public static string IconPaused => Get();
    public static string LeaveItOn => Get();
    public static string LeaveThemOn => Get();
    public static string TurnOffAgain => Get();
    public static string BackHint => Get();
    public static string OtherTurnedItOn => Get();
    public static string ItMayBeYou => Get();

    public static string Suggestions => Get();
    public static string HardlyMissed => Get();
    public static string HardlyMissedHint => Get();
    public static string OnlyIfUnused => Get();
    public static string OnlyIfUnusedHint => Get();
    public static string NothingToSuggest => Get();
    public static string NothingToSuggestHint => Get();
    public static string AllSuggestedOff => Get();
    public static string AllSuggestedOffHint => Get();
    public static string SuggestedItemsHint => Get();
    public static string SuggestedLockedHint => Get();
    public static string MoreIsLost => Get();
    public static string TurnOffInstead => Get();
    public static string LosesSharingTab => Get();
    public static string LosesPreviousVersionsTab => Get();
    public static string LosesModernShare => Get();
    public static string LosesPhotoViewer => Get();
    public static string LosesPinsOfStart => Get();
    public static string LosesCopyPathButton => Get();
    public static string LosesQuickAccess => Get();
    public static string LosesModernMenu => Get();

    private static string LookHintFormat => Get();
    private static string LookForFormat => Get();
    private static string LookNothingFormat => Get();
    private static string SampleFileFormat => Get();
    private static string SlowItemWaitsFormat => Get();
    private static string TriedFormat => Get();
    private static string TrialEndedFormat => Get();
    private static string TrialFailedFormat => Get();
    private static string SampleDriveFormat => Get();
    private static string LookTimedOutFormat => Get();
    private static string LookNotLoadedFormat => Get();
    private static string LookTimeFormat => Get();
    private static string LookTimeAlwaysFormat => Get();
    private static string LookTimeOfCommandFormat => Get();
    private static string LookTimeOffFormat => Get();
    private static string LookTimeAlwaysOffFormat => Get();
    private static string LookLineOpensFormat => Get();
    private static string LookLineGrayFormat => Get();
    private static string LookLinesLeftOutFormat => Get();
    private static string MillisecondsFormat => Get();
    private static string SecondsFormat => Get();
    private static string FirstTimeFormat => Get();
    private static string SlowestShortFormat => Get();
    private static string MeasuringItemFormat => Get();
    private static string ModernMenuWaitsFormat => Get();
    private static string ClassicMenuWaitsFormat => Get();
    private static string NotMeasuredFormat => Get();
    private static string SlowestEachTimeFormat => Get();
    private static string SlowestFirstTimeFormat => Get();
    private static string TurnOffItemFormat => Get();
    private static string TurnOffForAllItemFormat => Get();
    private static string ProblemFolderUnreadableFormat => Get();
    private static string ProgramIsThereHintFormat => Get();
    private static string CopyOfFormat => Get();
    private static string ProblemTextMissingFormat => Get();
    private static string FilesWithExtensionFormat => Get();
    private static string FileSizeFormat => Get();
    private static string TurnOnItemFormat => Get();
    private static string BlockItemFormat => Get();
    private static string BlockForAllItemFormat => Get();
    private static string DeleteItemFormat => Get();
    private static string TurnOffAppFormat => Get();
    private static string TurnOnAppFormat => Get();
    private static string TurnedOffFormat => Get();
    private static string TurnedOffForUserFormat => Get();
    private static string TurnedOffForAllFormat => Get();
    private static string TurnedOnFormat => Get();
    private static string BlockedFormat => Get();
    private static string BlockedForAllFormat => Get();
    private static string DeletedFormat => Get();
    private static string AppTurnedOffFormat => Get();
    private static string AppTurnedOffForUserFormat => Get();
    private static string AppTurnedOffForAllFormat => Get();
    private static string AppTurnedOnFormat => Get();
    private static string TurnOffSeveralFormat => Get();
    private static string TurnOffForAllSeveralFormat => Get();
    private static string TurnOnSeveralFormat => Get();
    private static string DeleteSeveralFormat => Get();
    private static string SeveralTurnedOffFormat => Get();
    private static string SeveralTurnedOffForUserFormat => Get();
    private static string TurnedOffInPlacesFormat => Get();
    private static string TurnedOnInPlacesFormat => Get();
    private static string SameElsewhereFormat => Get();
    private static string AlsoForTypesFormat => Get();
    private static string SwitchedTogetherFormat => Get();
    private static string KeptSinceItOpensFormat => Get();
    private static string AllTypesFormat => Get();
    private static string OnlyTypeFormat => Get();
    private static string OnlyTheseTypesFormat => Get();
    private static string SeveralTurnedOffForAllFormat => Get();
    private static string SeveralTurnedOnFormat => Get();
    private static string SeveralShownOnlyWithShiftFormat => Get();
    private static string SeveralShownAlwaysFormat => Get();
    private static string CommandsSavedFormat => Get();
    private static string ShownOnlyWithShiftFormat => Get();
    private static string ShownAlwaysFormat => Get();
    private static string SeveralDeletedFormat => Get();
    private static string StayAsTheyAreFormat => Get();
    private static string CameBackFormat => Get();
    private static string SeveralOfNameFormat => Get();
    private static string WhatChangesFormat => Get();
    private static string UndoneFormat => Get();
    private static string UndoChangeFormat => Get();
    private static string RedoChangeFormat => Get();
    private static string ActsInFormat => Get();
    private static string SharedClassFormat => Get();
    private static string LeavesOutFormat => Get();
    private static string LeftOutFormat => Get();
    private static string AffectedItemFormat => Get();
    private static string ValueFormat => Get();
    private static string ValueAddedFormat => Get();
    private static string ValueRemovedFormat => Get();
    private static string BeforeAfterFormat => Get();
    private static string MovedToFormat => Get();
    private static string KeySizeFormat => Get();
    private static string QuotedFormat => Get();
    private static string ConflictFormat => Get();
    private static string HistoryUnreadableFormat => Get();
    private static string ItemNameFormat => Get();
    private static string MoreTypesFormat => Get();
    private static string FoundFormat => Get();
    private static string HiddenCountFormat => Get();
    private static string HiddenOnCountFormat => Get();
    private static string OpenHereWithFormat => Get();
    private static string TerminalNeverOpenedFormat => Get();
    private static string TerminalUnreadableFormat => Get();
    private static string TerminalProfilesHintFormat => Get();
    private static string TooManyProfilesFormat => Get();
    private static string UndoForAllUsersFormat => Get();
    private static string ChangesToUndoFormat => Get();
    private static string ChangesThatStayFormat => Get();
    private static string ChangesUndoneFormat => Get();
    private static string ChangesRedoneFormat => Get();
    private static string ChangesLeftOutFormat => Get();
    private static string InMenuAsFormat => Get();
    private static string AddedNothingFormat => Get();
    private static string LinesWithoutTextFormat => Get();
    private static string DidNotAnswerFormat => Get();
    private static string NotAskedSinceOffFormat => Get();
    private static string NotInMenuOfFormat => Get();
    private static string ShownItemsFormat => Get();
    private static string TurnedOffHereFormat => Get();
    private static string TurnedOffHereWithOthersFormat => Get();
    private static string CopyFieldFormat => Get();
    private static string GoneFormat => Get();
    private static string SignedByFormat => Get();
    private static string SignedAsFormat => Get();
    private static string ListSavedHintFormat => Get();
    private static string ListNoteFormat => Get();
    private static string SetForUserFormat => Get();
    private static string SetForAllUsersFormat => Get();
    private static string EditTitleFormat => Get();
    private static string TakenConditionUntoldFormat => Get();
    private static string TakenEntriesLeftOutFormat => Get();
    private static string TakenEntriesWithConditionFormat => Get();
    private static string AddItemFormat => Get();
    private static string EditItemFormat => Get();
    private static string MoveItemFormat => Get();
    private static string AddedFormat => Get();
    private static string EditedFormat => Get();
    private static string MovedFormat => Get();
    private static string DeleteEntryFormat => Get();
    private static string MoveUpFormat => Get();
    private static string MoveDownFormat => Get();
    private static string NameInMenuFormat => Get();
    private static string CopyOfNameFormat => Get();
    private static string CommandSavedFormat => Get();
    private static string CommandsFromFormat => Get();
    private static string PreviewForFormat => Get();
    private static string PreviewForSeveralFormat => Get();
    private static string NamedValueFormat => Get();
    private static string ShownForFormat => Get();
    private static string ShownForAsAdministratorFormat => Get();
    private static string ProblemNameTooLongFormat => Get();
    private static string TooManyEntriesFormat => Get();
    private static string ProblemKeyUnreadableFormat => Get();
    private static string ProblemNoClassIdFormat => Get();
    private static string ProblemClassNotRegisteredFormat => Get();
    private static string ProblemFileMissingFormat => Get();
    private static string ProblemFileOutOfReachFormat => Get();
    private static string ProblemClassOutOfReachFormat => Get();
    private static string ProblemClassOnlyFor32BitFormat => Get();
    private static string ProblemFileForOtherProcessorFormat => Get();
    private static string ProblemNoActionFormat => Get();
    private static string ProblemPackageUnreadableFormat => Get();
    private static string ThingLeadsToFormat => Get();
    private static string ThingLeadsToGoneFormat => Get();
    private static string FirstOfSeveralFormat => Get();
    private static string CopyFileNameFormat => Get();
    private static string CopyMadeHintFormat => Get();
    private static string AllInChosenMenuFormat => Get();
    private static string CopyLeftOutFormat => Get();
    private static string CopyDetailsFormat => Get();
    private static string CommandsDetailsFormat => Get();
    private static string PickedCountFormat => Get();
    private static string ShowOneByOneFormat => Get();
    private static string ShowInOneLineFormat => Get();
    private static string GoneFileFormat => Get();
    private static string RestoreTitleFormat => Get();
    private static string RestoredFormat => Get();
    private static string PutIntoSubmenuFormat => Get();
    private static string TakenOutOfSubmenuFormat => Get();
    private static string SwitchedOnFormat => Get();
    private static string SwitchedOffFormat => Get();
    private static string PutIntoMainMenuFormat => Get();
    private static string PutUnderExtensionsFormat => Get();
    private static string ProblemBrokenSwitchFormat => Get();
    private static string PutRightFormat => Get();
    private static string IsPutRightFormat => Get();
    private static string MovesWithItFormat => Get();
    private static string StartsCommandFormat => Get();
    private static string StartsAsAdministratorFormat => Get();
    private static string StartsHiddenFormat => Get();
    private static string StartsInFolderFormat => Get();
    private static string StartsClassFormat => Get();
    private static string StartsFileFormat => Get();
    private static string MoreStepsFormat => Get();
    private static string CopiedClassFormat => Get();
    private static string WasInCopyFormat => Get();
    private static string ClassNamedFormat => Get();
    private static string NameInCopyFormat => Get();
    private static string InSubmenuFormat => Get();
    private static string CopyFromFormat => Get();
    private static string NewerVersionFormat => Get();
    private static string AboutVersionFormat => Get();
    private static string RemoveForAllUsersFormat => Get();
    private static string RemovedFromMenusFormat => Get();
    private static string ItemOnAgainFormat => Get();
    private static string ItemsOnAgainFormat => Get();
    private static string NewItemFormat => Get();
    private static string NewItemsFormat => Get();
    private static string AppAddedItemFormat => Get();
    private static string AppAddedItemsFormat => Get();
    private static string TwoAppsAddedItemsFormat => Get();
    private static string AppsAddedItemsFormat => Get();
    private static string NewsSinceFormat => Get();
    private static string NamesAndMoreFormat => Get();
    private static string OnAgainSinceFormat => Get();
    private static string FirstSeenFormat => Get();
    private static string DayAndTimeFormat => Get();
    private static string NewsCountFormat => Get();
    private static string NewsTurnedOffFormat => Get();
    private static string SomeTurnedOffFormat => Get();
    private static string EntriesTitleFormat => Get();
    private static string EntriesHintFormat => Get();
    private static string EntriesCountFormat => Get();
    private static string EntriesSubmenuHintFormat => Get();
    private static string EntriesOneCommandFormat => Get();
    private static string EntryGoneFormat => Get();
    private static string ItemBackTitleFormat => Get();
    private static string ItemsBackTitleFormat => Get();
    private static string TurnOffItemAgainFormat => Get();
    private static string TurnOffItemsAgainFormat => Get();
    private static string ItemOffAgainFormat => Get();
    private static string ItemsOffAgainFormat => Get();
    private static string ItemOffAgainForUserFormat => Get();
    private static string ItemsOffAgainForUserFormat => Get();
    private static string ItemOffAgainForAllFormat => Get();
    private static string ItemsOffAgainForAllFormat => Get();
    private static string BlockInsteadFormat => Get();
    private static string ItemsNewOrOnAgainFormat => Get();
    private static string OtherTurnedThemOnFormat => Get();
    private static string ItComesBackFormat => Get();
    private static string TheyComeBackFormat => Get();
    private static string TheyMayBeYouFormat => Get();
    private static string OnAgainOftenFormat => Get();
    private static string AlreadyOffFormat => Get();
    private static string ShowItemsOfFormat => Get();
    private static string TurnOnNamedFormat => Get();
    private static string TurnOffManyFormat => Get();
    private static string StaysForFormat => Get();
    private static string NameWithSubjectsFormat => Get();
    private static string PickAllOfFormat => Get();
    private static string PickNoneOfFormat => Get();

    public static string TurnOffItem(string item) => Format(TurnOffItemFormat, item);

    public static string TurnOffForAllItem(string item) => Format(TurnOffForAllItemFormat, item);

    public static string TurnOnItem(string item) => Format(TurnOnItemFormat, item);

    public static string BlockItem(string item) => Format(BlockItemFormat, item);

    public static string BlockForAllItem(string item) => Format(BlockForAllItemFormat, item);

    public static string DeleteItem(string item) => Format(DeleteItemFormat, item);

    public static string TurnOffApp(string app, int items) => Counted(TurnOffAppFormat, items, app, items);

    public static string TurnOnApp(string app, int items) => Counted(TurnOnAppFormat, items, app, items);

    public static string TurnedOff(string item) => Format(TurnedOffFormat, item);

    public static string TurnedOffForUser(string item) => Format(TurnedOffForUserFormat, item);

    public static string TurnedOffForAll(string item) => Format(TurnedOffForAllFormat, item);

    public static string TurnedOn(string item) => Format(TurnedOnFormat, item);

    public static string Blocked(string item) => Format(BlockedFormat, item);

    public static string BlockedForAll(string item) => Format(BlockedForAllFormat, item);

    public static string Deleted(string item) => Format(DeletedFormat, item);

    public static string AppTurnedOff(string app, int items) => Counted(AppTurnedOffFormat, items, app, items);

    public static string AppTurnedOffForUser(string app, int items) => Counted(AppTurnedOffForUserFormat, items, app, items);

    public static string AppTurnedOffForAll(string app, int items) => Counted(AppTurnedOffForAllFormat, items, app, items);

    public static string AppTurnedOn(string app, int items) => Counted(AppTurnedOnFormat, items, app, items);

    public static string TurnOffSeveral(int items) => Counted(TurnOffSeveralFormat, items, items);

    public static string TurnOffForAllSeveral(int items) => Counted(TurnOffForAllSeveralFormat, items, items);

    public static string TurnOnSeveral(int items) => Counted(TurnOnSeveralFormat, items, items);

    public static string DeleteSeveral(int items) => Counted(DeleteSeveralFormat, items, items);

    public static string SeveralTurnedOff(int items) => Counted(SeveralTurnedOffFormat, items, items);

    public static string SeveralTurnedOffForUser(int items) => Counted(SeveralTurnedOffForUserFormat, items, items);
    public static string TurnedOffInPlaces(string name, int places) => Format(TurnedOffInPlacesFormat, name, places);
    public static string TurnedOnInPlaces(string name, int places) => Format(TurnedOnInPlacesFormat, name, places);
    public static string SameElsewhere(string name) => Format(SameElsewhereFormat, name);
    public static string AlsoForTypes(string types) => Format(AlsoForTypesFormat, types);
    public static string SwitchedTogether(string types) => Format(SwitchedTogetherFormat, types);
    public static string KeptSinceItOpens(string types) => Format(KeptSinceItOpensFormat, types);
    public static string AllTypes(int types) => Format(AllTypesFormat, types);
    public static string OnlyType(string type) => Format(OnlyTypeFormat, type);
    public static string OnlyTheseTypes(int types) => Format(OnlyTheseTypesFormat, types);

    public static string SeveralTurnedOffForAll(int items) => Counted(SeveralTurnedOffForAllFormat, items, items);

    public static string SeveralTurnedOn(int items) => Counted(SeveralTurnedOnFormat, items, items);

    public static string ShownOnlyWithShift(string name) => Format(ShownOnlyWithShiftFormat, name);

    public static string SeveralShownOnlyWithShift(int items) => Counted(SeveralShownOnlyWithShiftFormat, items, items);

    public static string ShownAlways(string name) => Format(ShownAlwaysFormat, name);

    public static string CommandsSaved(int commands) => Counted(CommandsSavedFormat, commands, commands);

    public static string SeveralShownAlways(int items) => Counted(SeveralShownAlwaysFormat, items, items);

    public static string SeveralDeleted(int items) => Counted(SeveralDeletedFormat, items, items);

    public static string StayAsTheyAre(int items, string names) => Format(StayAsTheyAreFormat, items, names);

    public static string CameBack(int items, string names) => Format(CameBackFormat, items, names);

    public static string SeveralOfName(string name, int items) => Format(SeveralOfNameFormat, name, items);

    public static string WhatChanges(int steps) => Format(WhatChangesFormat, steps);

    public static string Undone(string change) => Format(UndoneFormat, change);

    public static string UndoChange(string change) => Format(UndoChangeFormat, change);

    public static string RedoChange(string change) => Format(RedoChangeFormat, change);

    /// <summary>One item may be on several pages, and all of them show the same one.</summary>
    public static string ActsIn(string pages) => Format(ActsInFormat, pages);

    public static string SharedClass(string items) => Format(SharedClassFormat, items);

    public static string LeavesOut(string items) => Format(LeavesOutFormat, items);

    /// <param name="item">The turned-off item that is the reason.</param>
    public static string LeftOut(string places, string item) => Format(LeftOutFormat, places, item);

    public static string AffectedItem(string item, string app, string places) => Format(AffectedItemFormat, item, app, places);

    public static string Value(string name) => Format(ValueFormat, name);

    public static string ValueAdded(string data) => Format(ValueAddedFormat, data);

    public static string ValueRemoved(string data) => Format(ValueRemovedFormat, data);

    public static string MovedTo(string key) => Format(MovedToFormat, key);

    public static string BeforeAfter(string before, string after) => Format(BeforeAfterFormat, before, after);

    public static string KeySize(int values, int keys) => Format(KeySizeFormat, values, keys);

    public static string Quoted(string text) => Format(QuotedFormat, text);

    public static string Conflict(string key) => Format(ConflictFormat, key);

    public static string HistoryUnreadable(int files) => Format(HistoryUnreadableFormat, files);

    /// <summary>What a screen reader says of an item in a list.</summary>
    public static string ItemName(string name, string state, string description) => Format(ItemNameFormat, name, state, description);

    public static string MoreTypes(string types, int others) => Format(MoreTypesFormat, types, others);

    public static string Found(int count) => Format(FoundFormat, count);

    public static string HiddenCount(int count) => Format(HiddenCountFormat, count);
    public static string HiddenOnCount(int count) => Format(HiddenOnCountFormat, count);
    public static string OpenHereWith(string profile) => Format(OpenHereWithFormat, profile);
    public static string TerminalNeverOpened(string terminal) => Format(TerminalNeverOpenedFormat, terminal);
    public static string TerminalUnreadable(string terminal) => Format(TerminalUnreadableFormat, terminal);
    public static string TerminalProfilesHint(string submenu) => Format(TerminalProfilesHintFormat, submenu);
    public static string TooManyProfiles(int most, int count) => Format(TooManyProfilesFormat, most, count);
    public static string UndoForAllUsers(int count) => Format(UndoForAllUsersFormat, count);
    public static string ChangesToUndo(int count) => Format(ChangesToUndoFormat, count);
    public static string ChangesThatStay(int count) => Format(ChangesThatStayFormat, count);
    public static string ChangesUndone(int count) => Format(ChangesUndoneFormat, count);
    public static string ChangesRedone(int count) => Format(ChangesRedoneFormat, count);
    public static string ChangesLeftOut(int count) => Format(ChangesLeftOutFormat, count);
    public static string InMenuAs(string line) => Format(InMenuAsFormat, line);
    public static string AddedNothing(int count) => Format(AddedNothingFormat, count);
    public static string LinesWithoutText(string names) => Format(LinesWithoutTextFormat, names);
    public static string DidNotAnswer(string names) => Format(DidNotAnswerFormat, names);
    public static string NotAskedSinceOff(int count) => Format(NotAskedSinceOffFormat, count);
    public static string NotInMenuOf(string name) => Format(NotInMenuOfFormat, name);
    public static string ShownItems(string items) => Format(ShownItemsFormat, items);
    public static string TurnedOffHere(string time) => Format(TurnedOffHereFormat, time);
    public static string TurnedOffHereWithOthers(string time) => Format(TurnedOffHereWithOthersFormat, time);

    public static string CopyField(string field) => Format(CopyFieldFormat, field);

    public static string Gone(string path) => Format(GoneFormat, path);

    public static string SignedBy(string name) => Format(SignedByFormat, name);

    /// <param name="name">What a certificate says that nobody vouches for.</param>
    public static string SignedAs(string name) => Format(SignedAsFormat, name);

    public static string ListSavedHint(string path) => Format(ListSavedHintFormat, path);

    public static string ListNote(int items, string time, string windows, string version) => Format(ListNoteFormat, items, time, windows, version);

    public static string SetForUser(string key) => Format(SetForUserFormat, key);

    public static string SetForAllUsers(string key) => Format(SetForAllUsersFormat, key);

    public static string EditTitle(string name) => Format(EditTitleFormat, name);

    public static string TakenConditionUntold(string condition) => Format(TakenConditionUntoldFormat, condition);

    public static string TakenEntriesLeftOut(string entries) => Format(TakenEntriesLeftOutFormat, entries);

    public static string TakenEntriesWithCondition(string entries) => Format(TakenEntriesWithConditionFormat, entries);

    public static string AddItem(string item) => Format(AddItemFormat, item);

    public static string EditItem(string item) => Format(EditItemFormat, item);

    public static string MoveItem(string item) => Format(MoveItemFormat, item);

    public static string Added(string item) => Format(AddedFormat, item);

    public static string Edited(string item) => Format(EditedFormat, item);

    public static string Moved(string item) => Format(MovedFormat, item);

    public static string DeleteEntry(string name) => Format(DeleteEntryFormat, name);

    public static string MoveUp(string name) => Format(MoveUpFormat, name);

    public static string MoveDown(string name) => Format(MoveDownFormat, name);

    public static string CopyOfName(string name) => Format(CopyOfNameFormat, name);

    public static string CommandSaved(string name) => Format(CommandSavedFormat, name);

    public static string CommandsFrom(string time) => Format(CommandsFromFormat, time);

    public static string NameInMenu(string name) => Format(NameInMenuFormat, name);

    public static string PreviewFor(IReadOnlyList<string> clicked) => clicked is [var first, var second, ..] ? Format(PreviewForSeveralFormat, first, second) : Format(PreviewForFormat, clicked[0]);

    public static string NamedValue(string name, string data) => Format(NamedValueFormat, name, data);

    public static string ShownFor(string places) => Format(ShownForFormat, places);

    public static string ShownForAsAdministrator(string places) => Format(ShownForAsAdministratorFormat, places);

    public static string ProblemNameTooLong(int longest) => Format(ProblemNameTooLongFormat, longest);

    public static string TooManyEntries(string submenu, int most, int count) => Format(TooManyEntriesFormat, submenu, most, count);

    /// <summary>The name of a ready-made command for the menu, with the mark for its key.</summary>
    /// <param name="id">See <see cref="Application.Commands.ReadyMadeEntry"/>.</param>
    public static string ReadyMade(string id) => Get($"ReadyMade{id}");

    /// <summary>What a ready-made command does; the entries of a submenu have no text of their own.</summary>
    public static string ReadyMadeHint(string id) => Get($"ReadyMade{id}Hint");

    public static string ProblemKeyUnreadable(string key) => Format(ProblemKeyUnreadableFormat, key);

    public static string ProblemNoClassId(string key) => Format(ProblemNoClassIdFormat, key);

    public static string ProblemClassNotRegistered(string classId) => Format(ProblemClassNotRegisteredFormat, classId);

    public static string ProblemFileMissing(string file) => Format(ProblemFileMissingFormat, file);

    public static string ProblemFileOutOfReach(string file) => Format(ProblemFileOutOfReachFormat, file);

    public static string ProblemClassOutOfReach(string classId) => Format(ProblemClassOutOfReachFormat, classId);

    public static string ProblemClassOnlyFor32Bit(string classId) => Format(ProblemClassOnlyFor32BitFormat, classId);

    public static string ProblemFileForOtherProcessor(string file) => Format(ProblemFileForOtherProcessorFormat, file);
    public static string MarkHiddenByFeature(string value) => Format(MarkHiddenByFeatureFormat, value);

    public static string ProblemNoAction(string key) => Format(ProblemNoActionFormat, key);

    public static string ProblemPackageUnreadable(string detail) => Format(ProblemPackageUnreadableFormat, detail);

    public static string LockOnlyWithItsApp(string app) => Format(LockOnlyWithItsAppFormat, app);

    public static string FileSize(int bytes) => Counted(FileSizeFormat, bytes, bytes);

    public static string FilesWithExtension(string extension) => Format(FilesWithExtensionFormat, extension);

    public static string CopyOf(string file) => Format(CopyOfFormat, file);

    public static string ProblemTextMissing(string reference) => Format(ProblemTextMissingFormat, reference);

    public static string ProblemFolderUnreadable(string detail) => Format(ProblemFolderUnreadableFormat, detail);

    public static string ProgramIsThereHint(string name) => Format(ProgramIsThereHintFormat, name);

    public static string ThingLeadsTo(string path) => Format(ThingLeadsToFormat, path);

    public static string ThingLeadsToGone(string path) => Format(ThingLeadsToGoneFormat, path);

    public static string FirstOfSeveral(string name) => Format(FirstOfSeveralFormat, name);

    public static string CopyFileName(string date) => Format(CopyFileNameFormat, date);

    public static string CopyMadeHint(int items, string path) => Counted(CopyMadeHintFormat, items, items, path);
    public static string AllInChosenMenu(int missing) => Format(AllInChosenMenuFormat, missing);

    public static string CopyLeftOut(string names) => Format(CopyLeftOutFormat, names);

    public static string CopyDetails(string windows, string version, int same) => Counted(CopyDetailsFormat, same, windows, version, same);

    public static string CommandsDetails(string windows, string version) => Format(CommandsDetailsFormat, windows, version);

    public static string PickedCount(int picked, int all) => Format(PickedCountFormat, picked, all);

    /// <summary>The same where there is no room for words.</summary>
    public static string PickedCountInShort(int picked, int all) => Format("{0}/{1}", picked, all);
    public static string ShowOneByOne(string item) => Format(ShowOneByOneFormat, item);
    public static string ShowInOneLine(string item) => Format(ShowInOneLineFormat, item);

    public static string GoneFile(string file) => Format(GoneFileFormat, file);

    public static string RestoreTitle(int items) => Format(RestoreTitleFormat, items);

    public static string Restored(int items, string copy) => Format(RestoredFormat, items, copy);

    public static string PutIntoSubmenu(string app) => Format(PutIntoSubmenuFormat, app);

    public static string TakenOutOfSubmenu(string app) => Format(TakenOutOfSubmenuFormat, app);

    public static string SwitchedOn(string option) => Format(SwitchedOnFormat, option);

    public static string SwitchedOff(string option) => Format(SwitchedOffFormat, option);

    public static string PutIntoMainMenu(string name) => Format(PutIntoMainMenuFormat, name);

    public static string PutUnderExtensions(string name) => Format(PutUnderExtensionsFormat, name);

    public static string ProblemBrokenSwitch(string key) => Format(ProblemBrokenSwitchFormat, key);

    public static string PutRight(string name) => Format(PutRightFormat, name);

    public static string IsPutRight(string name) => Format(IsPutRightFormat, name);

    public static string MovesWithIt(string names) => Format(MovesWithItFormat, names);

    public static string StartsCommand(string command) => Format(StartsCommandFormat, command);

    public static string StartsAsAdministrator(string command) => Format(StartsAsAdministratorFormat, command);

    public static string StartsHidden(string text) => Format(StartsHiddenFormat, text);

    public static string StartsInFolder(string text, string folder) => Format(StartsInFolderFormat, text, folder);

    public static string StartsClass(string name) => Format(StartsClassFormat, name);

    public static string StartsFile(string name) => Format(StartsFileFormat, name);

    public static string MoreSteps(int count) => Format(MoreStepsFormat, count);

    public static string CopiedClass(string name) => Format(CopiedClassFormat, name);

    public static string WasInCopy(string text) => Format(WasInCopyFormat, text);

    public static string ClassNamed(string name) => Format(ClassNamedFormat, name);

    public static string NameInCopy(string name) => Format(NameInCopyFormat, name);

    public static string InSubmenu(string names) => Format(InSubmenuFormat, names);

    public static string CopyFrom(string computer, string time) => Format(CopyFromFormat, computer, time);

    public static string NewerVersion(string version) => Format(NewerVersionFormat, version);

    public static string AboutVersion(string version) => Format(AboutVersionFormat, version);

    public static string RemoveForAllUsers(int count) => Format(RemoveForAllUsersFormat, count);

    public static string RemovedFromMenus(int count) => Format(RemovedFromMenusFormat, count);

    public static string ItemOnAgain(string item) => Format(ItemOnAgainFormat, item);

    public static string ItemsOnAgain(int items) => Counted(ItemsOnAgainFormat, items, items);

    public static string NewItem(string item) => Format(NewItemFormat, item);

    public static string NewItems(int items) => Counted(NewItemsFormat, items, items);

    public static string AppAddedItem(string app, string item) => Format(AppAddedItemFormat, app, item);

    public static string AppAddedItems(string app, int items) => Counted(AppAddedItemsFormat, items, app, items);

    public static string TwoAppsAddedItems(string app, string other, int items) => Counted(TwoAppsAddedItemsFormat, items, app, other, items);

    /// <param name="others">How many apps there are beside the first.</param>
    public static string AppsAddedItems(string app, int others, int items) => Counted(AppsAddedItemsFormat, items, app, others, items);

    /// <param name="news">What is new.</param>
    /// <param name="time">A time of today, a day or a date.</param>
    public static string NewsSince(string news, string time) => Format(NewsSinceFormat, news, time);

    public static string NamesAndMore(string names, int others) => Format(NamesAndMoreFormat, names, others);

    public static string OnAgainSince(string time) => Format(OnAgainSinceFormat, time);

    public static string FirstSeen(string time) => Format(FirstSeenFormat, time);

    public static string DayAndTime(string day, string time) => Format(DayAndTimeFormat, day, time);

    /// <summary>What a screen reader says of the page in the list of pages.</summary>
    public static string NewsCount(int items) => Format(NewsCountFormat, items);

    /// <param name="news">What is new, all of it turned off by the app.</param>
    public static string NewsTurnedOff(string news) => Format(NewsTurnedOffFormat, news);

    /// <param name="news">The names of what is new.</param>
    /// <param name="turnedOff">The names of those that the app has turned off.</param>
    public static string SomeTurnedOff(string news, string turnedOff) => Format(SomeTurnedOffFormat, news, turnedOff);

    /// <summary>The single things the extension of an app adds.</summary>
    public static string EntriesOf(string app) => Format(EntriesTitleFormat, app);

    /// <param name="place">Where the app itself has the same settings.</param>
    public static string EntriesHint(string app, string place) => Format(EntriesHintFormat, app, place);

    public static string EntriesCount(int turnedOn, int all) => Format(EntriesCountFormat, turnedOn, all);

    /// <param name="name">What the app calls the setting.</param>
    public static string EntriesSubmenuHint(string name, string app) => Format(EntriesSubmenuHintFormat, name, app);

    public static string EntriesOneCommand(string app) => Format(EntriesOneCommandFormat, app);

    public static string EntryGone(string app) => Format(EntryGoneFormat, app);

    /// <param name="subject">What it is asked about.</param>
    public static string LookHint(string subject) => Format(LookHintFormat, subject);

    public static string LookFor(string subject) => Format(LookForFormat, subject);

    public static string LookNothing(string subject) => Format(LookNothingFormat, subject);

    public static string SampleFile(string extension) => Format(SampleFileFormat, extension);

    public static string SlowItemWaits(string again, string first) => Format(SlowItemWaitsFormat, again, first);

    /// <param name="subject">What it was tried on.</param>
    public static string Tried(string subject) => Format(TriedFormat, subject);

    public static string TrialEnded(int code) => Format(TrialEndedFormat, code.ToString(CultureInfo.InvariantCulture));

    /// <param name="reason">A sentence of Windows.</param>
    public static string TrialFailed(string reason) => Format(TrialFailedFormat, reason);

    public static string SampleDrive(string drive) => Format(SampleDriveFormat, drive);

    public static string LookTimedOut(int seconds) => Format(LookTimedOutFormat, seconds);

    /// <param name="reason">What Windows says of it.</param>
    public static string LookNotLoaded(string reason) => Format(LookNotLoadedFormat, reason);

    public static string LookTime(string again, string first) => Format(LookTimeFormat, again, first);

    public static string LookTimeAlways(string time) => Format(LookTimeAlwaysFormat, time);

    public static string LookTimeOfCommand(string again, string first) => Format(LookTimeOfCommandFormat, again, first);

    /// <summary>For an item that is off.</summary>
    public static string LookTimeOff(string again, string first) => Format(LookTimeOffFormat, again, first);

    public static string LookTimeAlwaysOff(string time) => Format(LookTimeAlwaysOffFormat, time);

    /// <summary>What a screen reader says of an item that opens a submenu.</summary>
    public static string LookLineOpens(string text) => Format(LookLineOpensFormat, text);

    /// <summary>What a screen reader says of an item that is gray.</summary>
    public static string LookLineGray(string text) => Format(LookLineGrayFormat, text);

    public static string LookLinesLeftOut(int count) => Format(LookLinesLeftOutFormat, count);

    public static string Milliseconds(string count) => Format(MillisecondsFormat, count);

    public static string Seconds(string count) => Format(SecondsFormat, count);

    public static string FirstTime(string time) => Format(FirstTimeFormat, time);

    public static string SlowestShort(string time) => Format(SlowestShortFormat, time);

    public static string MeasuringItem(int number, int all, string name) => Format(MeasuringItemFormat, number, all, name);

    public static string ModernMenuWaits(string again, string first) => Format(ModernMenuWaitsFormat, again, first);

    public static string ClassicMenuWaits(string again, string first) => Format(ClassicMenuWaitsFormat, again, first);

    public static string NotMeasured(string names) => Format(NotMeasuredFormat, names);

    public static string SlowestEachTime(string name, string time) => Format(SlowestEachTimeFormat, name, time);

    public static string SlowestFirstTime(string name, string time) => Format(SlowestFirstTimeFormat, name, time);

    public static string ItemBackTitle(string item) => Format(ItemBackTitleFormat, item);

    public static string ItemsBackTitle(int items) => Counted(ItemsBackTitleFormat, items, items);

    public static string TurnOffItemAgain(string item) => Format(TurnOffItemAgainFormat, item);

    public static string TurnOffItemsAgain(int items) => Counted(TurnOffItemsAgainFormat, items, items);

    public static string ItemOffAgain(string item) => Format(ItemOffAgainFormat, item);

    public static string ItemsOffAgain(int items) => Counted(ItemsOffAgainFormat, items, items);

    public static string ItemOffAgainForUser(string item) => Format(ItemOffAgainForUserFormat, item);

    public static string ItemsOffAgainForUser(int items) => Counted(ItemsOffAgainForUserFormat, items, items);

    public static string ItemOffAgainForAll(string item) => Format(ItemOffAgainForAllFormat, item);

    public static string ItemsOffAgainForAll(int items) => Counted(ItemsOffAgainForAllFormat, items, items);

    /// <param name="action">What the button for it says.</param>
    public static string BlockInstead(string action) => Format(BlockInsteadFormat, action);

    public static string ItemsNewOrOnAgain(int items) => Counted(ItemsNewOrOnAgainFormat, items, items);

    public static string OtherTurnedThemOn(string items) => Format(OtherTurnedThemOnFormat, items);

    public static string ItComesBack(int times) => Counted(ItComesBackFormat, times, times);

    public static string TheyComeBack(string items) => Format(TheyComeBackFormat, items);

    public static string TheyMayBeYou(string items) => Format(TheyMayBeYouFormat, items);

    public static string OnAgainOften(int times, string time) => Counted(OnAgainOftenFormat, times, times, time);

    /// <summary>What a known item is called in the menu, or the items when they are several.</summary>
    /// <param name="id">See <see cref="Application.Advice.KnownItem"/>.</param>
    public static string Suggested(string id) => Get($"Suggested{id}");

    /// <summary>What this app calls an item in the place of a name that says nothing; empty when it has no such name.</summary>
    /// <param name="id">See <see cref="Application.Names.KnownName"/>. For what is also suggested the text is the one that is read there.</param>
    public static string Named(string id) => Get($"Named{id}") is { Length: > 0 } name ? name : Suggested(id);

    /// <summary>What is lost without a known item, and how to do the same.</summary>
    public static string SuggestedLoss(string id) => Get($"Suggested{id}Loss");

    public static string AlreadyOff(int items) => Format(AlreadyOffFormat, items);

    public static string ShowItemsOf(string item) => Format(ShowItemsOfFormat, item);

    public static string TurnOnNamed(string item) => Format(TurnOnNamedFormat, item);

    /// <summary>On a button.</summary>
    public static string TurnOffMany(int items) => Counted(TurnOffManyFormat, items, items);

    /// <summary>Where a known item is on whatever the user does.</summary>
    public static string StaysFor(string places) => Format(StaysForFormat, places);

    /// <param name="subjects">The places, or whatever else tells the items of this name apart.</param>
    public static string NameWithSubjects(string name, string subjects) => Format(NameWithSubjectsFormat, name, subjects);

    /// <summary>What a screen reader says of the link: there is one for each group.</summary>
    public static string PickAllOf(string group) => Format(PickAllOfFormat, group);

    /// <inheritdoc cref="PickAllOf"/>
    public static string PickNoneOf(string group) => Format(PickNoneOfFormat, group);

    /// <summary>Texts of whole sentences, one after the other, without those that are empty. The full stop of Japanese and Chinese is as wide as a
    /// letter and has no space after it.</summary>
    public static string Sentences(params string[] texts) =>
        texts.Where(text => text.Length > 0).Aggregate("", (said, next) => said.Length == 0 || said.EndsWith('。') ? said + next : $"{said} {next}");

    /// <summary>Names in one line, with the sign between them that the language has for that.</summary>
    public static string Listed(IEnumerable<string> names) => string.Join(Language is "ja-JP" or "zh-CN" ? "、" : ", ", names);

    /// <param name="count">What the text is about: its words take the form that goes with it.</param>
    private static string Counted(string format, int count, params object[] values) => Format(Plural.Of(format, Language, count), values);

    /// <summary>Numbers are written as the user has them written everywhere, whatever language the text is in.</summary>
    private static string Format(string format, params object[] values) => string.Format(CultureInfo.CurrentCulture, format, values);

    private static string Get([CallerMemberName] string key = "") => Read(key, _context);

    private static string Read(string key, ResourceContext context) => Texts.TryGetValue(key, context)?.ValueAsString ?? "";

    private static ResourceContext ContextOf(string language)
    {
        var context = Resources.CreateResourceContext();
        context.QualifierValues[KnownResourceQualifierName.Language] = language;
        return context;
    }

    private static bool IsSame(string language, string? other) => string.Equals(language, other, StringComparison.OrdinalIgnoreCase);
}
