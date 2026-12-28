namespace WinContextMenuEditor.Application.SystemAccess;

/// <summary>Reads and writes the bytes of shortcuts (<c>.lnk</c>); no file is touched.</summary>
public interface IShortcuts
{
    /// <returns>Null when this is no shortcut.</returns>
    Shortcut? Read(byte[] bytes);

    /// <summary>Makes a shortcut to a program or a document.</summary>
    /// <param name="old">The shortcut to change, which keeps all else it has; null for a new one.</param>
    /// <param name="isForWinX">True to mark it as one that the menu under Win+X takes.</param>
    /// <exception cref="IOException">Windows made none of it.</exception>
    byte[] Write(ShortcutTarget target, byte[]? old, bool isForWinX);
}

/// <param name="Icon">A file, with the number of the icon in it after a comma; empty for that of the target.</param>
public sealed record ShortcutTarget(string File, string Arguments, string Icon)
{
    /// <summary>True to have Windows ask for the rights of an administrator.</summary>
    public bool AsAdministrator { get; init; }
}

/// <param name="Target">The file, or the name of an app of the Store.</param>
/// <param name="IsFile">False for an app or a place that is no file.</param>
/// <param name="IsForWinX">True when the menu under Win+X takes it: it asks for a mark that fits the target and the arguments, so that
/// no program puts itself there by copying a file.</param>
public sealed record Shortcut(string Target, bool IsFile, string Arguments, string Icon, bool IsForWinX)
{
    /// <summary>True when Windows asks for the rights of an administrator before it starts the target.</summary>
    public bool AsAdministrator { get; init; }

    /// <summary>A shortcut may name its file twice. The first name counts as long as that file is there, so this is what would be started when files come or
    /// go; null when both are the same.</summary>
    public string? OtherTarget { get; init; }
}
