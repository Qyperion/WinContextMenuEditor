using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.FileMenus;

/// <summary>What the user sets of an item that is a shortcut.</summary>
/// <param name="Name">What the menu shows.</param>
/// <param name="Icon">A file, with the number of the icon in it after a comma; empty for that of the target.</param>
public sealed record ShortcutSettings(string Name, string File, string Arguments, string Icon)
{
    // The types that Windows has a command "runas" for. Of any other it takes the usual one, whatever the shortcut asks for.
    private static readonly HashSet<string> StartedAsAdministrator = new(StringComparer.OrdinalIgnoreCase) { ".exe", ".bat", ".cmd", ".msc", ".cpl" };

    /// <summary>True to have Windows ask for the rights of an administrator. It counts only where <see cref="CanStartAsAdministrator"/>.</summary>
    public bool AsAdministrator { get; init; }

    /// <summary>False for a document, a folder or an app of the Store.</summary>
    public static bool CanStartAsAdministrator(string file) => StartedAsAdministrator.Contains(Path.GetExtension(file));

    /// <summary>The same for "Send to", where names of files come with it. Of those Windows gives to a batch file in this way cmd runs a part as a command, such as
    /// "A.txt" of "Q&amp;A.txt".</summary>
    /// <param name="item">The one to change, which keeps what it has; null for a new one.</param>
    public static bool CanSendAsAdministrator(string file, FileItem? item) =>
        CanStartAsAdministrator(file) && (!CommandPrompt.IsBatch(file) || (item is { AsAdministrator: true } && string.Equals(item.Target, file, StringComparison.OrdinalIgnoreCase)));

    /// <summary>True for a batch file, however it is started: Windows puts no path between quotation marks that has no space in it, and cmd runs a part of one with
    /// an ampersand.</summary>
    public static bool RunsPartsOfNames(string file) => CommandPrompt.IsBatch(file);

    public static ShortcutSettings Of(FileItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new ShortcutSettings(item.Name, item.Target, item.Arguments, item.StoredIcon) { AsAdministrator = item.AsAdministrator };
    }

    internal ShortcutTarget Target => new(File, Arguments, Icon) { AsAdministrator = AsAdministrator && CanStartAsAdministrator(File) };
}

/// <summary>Turns what the user makes of "Send to" into writes of files.</summary>
/// <remarks>Each method fails as those of <see cref="ChangePlanner"/> do.</remarks>
public sealed class SendToPlanner(IRegistry registry, IMenuFiles files, IShortcuts shortcuts)
{
    private const string Shortcut = ".lnk";

    // The files that are no shortcuts are found by their extensions: Windows names them in the language of the user.
    private static readonly DefaultFile Documents = new(new MenuFile(MenuFolder.SendTo, "Documents.mydocs"), new FileContent([], FileAttributes.Archive));

    public ChangePlan Add(ShortcutSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var writes = new WriteList(registry, files);
        var file = FreeFile(writes, FileNameFor(settings.Name), Shortcut, old: null);
        writes.Set(file, new FileContent(shortcuts.Write(TargetOf(settings, item: null), old: null, isForWinX: false), FileAttributes.Archive));
        SetName(writes, file, settings.Name);
        return Plan(ChangeKind.Add, settings.Name, writes);
    }

    /// <param name="after">Only what differs from the item is written.</param>
    public ChangePlan Edit(SendToItem item, ShortcutSettings after)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(after);

        var writes = new WriteList(registry, files);
        var (before, file) = (ShortcutSettings.Of(item), item.File);
        if (TargetOf(after, item) is var target && target != before.Target && item.IsShortcutToFile && files.Read(file) is { } content)
            writes.Set(file, content with { Bytes = shortcuts.Write(target, content.Bytes, isForWinX: false) });

        if (after.Name != before.Name)
        {
            var renamed = FreeFile(writes, FileNameFor(after.Name), Path.GetExtension(file.Name), file);
            writes.Rename(file, renamed.Name);
            SetName(writes, renamed, after.Name);
        }

