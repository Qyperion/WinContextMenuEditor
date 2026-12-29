namespace WinContextMenuEditor.Domain;

public enum ReadProblemKind
{
    /// <summary>The key exists, but this user may not read it.</summary>
    KeyUnreadable,

    /// <summary>Neither the handler's key nor its value names a class.</summary>
    NoClassId,

    /// <summary>The class that does the work is registered nowhere.</summary>
    ClassNotRegistered,

    /// <summary>The class is registered for 32-bit programs only: they load it, Explorer does not.</summary>
    ClassOnlyFor32Bit,

    /// <summary>The class is not registered as others are, but it may be there all the same: it belongs to a package that nothing is known of.</summary>
    ClassOutOfReach,

    /// <summary>The program or library behind the item is gone from the disk.</summary>
    FileMissing,

    /// <summary>The program or library was not found, but it may be there: on a drive that is not connected, on another computer, or where this
    /// user may not look.</summary>
    FileOutOfReach,

    /// <summary>The library behind the item is there, but for another processor than Explorer, which cannot load it. Most items are not shown then; a command may be, and does
    /// nothing.</summary>
    FileForOtherProcessor,

    /// <summary>The command starts nothing: no program, no handler, no submenu.</summary>
    NoAction,

    /// <summary>A package, or the list of packages, could not be read: it may have commands nobody sees here.</summary>
    PackageUnreadable,

    /// <summary>The user made the command for the modern menu, but Windows has no package of this app to show it by.</summary>
    NotInModernMenu,

    /// <summary>The text of the item is in a library that has none, and without it Windows does not show the item.</summary>
    TextMissing,

    /// <summary>The order of the submenu "New" is kept, and the item came after that: Windows does not show it.</summary>
    NotInKeptOrder,

    /// <summary>A folder whose files are the items of a menu could not be read.</summary>
    FolderUnreadable,

    /// <summary>The shortcut lacks the mark by which the menu under Win+X takes it, so Windows does not show it.</summary>
    NotForWinX,

    /// <summary>The switch of the item is something else than a number. As long as it is, Windows opens the classic menu in the place of the modern one
    /// wherever that would have the item, also when it is off.</summary>
    BrokenSwitch,

    /// <summary>The same for what says where the modern menu has the commands of a package. The switch of the item is another one.</summary>
    BrokenPlace,
}

/// <param name="Detail">What the problem is about: a key, a class, a path, a package.</param>
public sealed record ReadProblem(ReadProblemKind Kind, string Detail);
