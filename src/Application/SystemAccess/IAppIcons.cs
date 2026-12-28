using WinContextMenuEditor.Application.Commands;

namespace WinContextMenuEditor.Application.SystemAccess;

/// <summary>Icons of the apps of the Store that commands start. The classic menu shows an icon only from an icon file, a program or a library. An app of the Store has
/// none of these but in a folder that is called by its version, and is gone with the next one.</summary>
public interface IAppIcons
{
    /// <summary>Keeps the picture of an app as an icon file, for as long as the user keeps their commands.</summary>
    /// <returns>Null when no icon can be made of it.</returns>
    KeptIcon? Keep(AppPicture picture);

    /// <summary>True for an icon that would be among these, but is not: a command from a copy may name one that only another computer has.</summary>
    /// <param name="icon">As a command has it: a number may stand behind the file.</param>
    bool IsMissing(string icon);

    /// <summary>Deletes them all.</summary>
    /// <exception cref="IOException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    void Clear();
}

/// <param name="File">Empty for no icon.</param>
/// <param name="OnDark">The one for the dark theme; empty when it is the same.</param>
/// <param name="InClassic">The one for the classic menu; empty when it is <paramref name="File"/>.</param>
public sealed record KeptIcon(string File, string OnDark, string InClassic = "")
{
    /// <summary>What a command has in the menus it is in. The classic one has a single icon for both themes, and some apps have a black picture for the one and a white picture for
    /// the other: only that for the theme of now can be seen there.</summary>
    public KeptIcon For(CommandMenus menus, bool isDark) =>
        !isDark || OnDark.Length == 0 || !menus.HasFlag(CommandMenus.Classic) ? this
        : menus.HasFlag(CommandMenus.Modern) ? this with { InClassic = OnDark }
        : new KeptIcon(OnDark, "");
}
