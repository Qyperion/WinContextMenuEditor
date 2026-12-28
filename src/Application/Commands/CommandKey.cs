using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Commands;

/// <summary>A key of a command, and the place it is shown for: that of the submenu at the top when it is in one. A command that is
/// shown for several places has a key for each in the classic menu.</summary>
/// <param name="Place">Null for the key of the modern menu, which holds the command for all of its places.</param>
public sealed record CommandKey(MenuPlace? Place, RegistryLocation Location)
{
    public bool IsModern => Place is null;

    public static IReadOnlyList<CommandKey> Of(IEnumerable<MenuItem> parts) =>
    [
        .. parts.OfType<IKeyedCommand>().Select(part => new CommandKey((part as ShellVerb)?.Place, part.Key)),
    ];

    public static CommandMenus MenusOf(IEnumerable<CommandKey> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);

        return keys.Aggregate(CommandMenus.None, (menus, key) => menus | (key.IsModern ? CommandMenus.Modern : CommandMenus.Classic));
    }
}

/// <summary>The menus a command of the user is in.</summary>
[Flags]
public enum CommandMenus
{
    None = 0,
    Modern = 1,
    Classic = 2,
    Both = Modern | Classic,
}
