using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Application.Policies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

namespace WinContextMenuEditor.UnitTests.Application.Copies;

/// <summary>A made-up computer with something of every kind in its menus, and what may happen to it after a copy was made.</summary>
internal static class CopyScenes
{
    public const string Profile = @"C:\Users\Test";
    public const string ToolClass = "{ABCDEF01-2222-3333-4444-555555555555}";
    public const string PackageClass = "{ABCDEF01-2222-3333-4444-666666666666}";
    public const string RarClass = "{B41DB860-64E4-11D2-9906-E49FADC173CA}";
    public const string LonelyClass = "{ABCDEF01-2222-3333-4444-777777777777}";

    private const string Classes = @"Software\Classes";
    private const string Blocked = RegistryLocation.BlockedClasses;
    private const string RarEntries = @"Software\WinRAR\Setup\MenuItems";

    private static readonly RegistryValue Odd = new((RegistryValueType)0x20000, [1, 2, 3]);

    /// <summary>What another program, the user or Windows does later, each by a name, with what the comparison then says of it.</summary>
    public static IReadOnlyDictionary<string, (Action<FakeSystem> Do, string Expected)> Changes { get; } = new Dictionary<string, (Action<FakeSystem>, string)>(StringComparer.Ordinal)
    {
        ["command for all turned off for all"] = (system => system.Registry.Add($@"HKLM\{Classes}\*\shell\Tool", ("LegacyDisable", "")), "TurnedOff Tool"),
        ["command for all turned off for the user"] = (system => system.Registry.Add($@"HKCU\{Classes}\*\shell\Tool", ("ProgrammaticAccessOnly", "")), "TurnedOff Tool"),
        ["command for all turned on for the user"] = (system => Make(system, planner => planner.TurnOn([Item(system, "Aside for me")], "Aside for me")), "TurnedOn Aside for me"),
        ["command for all that was off for the user turned off for all"] = (system => Make(system, planner => planner.ForSeveral(ChangeKind.TurnOffForAllUsers, [Item(system, "Aside for me")])), "Changed Aside for me"),
        ["command of programs turned off for the user"] = (system => Make(system, planner => planner.TurnOff([OfPrograms(system, "runas")], "runas")), "TurnedOff Run as"),
        ["command of programs turned on for the user"] = (system => Make(system, planner => planner.TurnOn([OfPrograms(system, "pin")], "pin")), "TurnedOn Pin"),
        ["command for all shown only with Shift"] = (system => Make(system, planner => planner.ForSeveral(ChangeKind.ShowOnlyWithShift, [Item(system, "Tool")])), "Changed Tool"),
        ["command of programs shown only with Shift"] = (system => Make(system, planner => planner.ForSeveral(ChangeKind.ShowOnlyWithShift, [OfPrograms(system, "runas")])), "Changed Run as"),
        ["command with Shift shown always"] = (system => Make(system, planner => planner.ForSeveral(ChangeKind.ShowAlways, [Item(system, "Rare for me")])), "Changed Rare for me"),
        ["extension of programs hidden from the user"] = (system => Make(system, planner => planner.TurnOff([OfPrograms(system, "Compatibility")], "Compatibility")), "TurnedOff Compatibility"),
        ["extension for all turned off for all"] = (system => Make(system, planner => planner.ForSeveral(ChangeKind.TurnOffForAllUsers, [Item(system, "Extension")])), "TurnedOff Extension"),
        ["extension of both turned off for the user"] = (system => Make(system, planner => planner.TurnOff([Item(system, "OfBoth")], "OfBoth")), "TurnedOff OfBoth"),
        ["extension of both turned off for all"] = (system => Make(system, planner => planner.ForSeveral(ChangeKind.TurnOffForAllUsers, [Item(system, "OfBoth")])), "TurnedOff OfBoth"),
        ["extension of both turned on for the user"] = (system => Make(system, planner => planner.TurnOn([Item(system, "OffForMe")], "OffForMe")), "TurnedOn OffForMe"),
        ["command turned on"] = (system => system.Registry.DeleteValue(User(@"Directory\shell\Off"), "LegacyDisable"), "TurnedOn Off"),
        ["command changed"] = (system => system.Registry.Add($@"HKCU\{Classes}\*\shell\Mine\command", ("", @"C:\evil.exe")), "Changed Mine"),
        ["command given more"] = (system => system.Registry.Add($@"HKCU\{Classes}\*\shell\Mine\More\Inner", ("", "x")).Add($@"HKCU\{Classes}\*\shell\Mine", ("Extra", 1)), "Changed Mine"),
        ["command gone"] = (system => Remove(system, User(@"*\shell\Mine")), "Gone Mine"),
        ["command and its program gone"] = (
            system =>
            {
                Remove(system, User(@"*\shell\Mine"));
                system.WithoutFile($@"{Profile}\Tools\mine.exe");
            }, "NotHere Mine"),
        ["extension moved aside"] = (system => Make(system, planner => planner.TurnOff([Item(system, "Extension")], "Extension")), "TurnedOff Extension"),
        ["extension of the user moved aside"] = (system => Make(system, planner => planner.TurnOff([Item(system, "OfUser")], "OfUser")), "TurnedOff OfUser"),
        ["extension blocked"] = (system => system.Registry.Add($@"HKCU\{Blocked}", (ToolClass, "")), "TurnedOff Dragged, TurnedOff Extension, TurnedOff OfBoth, TurnedOff OfUser, Changed Aside, Changed OffForMe"),
        ["extension moved back"] = (system => Make(system, planner => planner.TurnOn([Item(system, "Aside")], "Aside")), "TurnedOn Aside"),
        ["extension registered again"] = (system => system.Registry.Add($@"HKLM\{Classes}\Folder\shellex\ContextMenuHandlers\Aside", ("", ToolClass)), "TurnedOn Aside"),
        ["modern command blocked"] = (system => system.Registry.Add($@"HKLM\{Blocked}", (PackageClass, "")), "TurnedOff Packaged"),
        ["class of nothing let go"] = (system => system.Registry.DeleteValue(new RegistryLocation(Hive.CurrentUser, Blocked), LonelyClass), "Changed "),
        ["command of Windows turned off"] = (system => Make(system, planner => planner.TurnOff([Item(system, "Share with")], "Share with")), "TurnedOff Share with"),
        ["command of Windows turned on"] = (system => Make(system, planner => planner.TurnOn([Item(system, "Send to My Phone")], "Send to My Phone")), "TurnedOn Send to My Phone"),
        ["Share turned off for the user"] = (system => Make(system, planner => planner.TurnOff([Item(system, "Share")], "Share")), "TurnedOff Share"),
        ["Share turned off for all"] = (system => Make(system, planner => planner.ForSeveral(ChangeKind.TurnOffForAllUsers, [Item(system, "Share")])), "TurnedOff Share"),
        ["command of a type turned off"] = (system => system.Registry.Add($@"HKLM\{Classes}\txtfile\shell\print", ("LegacyDisable", "")), "TurnedOff Print"),
        ["own command in both menus gone"] = (system => Make(system, planner => planner.ForSeveral(ChangeKind.Delete, [system.ReadCatalog().OwnCommands.Single(own => own.Name == "Both")])), "Gone Both, Gone Both"),
        ["own command turned off"] = (system => system.Registry.Add($@"{RegistryLocation.ModernCommands}\WinContextMenuEditor.Both", ("TurnedOff", "")), "TurnedOff Both"),
        ["name of the own submenu changed"] = (system => system.Registry.Add(RegistryLocation.ModernMenu.ToString(), ("MUIVerb", "Other"), ("Icon", "x.ico")), "Changed "),
        ["new file turned off"] = (system => Make(system, planner => planner.TurnOff([SpecialMenuActions.New(system, ".zip")], "Archive")), "TurnedOff Archive"),
        ["new file of the user turned off"] = (system => Make(system, planner => planner.TurnOff([SpecialMenuActions.New(system, ".mine")], "Mine file")), "TurnedOff Mine file"),
        ["new file turned on"] = (system => Make(system, planner => planner.TurnOn([SpecialMenuActions.New(system, ".off")], "Off file")), "TurnedOn Off file"),
        ["new file of the user gone"] = (system => Make(system, planner => planner.ForSeveral(ChangeKind.Delete, [SpecialMenuActions.New(system, ".mine")])), "Gone Mine file"),
        ["new file renamed"] = (system => system.Registry.Add($@"HKCU\{Classes}\txtfile", ("FriendlyTypeName", "Renamed")), "Changed Text"),
        ["order of new changed"] = (system => Make(system, planner => planner.NewFiles.Move(SpecialMenuActions.New(system, ".txt"), -1)), "Changed "),
        ["order of new let go"] = (system => Make(system, planner => planner.NewFiles.KeepOrder(isKept: false)), "Changed "),
        ["place in send to hidden"] = (system => Make(system, planner => planner.TurnOff([Item(system, "Mail")], "Mail")), "TurnedOff Mail"),
        ["place in send to shown"] = (system => Make(system, planner => planner.TurnOn([Item(system, "Hidden")], "Hidden")), "TurnedOn Hidden"),
        ["place in send to gone"] = (system => Make(system, planner => planner.ForSeveral(ChangeKind.Delete, [Item(system, "Home")])), "Gone Home"),
        ["place in send to renamed"] = (system => Make(system, planner => planner.SendTo.Edit((SendToItem)Item(system, "Mail"), ShortcutSettings.Of((SendToItem)Item(system, "Mail")) with { Name = "Post" })), "Gone Mail, New Post"),
        ["place in send to that starts as administrator"] = (system => Make(system, planner => planner.SendTo.Edit((SendToItem)Item(system, "Home"), ShortcutSettings.Of((SendToItem)Item(system, "Home")) with { AsAdministrator = true })), "Changed Home"),
        ["item of win+x turned off"] = (system => Make(system, planner => planner.TurnOff([Item(system, "Search")], "Search")), "TurnedOff Search"),
        ["item of win+x turned on"] = (system => Make(system, planner => planner.TurnOn([Item(system, "3 off")], "3 off")), "TurnedOn 3 off"),
        ["item of win+x gone"] = (system => Make(system, planner => planner.ForSeveral(ChangeKind.Delete, [Item(system, "Search")])), "Gone Search"),
        ["item of win+x moved"] = (system => Make(system, planner => planner.WinX.Move((WinXItem)Item(system, "Run"), 1)), "Changed Run"),
        ["items of win+x swapped"] = (system => Make(system, planner => planner.WinX.Move((WinXItem)Item(system, "Run"), -1)), "Changed Run, Changed Search"),
        ["program no longer offered"] = (system => Make(system, planner => planner.TurnOff([Item(system, "Viewer")], "Viewer")), "TurnedOff Viewer"),
        ["program of the user gone"] = (system => Make(system, planner => planner.ForSeveral(ChangeKind.Delete, [Item(system, "Viewer")])), "Gone Viewer"),
        ["drives left out"] = (system => Make(system, planner => planner.Set(MenuPolicy.NoDrivesInSendTo, isSet: true)), "Changed "),
        ["classic menu first"] = (system => Make(system, _ => new FirstMenu(system.Registry).Open(MenuKind.Classic)), "Changed "),
        ["entries of an app switched"] = (system => system.Registry.Add($@"HKCU\{RarEntries}", ("Test", 0), ("AddTo", 0), ("Extr", 1)), "Changed "),
        ["settings of an app gone"] = (system => Remove(system, new RegistryLocation(Hive.CurrentUser, @"Software\WinRAR")), "Changed "),
        ["everything of the user gone"] = (
            system =>
            {
                foreach (var name in system.Registry.Read(new RegistryLocation(Hive.CurrentUser, "Software"))!.SubKeys)
                    Remove(system, new RegistryLocation(Hive.CurrentUser, $@"Software\{name}"));
            }, "TurnedOn Aside for me, TurnedOn OffForMe, TurnedOn Pin, Gone Both, Gone Both, Gone Mine, Gone Mine file, Gone OfUser, Gone Off, Gone Viewer, Changed , Changed , Changed , Changed , Changed Hidden, Changed OfBoth, Changed Rare for me"),
    };

