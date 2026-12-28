using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.FileMenus;

/// <summary>Reads "Send to" and the menu under Win+X from the folders of the user.</summary>
internal sealed class FileItemReader(IRegistry registry, IMenuFiles files, IShortcuts shortcuts, ItemTexts texts, FileOwners owners)
{
    /// <summary>The groups as the menu has them, from its top. Windows puts them, and what is in them, from the bottom up.</summary>
    public static IEnumerable<string> GroupsFromTop(IMenuFiles files) => files.GroupsIn(MenuFolder.WinX).OrderDescending(StringComparer.OrdinalIgnoreCase);

    /// <param name="gaps">Takes the folders that could not be read.</param>
    public IEnumerable<SendToItem> SendTo(ICollection<ReadProblem> gaps)
    {
        try
        {
            var names = NamesIn(MenuFolder.SendTo, group: null);
            return [.. files.FilesIn(MenuFolder.SendTo).Where(IsItem).Select(name => SendToItemOf(new MenuFile(MenuFolder.SendTo, name), names)).OfType<SendToItem>()];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            gaps.Add(new ReadProblem(ReadProblemKind.FolderUnreadable, $"{MenuFolder.SendTo}: {exception.Message}"));
            return [];
        }
    }

    /// <inheritdoc cref="SendTo"/>
    public IEnumerable<WinXItem> WinX(ICollection<ReadProblem> gaps)
    {
        try
        {
            var ofWindows = WindowsShortcuts.Read(files, shortcuts);
            List<WinXItem> items =
            [
                .. from @group in GroupsFromTop(files)
                   let names = NamesIn(MenuFolder.WinX, @group)
                   from item in files.FilesIn(MenuFolder.WinX, @group).Where(IsShortcut).Select(name => WinXItemOf(new MenuFile(MenuFolder.WinX, $@"{@group}\{name}"), names, ofWindows))
                       .OrderByDescending(item => item.ActivePath, StringComparer.OrdinalIgnoreCase)
                   select item,
            ];
            return [.. items.Select((item, index) => items.Take(index).Count(other => string.Equals(other.Label, item.Label, StringComparison.OrdinalIgnoreCase)) is > 0 and var before
                ? item with { Label = $"{item.Label} #{before + 1}" }
                : item)];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            gaps.Add(new ReadProblem(ReadProblemKind.FolderUnreadable, $"{MenuFolder.WinX}: {exception.Message}"));
            return [];
        }
    }

    internal static bool IsShortcut(string name) =>
        name.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || name.EndsWith($".lnk{WinXItem.Off}", StringComparison.OrdinalIgnoreCase);

    internal static bool IsItem(string name) => !string.Equals(name, MenuFile.Names, StringComparison.OrdinalIgnoreCase);

    /// <summary>The path of a shortcut under Win+X when it is turned on.</summary>
    internal static string ActivePathOf(string path) => path.EndsWith($".lnk{WinXItem.Off}", StringComparison.OrdinalIgnoreCase) ? path[..^WinXItem.Off.Length] : path;

    /// <summary>The name of an active shortcut under Win+X without the number, which only tells its place.</summary>
    internal static string LabelOf(string activePath) => WithoutNumber(Path.GetFileNameWithoutExtension(activePath));

    private FileNames NamesIn(MenuFolder folder, string? group) => FileNames.Read(files.Read(new MenuFile(folder, group is null ? MenuFile.Names : $@"{group}\{MenuFile.Names}")));

    /// <returns>Null for a file that is hidden for another reason than to be turned off.</returns>
    private SendToItem? SendToItemOf(MenuFile file, FileNames names)
    {
        FileContent? content;
        try
        {
            content = files.Read(file);
        }
        catch (IOException)
        {
            // A program that lies there itself is an item too, but the history could not hold it.
            return new SendToItem { File = file, Name = NameOf(file, names), Owner = OwnerApp.Unknown, Lock = ItemLock.TooLarge };
        }

        if (content is null || content.Attributes.HasFlag(FileAttributes.System))
            return null;

        var shortcut = shortcuts.Read(content.Bytes);
        var (owner, icon, problem) = Behind(shortcut);
        (OwnerApp Owner, IconSource? Icon)? ofType = shortcut is null ? TypeOf(Path.GetExtension(file.Name)) : null;
        return new SendToItem
        {
            File = file,
            Name = NameOf(file, names),
            Owner = ofType?.Owner ?? owner,
            Icon = ofType?.Icon ?? icon,
            Target = shortcut?.Target ?? "",
            Arguments = shortcut?.Arguments ?? "",
            StoredIcon = shortcut?.Icon ?? "",
            IsShortcutToFile = shortcut?.IsFile is true,
            AsAdministrator = StartsAsAdministrator(shortcut),
            IsFileAside = content.IsHidden,
            Problems = problem is null ? [] : [problem],
        };
    }

