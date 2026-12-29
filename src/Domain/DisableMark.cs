namespace WinContextMenuEditor.Domain;

public enum DisableMarkKind
{
    LegacyDisable,
    ProgrammaticAccessOnly,

    /// <summary>On Windows for ARM64 it is <c>ShowBasedOnVelocityId</c>. Where a class makes the command, Windows heeds this only once the command names that class no more: then the
    /// name of it has a dash.</summary>
    HideBasedOnVelocityId,
    CommandFlags,

    /// <summary>The handler's key lies in <c>-ContextMenuHandlers</c>, where Windows does not look.</summary>
    MovedAside,

    /// <summary>The user has a key of the same name whose value names no class. Windows takes it before that of all users, and finds nothing to
    /// load.</summary>
    ClassHidden,

    /// <summary>The class is listed in <c>Shell Extensions\Blocked</c>.</summary>
    Blocked,

    /// <summary>What this app writes for a command of the user in the modern menu.</summary>
    TurnedOff,

    /// <summary>The key of a program says that it is not to be offered.</summary>
    NoOpenWith,

    /// <summary>The user has switched it off, here or in the settings of Windows.</summary>
    SwitchedOff,

    /// <summary>Windows leaves it out until somebody switches it on. There is nothing to take away then.</summary>
    OffByDefault,
}

/// <summary>One thing that keeps an item out of the menu, and where it is written: the item is back once all of its marks are
/// gone.</summary>
/// <param name="ValueName">The name exactly as stored; null when the place of the key is the mark, or when nothing is stored.</param>
public sealed record DisableMark(DisableMarkKind Kind, RegistryLocation Key, string? ValueName);
