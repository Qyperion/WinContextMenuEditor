using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.FileMenus;

/// <summary>The shortcuts Windows itself has under Win+X, by which its items are told from those of the user. Somebody may add one of the
/// same tools once more, with other rights or under another name, and then it is theirs.</summary>
internal sealed class WindowsShortcuts
{
    private readonly HashSet<(string Label, string Target, string Arguments, bool AsAdministrator)> _known;

    private WindowsShortcuts(IEnumerable<(MenuFile File, Shortcut Shortcut)> shortcuts) => _known = [.. shortcuts.Select(entry => KeyOf(entry.File, entry.Shortcut))];

    public static WindowsShortcuts Read(IMenuFiles files, IShortcuts shortcuts) =>
        new(files.DefaultsOf(MenuFolder.WinX).SelectMany(entry => shortcuts.Read(entry.Content.Bytes) is { } shortcut ? new[] { (entry.File, shortcut) } : []));

    /// <summary>True wherever in the menu the shortcut is, and also when it is turned off.</summary>
    public bool Contains(MenuFile file, Shortcut shortcut) => _known.Contains(KeyOf(file, shortcut));

    private static (string, string, string, bool) KeyOf(MenuFile file, Shortcut shortcut) =>
        (FileItemReader.LabelOf(FileItemReader.ActivePathOf(file.Path)).ToUpperInvariant(), shortcut.Target.ToUpperInvariant(), shortcut.Arguments, shortcut.AsAdministrator);
}
