using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.UnitTests.TestSupport;

/// <summary>What a user does to commands, each by a name, with the menus it starts from.</summary>
internal static class CommandActions
{
    private const string Verb = @"HKLM\Software\Classes\*\shell\Tool";
    private const string Own = OwnCommand.KeyPrefix + "Tool.0123abcd";

    private const string Modern = @"HKCU\Software\WinContextMenuEditor\ModernMenu\shell\";

    private const string Off = " is off";

    private const string MadeByClasses = " made by classes";
    private const string ClassOfEntries = "{ABCDEF01-2222-3333-4444-666666666666}";

    private static readonly CommandKey[] ModernMenu = [new(Place: null, RegistryLocation.ModernMenu)];

    private static readonly RegistryValue Odd = new((RegistryValueType)0x20000, [1, 2, 3]);
    private static readonly CommandSettings Settings = new()
    {
        Name = "New &tool",
        Line = new CommandLine(@"C:\Нові програми\tool.exe", "--open \"%1\" 50%", AsAdministrator: true, CommandWindow.Hidden),
        Icon = @"%ProgramFiles%\tool.ico",
        Position = CommandPosition.Top,
        NeedsShift = true,
        IsNeverDefault = true,
        SelectionLimit = SelectionLimit.Together,
        Files = new FileFilter(FileFilterKind.Extensions, "jpg *.PNG"),
        Modern = new ModernSettings { IconOnDark = @"C:\dark.ico", WorkingFolder = @"%TEMP%\%W", ArgumentsForSeveral = "--all \"%V\"", Separator = ";", TakenFrom = "*\\shell\\One\nDrive\\shell\\One" },
    };

    public static void Prepare(string menu, FakeRegistry registry)
    {
        if (menu.Contains(MadeByClasses, StringComparison.Ordinal))
            PrepareWithClasses(menu, registry);
        else
            PrepareMenu(menu, registry);
    }

