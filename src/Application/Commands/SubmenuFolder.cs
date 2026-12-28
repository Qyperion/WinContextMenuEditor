using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Commands;

/// <summary>Where a submenu has its entries. Windows knows four ways to say it.</summary>
/// <param name="Location">The key that holds a key for each entry; for a list, the key of the submenu.</param>
/// <param name="IsList">True when the entries are only names of commands in the store of Windows, all in one value.</param>
/// <param name="IsOfModernMenu">True for the user's commands in the modern menu, which this app shows. Their order is a value of each:
/// a name ties a command to the same one in the classic menu, and must stay.</param>
internal sealed record SubmenuFolder(RegistryLocation Location, bool IsList, bool IsOfModernMenu = false)
{
    private const string Folder = "shell";
    private const char Divider = ';';
    private const int Step = 10;

    public const string SeparatorName = "|";

    public static readonly SubmenuFolder OfModernMenuItself = new(RegistryLocation.ModernCommands, IsList: false, IsOfModernMenu: true);

    /// <summary>True for everything in the modern menu: there the library of this app decides what is shown.</summary>
    private bool IsForLibrary => MenuKeys.IsAtOrIn(Location, RegistryLocation.ModernMenu);

    public static SubmenuFolder Of(IRegistry registry, RegistryLocation submenu)
    {
        if (submenu == RegistryLocation.ModernMenu)
            return OfModernMenuItself;

        var verb = MergedKey.Read(registry, submenu.Path);
        if (verb.Text(CommandValues.SubCommands) is { Length: > 0 })
            return new SubmenuFolder(verb.All(CommandValues.SubCommands).First().Key, IsList: true);

        if (verb.Text(CommandValues.SharedSubCommands) is { Length: > 0 } shared)
        {
            var ofUser = new RegistryLocation(Hive.CurrentUser, $@"{RegistryLocation.Classes}\{shared.Trim('\\')}\{Folder}");
            return new SubmenuFolder(HasEntries(ofUser) ? ofUser : ofUser.In(Hive.LocalMachine), IsList: false);
        }

        return new SubmenuFolder(submenu.Child(verb.HasSubKey(CommandValues.SharedSubCommands) ? $@"{CommandValues.SharedSubCommands}\{Folder}" : Folder), IsList: false);

        // The same key may be a class of files, of which the user has only turned something off.
        bool HasEntries(RegistryLocation folder) => registry.Read(folder) is { } content
            && !(content.SubKeys.All(name => UserMarks.AreAllAt(registry, folder.Child(name))) && registry.Read(folder.In(Hive.LocalMachine)) is not null);
    }

    /// <summary>The keys that a submenu and those inside of it have their entries in when these are not in the submenu itself. Others may have theirs there too.</summary>
    /// <returns>The paths, which are the same in either hive.</returns>
    public static IReadOnlySet<string> SharedBy(IRegistry registry, RegistryLocation submenu)
    {
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Look(submenu);
        return folders;

        void Look(RegistryLocation key)
        {
            if (!CommandReader.IsSubmenu(MergedKey.Read(registry, key.Path)) || FolderOf(key) is not { IsList: false, Location: var folder })
                return;

            // A submenu may lead to itself.
            if (!MenuKeys.IsAtOrIn(folder, key) && !folders.Add(folder.Path))
                return;

            foreach (var name in MergedKey.Read(registry, folder.Path).SubKeys.Distinct(StringComparer.OrdinalIgnoreCase))
                Look(folder.Child(name));
        }

        SubmenuFolder? FolderOf(RegistryLocation key)
        {
            try
            {
                return Of(registry, key);
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    /// <summary>The names of the entries in the order Windows shows them in.</summary>
    public IReadOnlyList<string> NamesIn(IRegistry registry) => IsList
        ? [.. (registry.Read(Location)?.Values.GetValueOrDefault(CommandValues.SubCommands)?.Text ?? "")
            .Split(Divider, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)]
        : [.. (registry.Read(Location)?.SubKeys ?? []).OrderBy(name => IsOfModernMenu ? NumberOf(registry, name) ?? int.MaxValue : 0).ThenBy(name => name, EntryNames.Order)];

    /// <summary>What keeps an entry out of the submenu. That of a list is a command of Windows, which every menu shares.</summary>
    public IReadOnlyList<DisableMark> MarksOf(IRegistry registry, string name)
    {
        var entry = MergedKey.Read(registry, IsList ? $@"{RegistryLocation.CommandStore}\{name}" : Location.Child(name).Path);
        return IsForLibrary
            ? [.. entry.All(CommandValues.TurnedOff).Select(stored => new DisableMark(DisableMarkKind.TurnedOff, stored.Key, stored.Name))]
            : VerbMarks.OfStoredCommand(entry);
    }

    /// <summary>Turns an entry off or on.</summary>
    public void Switch(WriteList writes, string name, bool isOn)
    {
        var entry = Location.Child(name);
        if (IsForLibrary)
            writes.Set(entry, CommandValues.TurnedOff, isOn ? null : RegistryValue.OfText(""));
        else if (isOn)
            StoredCommand.TurnOn(writes, entry);
        else
            StoredCommand.TurnOff(writes, entry);
    }

    /// <summary>An entry that is about to be made in another menu, turned off there.</summary>
    /// <param name="isForLibrary">True in the modern menu.</param>
    public static RegistryTree TurnedOff(RegistryTree entry, bool isForLibrary) =>
        isForLibrary ? entry with { Values = [.. entry.Values, new NamedValue(CommandValues.TurnedOff, RegistryValue.OfText(""))] } : StoredCommand.TurnedOff(entry);

    /// <summary>What a command of the modern menu is ordered by.</summary>
    public int? NumberOf(IRegistry registry, string name) => MergedKey.Read(registry, Location.Child(name).Path).Number(CommandValues.Order);

    /// <summary>The number that puts a new command behind all others.</summary>
    public int NextNumber(IRegistry registry) => (NamesIn(registry).Max(name => NumberOf(registry, name)) ?? 0) + Step;

    /// <summary>Gives the commands the numbers that put them into the order, and changes no more of them than it takes.</summary>
    /// <param name="moved">The only one that may be out of place.</param>
    public void Arrange(WriteList writes, IReadOnlyList<string> wanted, int moved)
    {
        var numbers = wanted.Select(name => NumberOf(writes.Registry, name)).ToList();
        var (low, high) = (moved == 0 ? 0 : numbers[moved - 1], moved == wanted.Count - 1 ? int.MaxValue : numbers[moved + 1]);
        var between = high is int.MaxValue ? low + Step : (low + high) / 2;
        if (between > low && between < high)
        {
            Set(moved, between.Value);
            return;
        }

        for (var index = 0; index < wanted.Count; index++)
            Set(index, (index + 1) * Step);

        void Set(int index, int number) => writes.Set(Location.Child(wanted[index]), CommandValues.Order, RegistryValue.OfNumber(number));
    }

    public static RegistryValue ListOf(IEnumerable<string> names) => RegistryValue.OfText(string.Join(Divider, names));
}
