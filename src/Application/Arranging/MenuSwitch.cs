using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Arranging;

/// <summary>A switch of the modern menu that the user can arrange. Windows has all of them on one page of its settings, and keeps a key with a number for
/// each.</summary>
/// <param name="Name">The path of its key from the one that holds them all.</param>
/// <param name="IsOnByDefault">What counts when nobody has set it, for all users neither.</param>
public sealed record MenuSwitch(string Name, bool IsOnByDefault)
{
    internal const string Commands = "verbs";
    internal const string Extensions = "extensions";

    /// <summary>What comes after the name in the family name of a package.</summary>
    private const int LengthOfPublisher = 13;

    /// <summary>The submenu with the commands of apps that are not in the main menu.</summary>
    public static readonly MenuSwitch ShowExtensions = new("ShowExtensions", IsOnByDefault: true);

    /// <summary>The entry that opens the classic menu.</summary>
    public static readonly MenuSwitch ShowMore = new("ShowMore", IsOnByDefault: false);

    /// <summary>Cut, copy and the like as entries with a text, and not as a row of icons.</summary>
    public static readonly MenuSwitch DemoteTopBar = new("DemoteTopBar", IsOnByDefault: false);
    public static readonly MenuSwitch CloudStorageActions = new("CloudStorageActions", IsOnByDefault: true);
    public static readonly MenuSwitch MoveProperties = new("MoveProperties", IsOnByDefault: false);
    public static readonly MenuSwitch ShowCustomizeMenu = new("ShowCustomizeMenu", IsOnByDefault: true);

    public static readonly MenuSwitch SendTo = new($@"{Commands}\sendto", IsOnByDefault: false);
    public static readonly MenuSwitch Print = new($@"{Commands}\print", IsOnByDefault: false);
    public static readonly MenuSwitch CreateShortcut = new($@"{Commands}\link", IsOnByDefault: false);
    public static readonly MenuSwitch CopyAsPath = new($@"{Commands}\copyaspath", IsOnByDefault: true);
    public static readonly MenuSwitch Rotate = new($@"{Commands}\rotate90", IsOnByDefault: false);

    /// <summary>How the menu is arranged, whichever commands are in it.</summary>
    public static IReadOnlyList<MenuSwitch> OfMenu { get; } = [ShowExtensions, ShowMore, DemoteTopBar, CloudStorageActions, MoveProperties, ShowCustomizeMenu];

    /// <summary>The commands of Windows itself.</summary>
    public static IReadOnlyList<MenuSwitch> OfCommands { get; } = [SendTo, Print, CreateShortcut, CopyAsPath, Rotate];

    /// <summary>Puts all commands of a package into the main menu. The others are in the submenu.</summary>
    public static MenuSwitch OfExtensions(string familyName) => new($@"{Extensions}\{familyName}", IsOnByDefault: false);

    /// <returns>Null for a name that Windows has no switch by.</returns>
    public static MenuSwitch? Of(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return OfMenu.Concat(OfCommands).FirstOrDefault(known => string.Equals(known.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? (name.StartsWith($@"{Extensions}\", StringComparison.OrdinalIgnoreCase) && name[(Extensions.Length + 1)..] is var family && IsFamilyName(family) ? OfExtensions(family) : null);
    }

    /// <summary>The family name of the package it is about; null for any other switch.</summary>
    public string? FamilyName => Group is Extensions ? Name[(Extensions.Length + 1)..] : null;

    public bool IsOfCommand => Group is Commands;

    /// <summary>The key that several switches share; null for one of the menu itself.</summary>
    internal string? Group => Name.IndexOf('\\', StringComparison.Ordinal) is > 0 and var end ? Name[..end] : null;

    internal static bool IsFamilyName(string text) =>
        text.Split('_') is [{ Length: >= 3 and <= 50 } name, { Length: LengthOfPublisher } publisher]
        && name.All(letter => char.IsAsciiLetterOrDigit(letter) || letter is '.' or '-') && publisher.All(char.IsAsciiLetterOrDigit);
}

/// <summary>What counts for a switch now.</summary>
/// <param name="Key">The key that says it: that of the user, or else the one for all users, whether there is one or not.</param>
/// <param name="IsSet">True when the user has moved it, here or in the settings of Windows.</param>
/// <param name="IsBroken">True when something else than a number is there. It says nothing then, but keeps Windows from opening the modern menu wherever
/// that would have it. To switch it puts that right. Of a protected switch that is not known.</param>
public sealed record MenuSwitchState(MenuSwitch Switch, bool IsOn, RegistryLocation Key, bool IsSet, bool IsBroken)
{
    /// <summary>What to tell of one that is broken; null for any other.</summary>
    public ReadProblem? Problem => IsBroken ? new ReadProblem(Switch.FamilyName is null ? ReadProblemKind.BrokenSwitch : ReadProblemKind.BrokenPlace, ArrangedMenu.KeyOfUser(Switch).ToString()) : null;
}
