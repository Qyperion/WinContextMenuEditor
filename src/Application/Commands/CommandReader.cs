using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Commands;

/// <summary>A command as it is registered now, for the user to change.</summary>
/// <param name="Settings">What the first of the keys holds, and what only the modern menu knows of from the key for that.</param>
/// <param name="Places">Everything it is shown for, in either menu.</param>
/// <param name="IsRunByCode">True when a class does the work, and there is no program to name.</param>
/// <param name="IsNamedByCode">True when that class also gives the text of the menu.</param>
/// <param name="Condition">See <see cref="ShellVerb.Condition"/>.</param>
public sealed record CommandDetails(
    IReadOnlyList<CommandKey> Keys, CommandSettings Settings, IReadOnlyList<MenuPlace> Places, bool IsSubmenu, bool IsRunByCode, bool IsNamedByCode, string? Condition)
{
    public CommandMenus Menus => CommandKey.MenusOf(Keys);

    /// <summary>True for the submenu that holds the user's commands when the modern menu has more than one to show.</summary>
    public bool IsModernMenuItself => Keys[0].Location == RegistryLocation.ModernMenu;
}

public enum SubmenuEntryKind
{
    Command,
    Submenu,
    Separator,
}

/// <param name="Name">As the menu shows it; empty for a separator.</param>
/// <param name="KeyName">The name of its key, or of the command in the store of Windows.</param>
/// <param name="Command">The command line; null when there is none.</param>
/// <param name="IsOn">False when something keeps it out of the submenu.</param>
public sealed record SubmenuEntry(SubmenuEntryKind Kind, string Name, string KeyName, IconSource? Icon, string? Command, bool IsOn = true);

/// <param name="IsList">True when it can hold only separators and commands of Windows, by their names.</param>
/// <param name="CanBeArranged">False when the entries have names that must stay, so their order must as well.</param>
public sealed record Submenu(IReadOnlyList<SubmenuEntry> Entries, bool IsList, bool CanBeArranged);

/// <summary>A command of Windows itself that a submenu can have.</summary>
public sealed record StoreCommand(string Name, string Title, string? Description, IconSource? Icon);

/// <summary>Reads what the catalog does not: the settings of a command, and what is in a submenu.</summary>
/// <remarks>Each method fails with an <see cref="UnauthorizedAccessException"/> when a key it needs may not be read.</remarks>
public sealed class CommandReader(IRegistry registry, ITextResources texts, IFiles files)
{
    /// <summary>Windows shows no more than this in one submenu. Those in the submenus inside of it count, separators and what is turned
    /// off do not.</summary>
    public const int MostEntries = 16;

    private readonly ItemTexts _texts = new(texts);

    /// <returns>Null when the command is gone.</returns>
    public CommandDetails? Read(IReadOnlyList<CommandKey> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);

        if (keys is not [var first, ..])
            return null;

        var verb = MergedKey.Read(registry, first.Location.Path);
        if (!verb.Exists)
            return null;

        var command = verb.Child(CommandValues.Command);
        var isNamedByCode = verb.Has(VerbMarks.Handler);
        var settings = CommandValues.Read(verb, _texts, files);
        var modern = keys.FirstOrDefault(key => key.IsModern) is { } own ? MergedKey.Read(registry, own.Location.Path) : null;
        if (modern is not null && first.Place is not null)
        {
            var other = CommandValues.Read(modern, _texts, files);
            settings = settings with
            {
                Icon = other.Icon.Length > 0 ? other.Icon : settings.Icon,
                IconInClassic = other.Icon.Length > 0 && settings.Icon != other.Icon ? settings.Icon : "",
                Modern = other.Modern,
                Files = other.Files,
                SelectionLimit = other.SelectionLimit,
                // Once the user could say it only of the classic menu. Until the modern one goes by it too, it is still to be said.
                IsOnlyInExplorer = settings.IsOnlyInExplorer && other.IsOnlyInExplorer,
                // Once only the modern menu knew of the window, and the classic one says nothing of it still.
                Line = settings.Line.Window is CommandWindow.Usual ? settings.Line with { Window = other.Line.Window } : settings.Line,
            };
        }

