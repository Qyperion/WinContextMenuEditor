using WinContextMenuEditor.Application.Commands;

namespace WinContextMenuEditor.Application.ModernMenu;

/// <summary>A line of the modern menu.</summary>
/// <param name="Title">With the ampersands of a menu.</param>
/// <param name="Settings">What it starts; null for the submenu that holds the others.</param>
/// <param name="Entries">Empty for a command.</param>
public sealed record ModernEntry(string Title, string Icon, string IconOnDark, CommandSettings? Settings, IReadOnlyList<ModernEntry> Entries)
{
    /// <returns>Null when there is none.</returns>
    public string? IconFor(bool isDark)
    {
        var icon = isDark && IconOnDark.Length > 0 ? IconOnDark : Icon;
        return icon.Length > 0 ? CommandTokens.Expand(icon) : null;
    }
}
