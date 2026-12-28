using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Desktop.Items;

namespace WinContextMenuEditor.Desktop.Commands;

/// <summary>Says what is about commands in the words of the user.</summary>
internal static class CommandWording
{
    public static string Of(CommandProblemKind problem) => problem switch
    {
        CommandProblemKind.NameMissing => UiText.ProblemNameMissing,
        CommandProblemKind.NameTooLong => UiText.ProblemNameTooLong(MenuText.Longest),
        CommandProblemKind.NameIsReference => UiText.ProblemNameIsReference,
        CommandProblemKind.ProgramMissing => UiText.ProblemProgramMissing,
        CommandProblemKind.ProgramNotFound => UiText.ProblemProgramNotFound,
        CommandProblemKind.ProgramIsDocument => UiText.ProblemProgramIsDocument,
        CommandProblemKind.ArgumentsUnused => UiText.ProblemArgumentsUnused,
        CommandProblemKind.NotForAdministrator => UiText.ProblemNotForAdministrator,
        CommandProblemKind.ShortcutToBatchFile => UiText.ProblemShortcutToBatchFile,
        CommandProblemKind.QuotationNotClosed => UiText.ProblemQuotationNotClosed,
        CommandProblemKind.PathNotQuoted => UiText.ProblemPathNotQuoted,
        CommandProblemKind.PromptNotUnderstood => UiText.ProblemPromptNotUnderstood,
        CommandProblemKind.FolderNotMarked => UiText.ProblemFolderNotMarked,
        CommandProblemKind.SecondPrompt => UiText.ProblemSecondPrompt,
        CommandProblemKind.MarksTakenAlong => UiText.ProblemMarksTakenAlong,
        CommandProblemKind.RoomForOnePath => UiText.ProblemRoomForOnePath,
        CommandProblemKind.ItemOfBackground => UiText.ProblemItemOfBackground,
        CommandProblemKind.IconNotFound => UiText.ProblemIconNotFound,
        CommandProblemKind.MenuMissing => UiText.ProblemMenuMissing,
        CommandProblemKind.PlaceMissing => UiText.ProblemPlaceMissing,
        CommandProblemKind.PlaceNotInModernMenu => UiText.ProblemPlaceNotInModernMenu,
        CommandProblemKind.ItemOfModernMenu => UiText.ProblemItemOfModernMenu,
        CommandProblemKind.ExtensionMissing => UiText.ProblemExtensionMissing,
        CommandProblemKind.ExtensionInvalid => UiText.ProblemExtensionInvalid,
        CommandProblemKind.PatternInvalid => UiText.ProblemPatternInvalid,
        _ => throw new ArgumentOutOfRangeException(nameof(problem), problem, message: null),
    };

    public static string Of(NotTaken reason) => reason switch
    {
        NotTaken.RunByCode => UiText.NotTakenRunByCode,
        NotTaken.SentToApp => UiText.NotTakenSentToApp,
        NotTaken.NoProgram => UiText.NotTakenNoProgram,
        NotTaken.ProgramMissing => UiText.NotTakenProgramMissing,
        NotTaken.NeedsItem => UiText.NotTakenNeedsItem,
        NotTaken.PlaceNotInModernMenu => UiText.NotTakenPlace,
        NotTaken.NothingInside => UiText.NotTakenNothingInside,
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, message: null),
    };

    public static string Of(TakenNote note) => note.Kind switch
    {
        TakenNoteKind.ConditionUntold => UiText.TakenConditionUntold(note.Detail),
        TakenNoteKind.ConditionOfCode => UiText.TakenConditionOfCode,
        TakenNoteKind.NeedsShift => UiText.TakenNeedsShift,
        TakenNoteKind.KindOfFolder => UiText.TakenKindOfFolder,
        TakenNoteKind.ExtensionsOfNow => UiText.TakenExtensionsOfNow,
        TakenNoteKind.ExtensionsUntold => UiText.TakenExtensionsUntold,
        TakenNoteKind.EntriesLeftOut => UiText.TakenEntriesLeftOut(note.Detail),
        TakenNoteKind.EntriesWithCondition => UiText.TakenEntriesWithCondition(note.Detail),
        _ => throw new ArgumentOutOfRangeException(nameof(note), note.Kind, message: null),
    };

    /// <summary>What a command is shown for, in few words.</summary>
    public static string PlacesOf(TakenCommand taken) => Wording.PlacesOf(FileFilter.Narrowed(taken.Places, taken.Settings.Files.Extensions), isWhole: false);

    public static string Of(ReadyMadeGroup group) => group switch
    {
        ReadyMadeGroup.OpenHere => UiText.ReadyMadeGroupOpenHere,
        ReadyMadeGroup.FilesAndFolders => UiText.ReadyMadeGroupFilesAndFolders,
        ReadyMadeGroup.Programs => UiText.ReadyMadeGroupPrograms,
        ReadyMadeGroup.Explorer => UiText.ReadyMadeGroupExplorer,
        ReadyMadeGroup.Windows => UiText.ReadyMadeGroupWindows,
        _ => throw new ArgumentOutOfRangeException(nameof(group), group, message: null),
    };
}
