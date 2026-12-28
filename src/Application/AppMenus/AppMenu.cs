using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.AppMenus;

/// <summary>An app whose extension adds what the user has chosen in the settings of that app.</summary>
/// <param name="App">What the entries are named after in the menu.</param>
/// <param name="Place">Where the app itself has these settings, by the names in its menus and windows in English.</param>
/// <param name="Classes">Those behind its extension, in whichever menus it is.</param>
/// <param name="Submenu">Whether the entries come in a submenu of their own; null for an app without the choice.</param>
/// <param name="Entries">In the order of the menu.</param>
public sealed record AppMenu(string App, string Place, IReadOnlyList<Guid> Classes, AppSwitch? Submenu, IReadOnlyList<AppSwitch> Entries)
{
    /// <summary>Files the app goes by in place of the registry when one of them is there. A name alone is that of a file beside the
    /// library.</summary>
    public IReadOnlyList<string> FilesInstead { get; init; } = [];

    /// <summary>True for an app of the modern menu, where each has room for a single item: without the submenu that is one command. Which one
    /// is another setting of the app, not one of the entries.</summary>
    public bool NeedsSubmenuInModernMenu { get; init; }

    /// <summary>True for an app that has a submenu in the modern menu whatever the user chose for the classic one.</summary>
    public bool IsSubmenuInModernMenu { get; init; }

    /// <summary>True when the library reads the settings only when it is loaded.</summary>
    public bool IsReadOnce { get; init; }

    public IEnumerable<AppSwitch> Switches => Submenu is null ? Entries : Entries.Prepend(Submenu);
}

/// <summary>Something that is on or off in the settings of an app. All of these are numbers, and belong to the user.</summary>
/// <param name="Name">What the app calls it in English.</param>
/// <param name="Key">The path of the key in the hive of the user.</param>
/// <param name="Bits">The part of the number that says it. The rest is about other things, and never changed.</param>
/// <param name="On">What that part becomes when it is turned on. To the app, anything but zero there is on.</param>
/// <param name="Missing">The number the app goes by as long as it has none; null when that is not known.</param>
public sealed record AppSwitch(string Name, string Key, string Value, uint Bits, uint On, uint? Missing)
{
    public RegistryLocation Location => new(Hive.CurrentUser, Key);

    public NumberPart Part => new(Bits, Missing);

    public bool IsOnIn(uint number) => (number & Bits) != 0;

    public uint Turned(uint number, bool isOn) => number & ~Bits | (isOn ? On : 0);
}
