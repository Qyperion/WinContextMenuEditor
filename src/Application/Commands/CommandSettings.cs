namespace WinContextMenuEditor.Application.Commands;

public enum CommandPosition
{
    /// <summary>Where the menu has the commands of its kind.</summary>
    Usual,
    Top,
    Bottom,
}

/// <summary>For how many clicked items at once a command is shown. It starts once for each of them.</summary>
public enum SelectionLimit
{
    Fifteen,
    One,
    None,

    /// <summary>In the modern menu it starts once, with the paths of all. The classic menu can only start it for each.</summary>
    Together,
}

/// <summary>What only the modern menu can do, since the library of this app stands behind it.</summary>
public sealed record ModernSettings
{
    /// <summary>As <see cref="CommandSettings.Icon"/>, for the dark theme; empty when one icon serves both.</summary>
    public string IconOnDark { get; init; } = "";

    /// <summary>Where the program starts, with the same signs as the arguments; empty for the folder of what was clicked.</summary>
    public string WorkingFolder { get; init; } = "";

    /// <summary>The arguments when one program is started for more than one item; empty for the usual ones.</summary>
    public string ArgumentsForSeveral { get; init; } = "";

    /// <summary>What stands between the paths of several items within an argument. Empty when each of them is to have an argument of its own.</summary>
    public string Separator { get; init; } = "";

    /// <summary>The commands of the classic menu it was made from, by their keys under <c>Software\Classes</c>, one in a line; empty for a
    /// command of its own.</summary>
    public string TakenFrom { get; init; } = "";
}

/// <summary>What the user can set of a command or of a submenu, wherever it is kept.</summary>
public sealed record CommandSettings
{
    /// <summary>With the ampersand before the letter that is its key; see <see cref="MenuText"/>.</summary>
    public string Name { get; init; } = "";

    /// <summary>Empty for a submenu.</summary>
    public CommandLine Line { get; init; } = new("", "");

    /// <summary>A file, with the number of the icon in it after a comma; empty for none.</summary>
    public string Icon { get; init; } = "";

    /// <summary>The same for the classic menu alone, which has a single one for both themes; empty when it is <see cref="Icon"/>.</summary>
    public string IconInClassic { get; init; } = "";

    public CommandPosition Position { get; init; }

    /// <summary>Shown only when Shift is held down.</summary>
    public bool NeedsShift { get; init; }

    public SelectionLimit SelectionLimit { get; init; }

    public bool HasShield { get; init; }

    /// <summary>Shown in the windows of Explorer, but not on the desktop.</summary>
    public bool IsOnlyInExplorer { get; init; }

    /// <summary>The program is not started in the folder of what was clicked.</summary>
    public bool KeepsWorkingFolder { get; init; }

    /// <summary>Never what a double-click does.</summary>
    public bool IsNeverDefault { get; init; }

    /// <summary>Shown gray where its condition does not hold, and not left out.</summary>
    public bool IsGrayWhenUnavailable { get; init; }

    public FileFilter Files { get; init; } = FileFilter.None;

    public ModernSettings Modern { get; init; } = new();
}
