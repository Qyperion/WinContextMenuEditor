using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Commands;

/// <summary>A place for a new entry in a submenu.</summary>
/// <param name="Keys">Those of the submenu.</param>
internal sealed record SubmenuPlace(IReadOnlyList<CommandKey> Keys, int Index);

/// <summary>Opens the pages where commands are made and changed. They lie over the page the user came from, and lead back to it.</summary>
internal interface ICommandPages
{
    /// <param name="submenu">Where the new one goes; null for the menu itself.</param>
    /// <param name="place">What it is shown for unless the user chooses something else.</param>
    void OpenNew(bool isSubmenu, SubmenuPlace? submenu = null, MenuPlace? place = null);

    /// <param name="item">The item whose settings they are, if the user came from one.</param>
    Task OpenSettingsAsync(IReadOnlyList<CommandKey> keys, bool isInSubmenu, MenuItem? item = null);

    void OpenSubmenu(IReadOnlyList<CommandKey> keys, string name);

    /// <summary>The user's commands in the order the modern menu has them in.</summary>
    void OpenModernMenu();

    /// <param name="submenu">See <see cref="OpenNew"/>.</param>
    void OpenReadyMade(SubmenuPlace? submenu = null);

    /// <summary>Lets the user choose a file with commands, and shows what is in it.</summary>
    Task OpenFileAsync();

    /// <summary>Lets the user choose a file and writes commands of theirs to it.</summary>
    /// <returns>False when that was not done.</returns>
    Task<bool> SaveAsync(IReadOnlyList<MenuItem> commands);

    /// <summary>Lets the user choose a command of another app in the classic menu, and opens the form with a copy of it for the modern one.</summary>
    Task OpenClassicAsync();

    /// <summary>What can be changed of an item, or made of it; nothing for one whose settings are not in a key.</summary>
    IEnumerable<ItemAction> For(MenuItem item);

    /// <summary>Why a command of another app cannot be brought into the modern menu.</summary>
    /// <returns>Null when it can, and for what nobody would expect it of.</returns>
    string? WhyNotModern(MenuItem item);
}