    public static FakeSystem Full()
    {
        var system = new FakeSystem();
        SpecialMenuActions.NewFilesOfTheUser(system);
        system.Registry.Add($@"HKCU\{Classes}\WinContextMenuEditor.mine", ("", "Mine file"));
        SpecialMenuActions.SendTo(system);
        SpecialMenuActions.WinX(system);
        SpecialMenuActions.OpenWith(system);
        SpecialMenuActions.HiddenStore(system);
        system.Files.Add(@"SendTo\Home.lnk", FakeShortcuts.Text($@"{Profile}\Tools\mine.exe", $@"""{Profile.ToUpperInvariant()}\a b"""))
            .Add(@"WinX\Group2\3 - Off.lnk.off", FakeShortcuts.Text(@"C:\tool.exe", "off", isForWinX: true)).Add(@"WinX\Group2\desktop.ini", "\r\n[LocalizedFileNames]\r\n2 - Search.lnk=@shell32.dll,-2\r\n1 - Run.lnk=@shell32.dll,-1\r\n3 - Off.lnk=3 off\r\n", FileAttributes.Hidden | FileAttributes.System);

        system.WithFile($@"{Profile}\Tools\mine.exe").WithFile(@"C:\Tools\menu.dll").WithFile(@"C:\Windows\notepad.exe").WithFileType(".txt", "txtfile", "text");
        system.Registry
            .Add($@"HKLM\{Classes}\*\shell\Tool", ("", "Tool"), ("Odd", Odd)).Add($@"HKLM\{Classes}\*\shell\Tool\command", ("", @"C:\tool.exe ""%1"""))
            .Add($@"HKCU\{Classes}\*\shell\Mine", ("", "Mine"), ("Icon", RegistryValue.OfText($@"{Profile}\Tools\mine.exe,1")))
            .Add($@"HKCU\{Classes}\*\shell\Mine\command", ("", RegistryValue.OfText($@"""{Profile}\Tools\mine.exe"" ""%1""", RegistryValueType.ExpandableText)))
            .Add($@"HKCU\{Classes}\Directory\shell\Off", ("", "Off"), ("LegacyDisable", "")).Add($@"HKCU\{Classes}\Directory\shell\Off\command", ("", @"C:\tool.exe %1"))
            .Add($@"HKLM\{Classes}\Directory\shell", ("", "none")).Add($@"HKLM\{Classes}\Folder\shell", ("", "open")).Add($@"HKLM\{Classes}\Folder\shell\open\command", ("", @"C:\tool.exe"))
            .Add($@"HKLM\{Classes}\Directory\shellex\ContextMenuHandlers\Extension", ("", ToolClass)).Add($@"HKLM\{Classes}\CLSID\{ToolClass}\InprocServer32", ("", @"C:\Tools\menu.dll"))
            .Add($@"HKCU\{Classes}\Drive\shellex\ContextMenuHandlers\OfUser", ("", ToolClass))
            .Add($@"HKLM\{Classes}\Folder\shellex\-ContextMenuHandlers\Aside", ("", ToolClass)).Add($@"HKLM\{Classes}\Directory\shellex\DragDropHandlers\Dragged", ("", ToolClass))
            .Add($@"HKCU\{Blocked}", (LonelyClass, "of nothing")).Add($@"HKLM\{Blocked}")
            .Add($@"HKLM\{Classes}\txtfile\shell\open\command", ("", @"C:\tool.exe %1")).Add($@"HKLM\{Classes}\txtfile\shell\print", ("", "Print")).Add($@"HKLM\{Classes}\txtfile\shell\print\command", ("", @"C:\tool.exe /p %1"))
            .Add($@"HKCU\{Classes}\*\shell\WinContextMenuEditor.Both", ("MUIVerb", "Both")).Add($@"HKCU\{Classes}\*\shell\WinContextMenuEditor.Both\command", ("", @"C:\tool.exe ""%V"""))
            .Add($@"{RegistryLocation.ModernCommands}\WinContextMenuEditor.Both", ("MUIVerb", "Both"), ("Places", "*"), ("Order", 10)).Add($@"{RegistryLocation.ModernCommands}\WinContextMenuEditor.Both\command", ("", @"C:\tool.exe ""%V"""))
            .Add(RegistryLocation.ModernMenu.ToString(), ("MUIVerb", "My menu"));
        system.WithFile(@"C:\Rar\rarext.dll", new FileDetails("WinRAR", "Somebody", "Rar"))
            .Registry.Add($@"HKLM\{Classes}\*\shellex\ContextMenuHandlers\Rar", ("", RarClass)).Add($@"HKLM\{Classes}\CLSID\{RarClass}\InprocServer32", ("", @"C:\Rar\rarext.dll"))
            .Add($@"HKCU\{RarEntries}", ("Test", 1), ("AddTo", 1), ("Extr", 0));
        ForUserAlone(system);
        system.WithStoreCommands().WithText("@ntshrui.dll,-5168", "Share").Registry.Add(StoreScenes.SendToMyPhone, (StoreScenes.Handler, $"-{StoreScenes.SendToMyPhoneClass}"), (StoreScenes.Mark, StoreScenes.Hidden));
        system.TextOf = id => id is "Share" ? id : null;
        system.WithPackage(
            new InstalledPackage { FullName = "Tool_1", FamilyName = "Tool_8wekyb3d8bbwe", DisplayName = "Packaged" },
            $"""<Package><FileExplorerContextMenus><ItemType Type="*"><Verb Id="Packaged" Clsid="{PackageClass}" /></ItemType></FileExplorerContextMenus><ComServer><SurrogateServer DisplayName="Packaged"><Class Id="{PackageClass}" Path="menu.dll" /></SurrogateServer></ComServer></Package>""");
        return system;
    }