    private WinXItem WinXItemOf(MenuFile file, FileNames names, WindowsShortcuts ofWindows)
    {
        var isOff = file.Name.EndsWith(WinXItem.Off, StringComparison.OrdinalIgnoreCase);
        var active = isOff ? file with { Path = file.Path[..^WinXItem.Off.Length] } : file;
        var shortcut = files.Read(file) is { } content ? shortcuts.Read(content.Bytes) : null;
        var (owner, icon, problem) = Behind(shortcut);
        var label = LabelOf(active.Path);
        var isOfWindows = shortcut is not null && ofWindows.Contains(active, shortcut);
        return new WinXItem
        {
            File = file,
            Label = label,
            Name = names.Of(active.Name) is { } stored ? texts.Shown(stored) ?? stored : label,
            Owner = isOfWindows ? owner with { Name = OwnerApp.Windows } : owner,
            Icon = icon,
            Target = shortcut?.Target ?? "",
            Arguments = shortcut?.Arguments ?? "",
            StoredIcon = shortcut?.Icon ?? "",
            IsShortcutToFile = shortcut?.IsFile is true,
            IsOfWindows = isOfWindows,
            AsAdministrator = StartsAsAdministrator(shortcut),
            IsFileAside = isOff,
            Problems =
            [
                .. problem is null ? [] : new[] { problem },
                .. shortcut is not { IsForWinX: true } ? [new ReadProblem(ReadProblemKind.NotForWinX, active.Name)] : Array.Empty<ReadProblem>(),
            ],
        };
    }

    /// <summary>A document that asks for the rights is opened without them.</summary>
    private static bool StartsAsAdministrator(Shortcut? shortcut) => shortcut is { AsAdministrator: true } && (!shortcut.IsFile || ShortcutSettings.CanStartAsAdministrator(shortcut.Target));

    private (OwnerApp Owner, IconSource? Icon, ReadProblem? Problem) Behind(Shortcut? shortcut)
    {
        var ownIcon = owners.IconFrom(shortcut?.Icon);
        if (shortcut is not { IsFile: true })
            return (new OwnerApp(OwnerApp.Windows, Publisher: null, File: null), ownIcon, null);

        if (owners.IconOfFolder(shortcut.Target) is { } folder)
            return (OwnerApp.Unknown, ownIcon ?? folder, null);

        var file = owners.OfFile(shortcut.Target);
        // Only these have icons in them; for any other file Windows has registered one.
        var hasIcons = Path.GetExtension(shortcut.Target).ToUpperInvariant() is ".EXE" or ".DLL" or ".ICO";
        return (file.App, ownIcon ?? (hasIcons ? null : TypeOf(Path.GetExtension(shortcut.Target)).Icon) ?? file.Icon, file.Problem);
    }

    /// <summary>What Windows has registered for files such as <c>.DeskLink</c>, which do their work without a shortcut.</summary>
    private (OwnerApp Owner, IconSource? Icon) TypeOf(string extension)
    {
        var itsClass = MergedKey.Read(registry, $@"{RegistryLocation.Classes}\{extension}").Text("");
        if (string.IsNullOrEmpty(itsClass))
            return (OwnerApp.Unknown, null);

        var icon = owners.IconFrom(TextOf("DefaultIcon")) ?? (TextOf($@"shell\{DoubleClick.Open}\command") is { Length: > 0 } command ? owners.OfCommand(command)?.Icon : null);
        return (icon is null ? OwnerApp.Unknown : owners.OfFile(icon.File).App, icon);

        string? TextOf(string key) => MergedKey.Read(registry, $@"{RegistryLocation.Classes}\{itsClass}\{key}").Text("");
    }

    private string NameOf(MenuFile file, FileNames names) =>
        names.Of(file.Name) is { } stored ? texts.Shown(stored) ?? stored : Path.GetFileNameWithoutExtension(file.Name);

    private static string WithoutNumber(string name) =>
        name.IndexOf(WinXPlanner.AfterNumber, StringComparison.Ordinal) is > 0 and var end && char.IsAsciiDigit(name[0]) ? name[(end + WinXPlanner.AfterNumber.Length)..] : name;
}
