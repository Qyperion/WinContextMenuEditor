using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Commands;

/// <summary>Why a command of the classic menu cannot be taken into the modern one.</summary>
public enum NotTaken
{
    /// <summary>A class does the work.</summary>
    RunByCode,

    /// <summary>It is a message to an app that runs already (DDE).</summary>
    SentToApp,
    NoProgram,
    ProgramMissing,

    /// <summary>The program gets an item of the shell or a printer, and the library behind the modern menu has only paths to give.</summary>
    NeedsItem,
    PlaceNotInModernMenu,

    /// <summary>A submenu without an entry that could be taken.</summary>
    NothingInside,
}

/// <summary>What is not the same as in the classic menu.</summary>
public enum TakenNoteKind
{
    /// <summary>The app has a condition nobody but Windows can check. The detail is the condition.</summary>
    ConditionUntold,

    /// <summary>The code of the app tells when the command is shown.</summary>
    ConditionOfCode,
    NeedsShift,

    /// <summary>It is for folders with content of one kind only.</summary>
    KindOfFolder,

    /// <summary>It is for the files of a program or of a kind, and these are their extensions as of now.</summary>
    ExtensionsOfNow,

    /// <summary>It is for files no extension can be told of.</summary>
    ExtensionsUntold,

    /// <summary>Entries of the submenu that could not be taken. The detail has their names.</summary>
    EntriesLeftOut,

    /// <summary>Entries of the submenu with a condition of the app. The detail has their names, each with its condition.</summary>
    EntriesWithCondition,
}

public sealed record TakenNote(TakenNoteKind Kind, string Detail = "");

/// <summary>A command or a submenu of another app as one of the user for the modern menu.</summary>
/// <param name="Entries">What is in the submenu; null for a command.</param>
/// <param name="Places">Those of the modern menu.</param>
public sealed record TakenCommand(CommandSettings Settings, IReadOnlyList<MenuDraft>? Entries, IReadOnlyList<MenuPlace> Places, IReadOnlyList<TakenNote> Notes)
{
    public bool IsSubmenu => Entries is not null;
}