        return new CommandDetails(
            keys,
            first.Location == RegistryLocation.ModernMenu && verb.Text("MUIVerb") is null ? settings with { Name = OwnPackage.Name } : settings,
            [.. keys.Select(key => key.Place).OfType<MenuPlace>().Union(modern is null ? [] : CommandValues.PlacesOf(modern))],
            IsSubmenu(verb) || first.Location == RegistryLocation.ModernMenu,
            isNamedByCode || command.Has("DelegateExecute") || verb.HasSubKey("DropTarget"),
            isNamedByCode,
            // The one this app wrote is a setting.
            FileFilter.OfCondition(verb.Text(CommandValues.Condition)) is null ? verb.Text(CommandValues.Condition) : null);
    }

    /// <summary>What Windows calls files of the extension, by the class registered for it.</summary>
    /// <returns>Null when they have no name of their own.</returns>
    public string? TypeNameOf(string extension) =>
        MergedKey.Read(registry, $@"{RegistryLocation.Classes}\{extension}").Text("") is { Length: > 0 } itsClass ? new NewFileReader(registry, _texts, new FileOwners(files)).NameOf(itsClass) : null;

    /// <param name="stored">As in <see cref="CommandSettings.Icon"/>.</param>
    /// <param name="onDark">As in <see cref="ModernSettings.IconOnDark"/>.</param>
    /// <returns>Null when there is no such file.</returns>
    public IconSource? FindIcon(string stored, string onDark = "") => new FileOwners(files).IconFrom(stored, onDark);

    /// <param name="command">The name of a command in the store of Windows.</param>
    public IconSource? FindStoreIcon(string command) =>
        FindIcon(MergedKey.Read(registry, $@"{RegistryLocation.CommandStore}\{command}").Text("Icon") ?? "");

    /// <returns>Null when the submenu is gone.</returns>
    public Submenu? ReadSubmenu(CommandKey submenu)
    {
        ArgumentNullException.ThrowIfNull(submenu);

        if (registry.Read(submenu.Location) is null)
            return null;

        var folder = SubmenuFolder.Of(registry, submenu.Location);
        var names = folder.NamesIn(registry);
        var owners = new FileOwners(files);
        return new Submenu(
            [.. names.Select(name => folder.IsList && name == SubmenuFolder.SeparatorName
                ? new SubmenuEntry(SubmenuEntryKind.Separator, "", name, Icon: null, Command: null)
                : EntryOf(folder, name, owners))],
            folder.IsList,
            folder.IsList || EntryNames.CanArrange(names));
    }

    /// <summary>What a submenu, or the one at the top that it is in, is shown for in either menu.</summary>
    public IReadOnlyList<MenuPlace> PlacesOf(IReadOnlyList<CommandKey> submenu)
    {
        ArgumentNullException.ThrowIfNull(submenu);

        return [.. submenu.SelectMany(key => key.Place is { } place ? [place] : CommandValues.PlacesOf(MergedKey.Read(registry, TopOf(key.Location).Path))).Distinct()];

        static RegistryLocation TopOf(RegistryLocation key) => key.Parent is { } parent && parent != RegistryLocation.ModernCommands ? TopOf(parent) : key;
    }

    /// <summary>The key of an entry in each of the keys of a submenu that has it.</summary>
    public IReadOnlyList<CommandKey> KeysOf(IReadOnlyList<CommandKey> submenu, SubmenuEntry entry)
    {
        ArgumentNullException.ThrowIfNull(submenu);
        ArgumentNullException.ThrowIfNull(entry);

        return
        [
            .. submenu.Select(key => (key.Place, Folder: SubmenuFolder.Of(registry, key.Location)))
                .Where(found => !found.Folder.IsList)
                .Select(found => new CommandKey(found.Place, found.Folder.Location.Child(entry.KeyName)))
                .Where(key => registry.Read(key.Location) is not null)
                .DistinctBy(key => key.Location),
        ];
    }

    /// <summary>What counts against <see cref="MostEntries"/>.</summary>
    /// <param name="submenu">The one at the top, since those inside of it have no room of their own.</param>
    public int CountEntries(CommandKey submenu)
    {
        ArgumentNullException.ThrowIfNull(submenu);

        return CountIn(submenu.Location, counted: []);
    }

    /// <summary>The commands Windows has a text for. The others are parts of its windows and mean nothing in a menu.</summary>
    public IReadOnlyList<StoreCommand> StoreCommands()
    {
        var store = new RegistryLocation(Hive.LocalMachine, RegistryLocation.CommandStore);
        var owners = new FileOwners(files);
        return
        [
            .. (registry.Read(store)?.SubKeys ?? []).Select(StoreCommand).OfType<StoreCommand>()
                .OrderBy(command => command.Title, StringComparer.CurrentCultureIgnoreCase),
        ];

        StoreCommand? StoreCommand(string name)
        {
            var key = MergedKey.Read(registry, store.Child(name).Path);
            return VerbMarks.OfStoredCommand(key).Count == 0 && _texts.Shown(key.Text("MUIVerb")) is { } title
                ? new StoreCommand(name, title, _texts.Shown(key.Text("Description")), owners.IconFrom(key.Text("Icon")))
                : null;
        }
    }

    internal static bool IsSubmenu(MergedKey verb) =>
        verb.Has(CommandValues.SubCommands) || verb.Has(CommandValues.SharedSubCommands) || verb.HasSubKey(CommandValues.SharedSubCommands);

    private SubmenuEntry EntryOf(SubmenuFolder folder, string name, FileOwners owners)
    {
        var key = MergedKey.Read(registry, (folder.IsList ? new RegistryLocation(Hive.LocalMachine, RegistryLocation.CommandStore) : folder.Location).Child(name).Path);
        if (((key.Number("CommandFlags") ?? 0) & VerbMarks.Separator) != 0)
            return new SubmenuEntry(SubmenuEntryKind.Separator, "", name, Icon: null, Command: null);

        var command = key.Child(CommandValues.Command).Text("") is { Length: > 0 } line ? line : null;
        var isSubmenu = IsSubmenu(key);
        return new SubmenuEntry(
            isSubmenu ? SubmenuEntryKind.Submenu : SubmenuEntryKind.Command,
            _texts.Shown(key.Text("MUIVerb")) ?? _texts.Shown(key.Text("")) ?? _texts.OfSystemVerb(name) ?? name,
            name,
            owners.IconFrom(key.Text("Icon"), key.Text(CommandValues.IconOnDark)) ?? (isSubmenu || command is null ? null : owners.OfCommand(command)?.Icon),
            command is null ? null : CommandLine.AsWritten(command),
            IsOn: folder.MarksOf(registry, name).Count == 0);
    }

    /// <param name="counted">A submenu may lead to itself.</param>
    private int CountIn(RegistryLocation submenu, HashSet<RegistryLocation> counted)
    {
        var folder = SubmenuFolder.Of(registry, submenu);
        if (!counted.Add(folder.Location))
            return 0;

        var names = folder.NamesIn(registry).Where(name => folder.MarksOf(registry, name).Count == 0).ToList();
        if (folder.IsList)
            return names.Count(name => name != SubmenuFolder.SeparatorName);

        return names.Select(folder.Location.Child).Sum(entry =>
        {
            var key = MergedKey.Read(registry, entry.Path);
            return ((key.Number("CommandFlags") ?? 0) & VerbMarks.Separator) != 0 ? 0 : 1 + (IsSubmenu(key) ? CountIn(entry, counted) : 0);
        });
    }
}
