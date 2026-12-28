using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.ModernMenu;

/// <summary>Puts together what the modern menu shows of the user's commands. It is called while a menu is being opened, so it reads
/// nothing but the registry.</summary>
public static class ModernEntries
{
    private const int MostOfFifteen = 15;

    /// <summary>Between the name of a submenu and that of its entry, where the entry stands without the submenu.</summary>
    private const string Within = " › ";

    /// <summary>A submenu may lead to itself, if somebody wrote it so.</summary>
    private const int DeepestSubmenu = 8;

    private const string DefaultIcon = @"%SystemRoot%\System32\imageres.dll,-114";

    /// <returns>The single command, or a submenu with all that fit; null when there is nothing to show.</returns>
    public static ModernEntry? For(IRegistry registry, Selection selection)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(selection);

        var names = selection.Items.Select(item => Path.GetFileName(item.Path)).ToList();
        var entries = SubmenuFolder.OfModernMenuItself.NamesIn(registry).Select(EntryOf).OfType<ModernEntry>().ToList();
        if (entries is [] or [_])
            return entries.FirstOrDefault();

        // Windows opens a submenu within this one, but shows nothing in it. So the entries of all submenus come up here.
        var own = MergedKey.Read(registry, RegistryLocation.ModernMenu.Path);
        return new ModernEntry(
            own.Text("MUIVerb") is { Length: > 0 } title ? title : OwnPackage.Name,
            own.Text("Icon") is { Length: > 0 } icon ? icon : DefaultIcon,
            own.Text("Icon") is { Length: > 0 } ? CommandValues.Read(own).Modern.IconOnDark : "",
            Settings: null,
            [.. entries.SelectMany(entry => entry.Entries.Count == 0 ? [entry] : entry.Entries.Select(inner => inner with { Title = entry.Title + Within + inner.Title }))]);

        ModernEntry? EntryOf(string name)
        {
            var key = MergedKey.Read(registry, RegistryLocation.ModernCommands.Child(name).Path);
            var settings = CommandValues.Read(key);
            return !key.Has(CommandValues.TurnedOff) && Fits(settings, CommandValues.PlacesOf(key), selection, names)
                ? Read(registry, RegistryLocation.ModernCommands.Child(name), key, settings, IsForEntry)
                : null;
        }

        // How many may be selected is for the submenu to say, but for a command that takes no more than one.
        bool IsForEntry(CommandSettings settings) => (settings.SelectionLimit is not SelectionLimit.One || selection.Count <= 1) && AreAccepted(settings, selection, names);
    }

    /// <summary>True when the command is there for the item, turned off or not.</summary>
    internal static bool IsFor(IRegistry registry, RegistryLocation command, SelectedItem item)
    {
        var key = MergedKey.Read(registry, command.Path);
        return Fits(CommandValues.Read(key), CommandValues.PlacesOf(key), new Selection([item], Count: 1), [Path.GetFileName(item.Path)]);
    }

    private static bool Fits(CommandSettings settings, IReadOnlyList<MenuPlace> places, Selection selection, List<string> names)
    {
        if (selection.Items.Count == 0
            || (settings.IsOnlyInExplorer && selection.IsOnDesktop)
            || (settings.SelectionLimit is SelectionLimit.One && selection.Count > 1)
            || (settings.SelectionLimit is SelectionLimit.Fifteen && selection.Count > MostOfFifteen))
        {
            return false;
        }

        return AreAccepted(settings, selection, names) && selection.Items.All(item => places.Contains(item.Place)
            // The desktop is the space of a folder too.
            || (item.Place == MenuPlace.DesktopBackground && places.Contains(MenuPlace.DirectoryBackground)));
    }

    /// <summary>The filter is for files: folders and drives are not held against it.</summary>
    private static bool AreAccepted(CommandSettings settings, Selection selection, List<string> names)
    {
        var accepts = settings.Files.ToTest();
        return selection.Items.Zip(names).All(item => item.First.Place != MenuPlace.AllFiles || accepts(item.Second));
    }

    /// <param name="isFor">Tells whether an entry of a submenu is for what was clicked.</param>
    /// <returns>Null for what this menu cannot show: a separator, a command that a class of Windows runs, a submenu without any
    /// other.</returns>
    private static ModernEntry? Read(IRegistry registry, RegistryLocation location, MergedKey key, CommandSettings settings, Func<CommandSettings, bool> isFor)
    {
        if (!CommandReader.IsSubmenu(key))
            return settings.Line.Program.Length == 0 ? null : new ModernEntry(settings.Name, settings.Icon, settings.Modern.IconOnDark, settings, []);

        var entries = EntriesOf(location, within: "", depth: 0).ToList();
        return entries.Count == 0 ? null : new ModernEntry(settings.Name, settings.Icon, settings.Modern.IconOnDark, Settings: null, entries);

        IEnumerable<ModernEntry> EntriesOf(RegistryLocation submenu, string within, int depth)
        {
            var folder = SubmenuFolder.Of(registry, submenu);
            foreach (var name in folder.IsList || depth > DeepestSubmenu ? [] : folder.NamesIn(registry))
            {
                var inner = MergedKey.Read(registry, folder.Location.Child(name).Path);
                var command = CommandValues.Read(inner);
                if (inner.Has(CommandValues.TurnedOff) || !isFor(command))
                    continue;

                if (CommandReader.IsSubmenu(inner))
                {
                    foreach (var entry in EntriesOf(folder.Location.Child(name), within + command.Name + Within, depth + 1))
                        yield return entry;
                }
                else if (command.Line.Program.Length > 0)
                {
                    yield return new ModernEntry(within + command.Name, command.Icon, command.Modern.IconOnDark, command, []);
                }
            }
        }
    }
}