    private static void PrepareMenu(string menu, FakeRegistry registry)
    {
        registry.Add($@"HKLM\{RegistryLocation.CommandStore}\Windows.copy", ("MUIVerb", "Copy"), ("CanonicalName", "{…}"), ("Odd", Odd)).WithRights($@"HKLM\{RegistryLocation.CommandStore}\Windows.copy", "O:TI");
        switch (menu)
        {
            case "nothing":
                break;
            case "own command":
                AddCommand(registry, $@"HKCU\Software\Classes\*\shell\{Own}", "Tool");
                AddCommand(registry, $@"HKCU\Software\Classes\Directory\shell\{Own}", "Tool");
                break;
            case "command in both menus":
                AddCommand(registry, $@"HKCU\Software\Classes\*\shell\{Own}", "Tool");
                AddCommand(registry, $@"HKCU\Software\Classes\Directory\shell\{Own}", "Tool");
                registry.Add($"{Modern}{Own}", ("Order", 10), ("Places", "*|Directory"));
                AddCommand(registry, $"{Modern}{Own}", "Tool");
                AddOthersToModernMenu(registry);
                break;
            case "command in the modern menu":
                AddCommand(registry.Add($"{Modern}{Own}", ("Order", 20), ("Places", "*|Directory")), $"{Modern}{Own}", "Tool");
                break;
            case "commands in the modern menu":
                Prepare("command in the modern menu", registry);
                AddOthersToModernMenu(registry);
                break;
            case "submenu in both menus":
                AddSubmenu(registry, $@"HKCU\Software\Classes\*\shell\{Own}", "010.First", "020.Second", "030.Third");
                registry.Add($"{Modern}{Own}", ("Order", 10), ("Places", "*"));
                AddSubmenu(registry, $"{Modern}{Own}", "010.First", "020.Second", "030.Third");
                break;
            case "submenu":
                AddSubmenu(registry, Verb, "second", "First", "third");
                break;
            case "own submenu":
                AddSubmenu(registry, $@"HKCU\Software\Classes\*\shell\{Own}", "010.First", "020.Second", "030.Third");
                AddSubmenu(registry, $@"HKCU\Software\Classes\Directory\Background\shell\{Own}", "010.First", "020.Second", "030.Third");
                break;
            case "submenu with an administrator's command":
                AddSubmenu(registry, Verb, "First", "runas", "Third");
                break;
            case "submenu with an entry turned off":
                Prepare("submenu", registry);
                registry.Add($@"{Verb}\shell\First", ("HideBasedOnVelocityId", 0x639bc8)).Add(@"HKCU\Software\Classes\*\shell\Tool\shell\First", ("hidebasedonvelocityid", 0x639bc8));
                break;
            case "submenu in both menus with an entry turned off":
                Prepare("submenu in both menus", registry);
                registry.Add($@"{Modern}{Own}\shell\010.First", ("TurnedOff", "")).Add($@"HKCU\Software\Classes\*\shell\{Own}\shell\010.First", ("HideBasedOnVelocityId", 0x639bc8));
                break;
            case "submenu inside":
                registry.Add(Verb, ("MUIVerb", "Tools"), ("ExtendedSubCommandsKey", @"Tool.Menus\Main"));
                AddSubmenu(registry, @"HKLM\Software\Classes\Tool.Menus\Main", "First", "Second", "Third");
                break;
            case "list of Windows":
                registry.Add(Verb, ("MUIVerb", "Tools"), ("SubCommands", "Windows.copy;|;Windows.paste"));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(menu), menu, message: null);
        }
    }

    private static void PrepareWithClasses(string menu, FakeRegistry registry)
    {
        var submenu = menu[..menu.IndexOf(MadeByClasses, StringComparison.Ordinal)];
        var folder = submenu is "submenu inside" ? @"HKLM\Software\Classes\Tool.Menus\Main\shell" : $@"{Verb}\shell";
        Prepare(submenu, registry);
        registry.Add($@"{folder}\second", ("ExplorerCommandHandler", ClassOfEntries)).Add($@"{folder}\First", ("ExplorerCommandHandler", ClassOfEntries));
        if (menu.EndsWith("off", StringComparison.Ordinal))
            registry.Add($@"{folder}\First", ("ExplorerCommandHandler", $"-{ClassOfEntries}"), ("HideBasedOnVelocityId", 0x639bc8));
    }

    private static void AddCommand(FakeRegistry registry, string key, string name) =>
        registry.Add(key, ("MUIVerb", name), ("Odd", Odd), ("Extended", "")).Add($@"{key}\command", ("", "\"C:\\Tools\\tool.exe\" \"%1\""), ("Odd", 1)).Add($@"{key}\Inner", ("Path", "x"));

    private static void AddSubmenu(FakeRegistry registry, string key, params string[] entries)
    {
        registry.Add(key, ("MUIVerb", "Tools"), ("SubCommands", ""), ("Odd", Odd));
        foreach (var entry in entries)
            AddCommand(registry, $@"{key}\shell\{entry}", entry);
        registry.Add($@"{key}\shell\Line", ("CommandFlags", 8));
        registry.Add($@"{key}\shell\More", ("MUIVerb", "More"), ("SubCommands", ""));
        AddCommand(registry, $@"{key}\shell\More\shell\Deep", "Deep");
    }

    private static void AddOthersToModernMenu(FakeRegistry registry)
    {
        foreach (var (name, order) in new[] { ("Second", 11), ("Third", 12) })
        {
            registry.Add($"{Modern}{OwnCommand.KeyPrefix}{name}", ("Order", order), ("Places", "*"));
            AddCommand(registry, $"{Modern}{OwnCommand.KeyPrefix}{name}", name);
        }
    }

    public static ChangePlan PlanOf(string action, CommandPlanner planner, MenuItem item, FakeSystem system)
    {
        var keys = CommandKey.Of(item.Parts);
        var reader = new CommandReader(system.Registry, system, system);
        var before = reader.Read(keys)?.Settings ?? new CommandSettings();
        return action switch
        {
            "add command" => planner.Add(new CommandDraft(Settings), [MenuPlace.AllFiles, MenuPlace.Drive], Hive.CurrentUser, CommandPlanner.NewKeyName(new CommandDraft(Settings))),
            "add submenu" => planner.Add(
                new SubmenuDraft(Settings, [new CommandDraft(Settings), new SeparatorDraft(), new SubmenuDraft(Settings, [new CommandDraft(Settings)])]), [MenuPlace.AllFiles, MenuPlace.Drive], Hive.LocalMachine, OwnCommand.KeyPrefix + "New"),
            "add to both menus" => planner.Add(
                new CommandDraft(Settings), [MenuPlace.AllFiles, MenuPlace.ThisPC], Hive.CurrentUser, OwnCommand.KeyPrefix + "New", CommandMenus.Both),
            "add command to a type" => planner.Add(new CommandDraft(Settings), [new FileType(".txt").OwnPlace, new FileType("Directory.Image").OwnPlace], Hive.CurrentUser, OwnCommand.KeyPrefix + "New"),
            "add command to a type for all" => planner.Add(new CommandDraft(Settings with { IsNeverDefault = false }), [new FileType(".txt").OwnPlace], Hive.LocalMachine, OwnCommand.KeyPrefix + "New"),
            "take to a type" => planner.Edit(keys, before, before with { Name = "Renamed", IsNeverDefault = false }, [new FileType(".txt").OwnPlace]),
            "add submenu to the modern menu" => planner.Add(
                new SubmenuDraft(Settings, [new CommandDraft(Settings), new SeparatorDraft()]), [MenuPlace.DirectoryBackground], Hive.CurrentUser, OwnCommand.KeyPrefix + "New", CommandMenus.Modern),
            "take to the modern menu" => planner.Edit(keys, before, before, [MenuPlace.AllFiles], CommandMenus.Modern),
            "take to the classic menu" => planner.Edit(keys, before, before, [MenuPlace.AllFiles], CommandMenus.Classic),
            "take to both menus" => planner.Edit(keys, before, before with { Name = "Renamed" }, [MenuPlace.AllFiles, MenuPlace.Drive], CommandMenus.Both),
            "move in the modern menu" => planner.MoveEntry(ModernMenu, 0, 2, NameAt(ModernMenu, 0), "Second"),
            "move back in the modern menu" => planner.MoveEntry(ModernMenu, 2, 1, NameAt(ModernMenu, 2), "Tool"),
            "add ready-made" => planner.Add(ReadyMade.All.First(ready => ready.IsSubmenu).ToDraft(id => id), [MenuPlace.DirectoryBackground], Hive.CurrentUser, OwnCommand.KeyPrefix + "Tools"),
            "edit" => planner.Edit(keys, before, Settings),
            "change places" => planner.Edit(keys, before, before with { Name = "Renamed" }, [MenuPlace.Drive, MenuPlace.AllFiles]),
            "add entry" => planner.AddEntry(keys, new CommandDraft(Settings), 1),
            "add separator" => planner.AddEntry(keys, new SeparatorDraft(), 1),
            "add submenu inside" => planner.AddEntry(keys, new SubmenuDraft(Settings, []), 0),
            "add command of Windows" => planner.AddEntry(keys, new StoreCommandDraft("Windows.copy", "Copy"), int.MaxValue),
            "move entry" => planner.MoveEntry(keys, 0, 2, NameAt(keys, 0), "First"),
            "move separator" => planner.MoveEntry(keys, 1, 0, NameAt(keys, 1), ""),
            "edit entry" => EditEntry(planner, reader, keys),
            "delete entry" => planner.DeleteEntry(keys, 0, NameAt(keys, 0), "First"),
            "delete separator" => planner.DeleteEntry(keys, 1, NameAt(keys, 1), ""),
            "delete submenu inside" => planner.DeleteEntry(keys, 2, NameAt(keys, 2), "More"),
            "turn entry off" => planner.SwitchEntry(keys, 0, NameAt(keys, 0), "First", isOn: false),
            "turn entry on" => planner.SwitchEntry(keys, 0, NameAt(keys, 0), "First", isOn: true),
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, message: null),
        };

        string NameAt(IReadOnlyList<CommandKey> submenu, int index) => reader.ReadSubmenu(submenu[0])!.Entries[index].KeyName;
    }

    /// <returns>What <see cref="Describe"/> gives after the action; null for an action the catalog tells enough of.</returns>
    public static string? ExpectedAfter(string action, FakeSystem system)
    {
        var before = Describe(system);
        string[] places = before.Split('\n');
        return action switch
        {
            "add command" => "*: New tool\nDrive: New tool",
            "add submenu" => "*: New tool(New tool, -, New tool(New tool))\nDrive: New tool(New tool, -, New tool(New tool))",
            "add to both menus" => "Modern *: New tool\n*: New tool\nCLSID\\{20D04FE0-3AEA-1069-A2D8-08002B30309D}: New tool",
            "add command to a type" => "SystemFileAssociations\\.txt: New tool\nSystemFileAssociations\\Directory.Image: New tool",
            "add command to a type for all" => @"SystemFileAssociations\.txt: New tool",
            "take to a type" => @"SystemFileAssociations\.txt: Renamed",
            "add submenu to the modern menu" => @"Modern Directory\Background: New tool(New tool, -)",
            "take to the modern menu" => $"Modern *: {NameIn(places[0])}",
            "take to the classic menu" => string.Join('\n', places.Where(place => place.StartsWith("Modern", StringComparison.Ordinal)).Skip(1).Append($"*: {NameIn(places[0])}")),
            "take to both menus" => string.Join('\n', new[] { "Modern *|Drive", "*", "Drive" }.Select(place => $"{place}: Renamed{NameIn(places[0])[(NameIn(places[0]).StartsWith("Tools", StringComparison.Ordinal) ? 5 : 4)..]}")),
            "move in the modern menu" => string.Join('\n', places[1], places[2], places[0]),
            "move back in the modern menu" => string.Join('\n', places[0], places[2], places[1]),
            "change places" when places[0].StartsWith("Modern", StringComparison.Ordinal) =>
                string.Join('\n', places.Where(place => place.StartsWith("Modern", StringComparison.Ordinal)).Skip(1).Prepend("Modern *|Drive: Renamed").Concat(places.Length > 3 ? ["*: Renamed", "Drive: Renamed"] : [])),
            "add ready-made" => $@"Directory\Background: {ReadyMade.All.First(ready => ready.IsSubmenu).Id}({string.Join(", ", ReadyMade.All.First(ready => ready.IsSubmenu).Entries.Select(entry => entry.Id))})",
            "edit" => string.Join('\n', places.Select(place => place.Replace(": Tools", ": New tool", StringComparison.Ordinal).Replace(": Tool", ": New tool", StringComparison.Ordinal))),
            "change places" => string.Join('\n', new[] { "*", "Drive" }.Select(place => $"{place}: Renamed{places[0][(places[0].Contains("Tools", StringComparison.Ordinal) ? "*: Tools" : "*: Tool").Length..]}")),
            "add entry" => Edited(entries => entries.Insert(1, "New tool")),
            "add separator" => Edited(entries => entries.Insert(1, "-")),
            "add submenu inside" => Edited(entries => entries.Insert(0, "New tool()")),
            "add command of Windows" => Edited(entries => entries.Add("Copy")),
            "move entry" => Edited(entries => entries.Insert(2, Taken(entries, 0))),
            "move separator" => Edited(entries => entries.Insert(0, Taken(entries, 1))),
            "edit entry" => Edited(entries => entries[0] = "New tool"),
            "delete entry" => Edited(entries => entries.RemoveAt(0)),
            "delete separator" => Edited(entries => entries.RemoveAt(1)),
            "delete submenu inside" => Edited(entries => entries.RemoveAt(2)),
            "turn entry off" => Edited(entries => entries[0] += Off),
            "turn entry on" => Edited(entries => entries[0] = entries[0][..^Off.Length]),
            _ => null,
        };

        string Edited(Action<List<string>> edit) => string.Join('\n', places.Select(place =>
        {
            var start = place.IndexOf('(', StringComparison.Ordinal);
            var entries = place[(start + 1)..^1].Split(", ").ToList();
            edit(entries);
            return $"{place[..start]}({string.Join(", ", entries)})";
        }));

        static string NameIn(string place) => place[(place.IndexOf(": ", StringComparison.Ordinal) + 2)..];

        static string Taken(List<string> entries, int index)
        {
            var entry = entries[index];
            entries.RemoveAt(index);
            return entry;
        }
    }

    /// <summary>The commands of every place with all that is in their submenus.</summary>
    public static string Describe(FakeSystem system)
    {
        var reader = new CommandReader(system.Registry, system, system);
        return string.Join('\n', system.ReadCatalog(new CatalogScope(new FileType(".txt"))).AllItems.Where(item => item is ShellVerb or ModernVerb && item.Lock is null).Select(item =>
            $"{(item is ModernVerb ? "Modern " : "")}{string.Join('|', item.Places.Select(place => place.ClassKey))}: {item.Name}{(item.OpensSubmenu ? EntriesOf(CommandKey.Of([item])[0]) : "")}"));

        string EntriesOf(CommandKey submenu) => $"({string.Join(", ", reader.ReadSubmenu(submenu)!.Entries.Select(entry => entry.Kind switch
        {
            SubmenuEntryKind.Separator => "-",
            SubmenuEntryKind.Submenu => entry.Name + EntriesOf(reader.KeysOf([submenu], entry).Single()),
            _ => entry.IsOn ? entry.Name : entry.Name + Off,
        }))})";
    }

    private static ChangePlan EditEntry(CommandPlanner planner, CommandReader reader, IReadOnlyList<CommandKey> submenu)
    {
        var keys = reader.KeysOf(submenu, reader.ReadSubmenu(submenu[0])!.Entries[0]);
        return planner.Edit(keys, reader.Read(keys)!.Settings, Settings);
    }
}