        return Plan(ChangeKind.Edit, after.Name, writes);
    }

    /// <summary>Puts back what Windows gives a new user and is gone or turned off. What is there otherwise stays.</summary>
    public ChangePlan BringBackDefaults()
    {
        var writes = new WriteList(registry, files);
        var there = files.FilesIn(MenuFolder.SendTo);
        var defaults = files.DefaultsOf(MenuFolder.SendTo);
        foreach (var (file, content) in defaults.Append(Documents).Where(entry => FileItemReader.IsItem(entry.File.Name)))
        {
            var same = there.Where(name => string.Equals(Path.GetExtension(name), Path.GetExtension(file.Name), StringComparison.OrdinalIgnoreCase)).ToList();
            if (same.Count == 0)
                writes.Set(file, content);
            else
                same.ForEach(name => Show(writes, new MenuFile(MenuFolder.SendTo, name)));
        }

        if (defaults.FirstOrDefault(entry => !FileItemReader.IsItem(entry.File.Name)) is { } names)
            AddNames(writes, names);
        return Plan(ChangeKind.BringBackSendTo, "", writes);
    }

    internal static void TurnOff(WriteList writes, SendToItem item)
    {
        if (writes.Files.Read(item.File) is { } content)
            writes.Set(item.File, content with { Attributes = content.Attributes | FileAttributes.Hidden });
    }

    internal static void Show(WriteList writes, MenuFile file)
    {
        if (writes.Files.Read(file) is { } content)
            writes.Set(file, content with { Attributes = content.Attributes & ~FileAttributes.Hidden });
    }

    /// <summary>A name as that of a file, where some of its letters may not be.</summary>
    internal static string FileNameFor(string name) =>
        string.Join('_', name.Trim().Split(Path.GetInvalidFileNameChars())).TrimEnd('.', ' ') is { Length: > 0 } valid ? valid[..Math.Min(valid.Length, 80)].TrimEnd('.', ' ') : "_";

    internal static ChangePlan Plan(ChangeKind kind, string subject, WriteList writes) => new(kind, subject, Items: [], writes.Writes, AlsoAffected: []);

    private static ShortcutTarget TargetOf(ShortcutSettings settings, FileItem? item) =>
        settings.Target is var target && ShortcutSettings.CanSendAsAdministrator(settings.File, item) ? target : target with { AsAdministrator = false };

    private static MenuFile FreeFile(WriteList writes, string name, string extension, MenuFile? old)
    {
        var there = writes.Files.FilesIn(MenuFolder.SendTo).Where(file => !string.Equals(file, old?.Name, StringComparison.OrdinalIgnoreCase)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var free = $"{name}{extension}";
        for (var number = 2; there.Contains(free); number++)
            free = $"{name} ({number}){extension}";
        return new MenuFile(MenuFolder.SendTo, free);
    }

    /// <summary>The menu shows the name of the file. Another one is only written down where that could not be the same, or where an old one
    /// would come in its place.</summary>
    private static void SetName(WriteList writes, MenuFile file, string name)
    {
        var names = FileNames.Read(writes.Files.Read(file.Beside(MenuFile.Names)));
        var isSame = Path.GetFileNameWithoutExtension(file.Name) == name;
        if (isSame && names.Of(file.Name) is null)
            return;

        names.Set(file.Name, isSame ? null : name);
        writes.Set(file.Beside(MenuFile.Names), names.ToContent());
    }

    private static void AddNames(WriteList writes, DefaultFile defaults)
    {
        var names = FileNames.Read(writes.Files.Read(defaults.File));
        var ofWindows = FileNames.Read(defaults.Content);
        var isChanged = false;
        foreach (var file in writes.Files.FilesIn(MenuFolder.SendTo))
        {
            if (names.Of(file) is not null || ofWindows.Of(file) is not { } name)
                continue;

            names.Set(file, name);
            isChanged = true;
        }

        if (isChanged)
            writes.Set(defaults.File, names.ToContent());
    }
}