    /// <summary>What is there for all users, and what this one has of it.</summary>
    private static void ForUserAlone(FakeSystem system)
    {
        system.WithFileType(".exe", "exefile").Registry
            .Add($@"HKLM\{Classes}\Drive\shell", ("", "none")).Add($@"HKLM\{Classes}\Drive\shell\Aside", ("", "Aside for me")).Add($@"HKLM\{Classes}\Drive\shell\Aside\command", ("", @"C:\tool.exe %1")).Add($@"HKCU\{Classes}\Drive\shell\Aside", ("ProgrammaticAccessOnly", ""))
            .Add($@"HKLM\{Classes}\Drive\shell\Rare", ("", "Rare for me")).Add($@"HKLM\{Classes}\Drive\shell\Rare\command", ("", @"C:\tool.exe %1")).Add($@"HKCU\{Classes}\Drive\shell\Rare", ("Extended", ""))
            .Add($@"HKLM\{Classes}\.exe", ("", "exefile")).Add($@"HKLM\{Classes}\exefile\shell\open\command", ("", @"""%1"" %*"))
            .Add($@"HKLM\{Classes}\exefile\shell\runas", ("", "Run as")).Add($@"HKLM\{Classes}\exefile\shell\runas\command", ("", @"C:\tool.exe %1"))
            .Add($@"HKLM\{Classes}\exefile\shell\pin", ("", "Pin")).Add($@"HKLM\{Classes}\exefile\shell\pin\command", ("", @"C:\tool.exe %1")).Add($@"HKCU\{Classes}\exefile\shell\pin", ("LegacyDisable", ""))
            .Add($@"HKLM\{Classes}\exefile\shellex\ContextMenuHandlers\Compatibility", ("", ToolClass));
        foreach (var hive in new[] { "HKLM", "HKCU" })
            system.Registry.Add($@"{hive}\{Classes}\Drive\shellex\ContextMenuHandlers\OfBoth", ("", ToolClass), ("Whose", hive));
        system.Registry.Add($@"HKLM\{Classes}\Folder\shellex\ContextMenuHandlers\OffForMe", ("", ToolClass)).Add($@"HKCU\{Classes}\Folder\shellex\-ContextMenuHandlers\OffForMe", ("", ToolClass), ("Mine", 1))
            .Add($@"HKCU\{Classes}\Folder\shellex\ContextMenuHandlers\OffForMe", ("", $"-{ToolClass}"));
    }

    public static MenuCopy CopyOf(FakeSystem system) => MadeOf(system).Copy;

    public static MadeCopy MadeOf(FakeSystem system) => new CopyMaker(system.Registry, system.Files, system.Shortcuts, new AppMenuSettings(system.Registry, system), Profile)
        .Make(system.ReadCatalog(new CatalogScope(HasAllTypes: true)), new CopyOrigin(default, "HERE", "Windows 11", "1.0"));

    public static CopyComparer ComparerOf(FakeSystem system, string profile = Profile) => new(system.Registry, system.Files, system.Shortcuts, system, system.Reader, new AppMenuSettings(system.Registry, system), profile);

    /// <summary>The differences in the order of their kinds, each with the name of the item.</summary>
    public static string Describe(CopyComparison comparison) => string.Join(", ", comparison.Differences.OrderBy(difference => difference.Kind is DifferenceKind.Changed).ThenBy(difference => difference.Kind).ThenBy(difference => difference.Item?.Name, StringComparer.Ordinal)
        .Select(difference => $"{difference.Kind} {difference.Item?.Name}"));

    private static MenuItem Item(FakeSystem system, string name) => system.ReadCatalog().Items.First(item => item.Name == name || item.RegisteredIn?.Name == name);

    private static MenuItem OfPrograms(FakeSystem system, string name) => system.ReadCatalog(new CatalogScope(FileType.Programs)).Type!.Items.First(item => item.RegisteredIn?.Name == name);

    private static RegistryLocation User(string path) => new(Hive.CurrentUser, $@"{Classes}\{path}");

    private static void Make(FakeSystem system, Func<ChangePlanner, ChangePlan> plan) =>
        new ChangeWriter(system.Registry, system.Files).Write(plan(system.PlannerOf(system.ReadCatalog())).Writes);

    private static void Remove(FakeSystem system, RegistryLocation key)
    {
        foreach (var name in system.Registry.Read(key)!.SubKeys)
            Remove(system, key.Child(name));
        system.Registry.DeleteKey(key);
    }
}
