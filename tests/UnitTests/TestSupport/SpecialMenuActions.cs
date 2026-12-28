using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.Policies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.UnitTests.TestSupport;

/// <summary>What a user does to the menus that are no right-click on something, each by a name, with what there is before.</summary>
internal static class SpecialMenuActions
{
    private const string Classes = @"Software\Classes";
    private const string OrderKey = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Discardable\PostSetup\ShellNew";

    private static readonly RegistryValue Odd = new((RegistryValueType)0x20000, [1, 2, 3]);

    public static IReadOnlyDictionary<string, (Action<FakeSystem> Prepare, Func<ChangePlanner, FakeSystem, ChangePlan> Plan)> All { get; } =
        new Dictionary<string, (Action<FakeSystem>, Func<ChangePlanner, FakeSystem, ChangePlan>)>(StringComparer.Ordinal)
        {
            ["new: turn off"] = (NewFiles, (planner, system) => planner.TurnOff([New(system, ".txt")], "Text")),
            ["new: turn off one of two keys"] = (NewFiles, (planner, system) => planner.TurnOff([New(system, ".zip")], "Archive")),
            ["new: turn off while the order is kept"] = (KeptOrder, (planner, system) => planner.TurnOff([New(system, ".txt")], "Text")),
            ["new: turn on"] = (NewFiles, (planner, system) => planner.TurnOn([New(system, ".off")], "Off")),
            ["new: turn on while the order is kept"] = (KeptOrder, (planner, system) => planner.TurnOn([New(system, ".off")], "Off")),
            ["new: delete"] = (NewFiles, (planner, system) => planner.ForSeveral(ChangeKind.Delete, [New(system, ".txt")])),
            ["new: delete one of the user"] = (NewFilesOfTheUser, (planner, system) => planner.ForSeveral(ChangeKind.Delete, [New(system, ".mine")])),
            ["new: add to a known type"] = (NewFiles, (planner, system) => planner.NewFiles.Add(Settings(".log", "Log"), system, nameNow: null)),
            ["new: add to an unknown type"] = (KeptOrder, (planner, system) => planner.NewFiles.Add(Settings(".wcme", "Мій файл"), system, nameNow: null)),
            ["new: add to a type of a program"] = (NewFiles, (planner, system) => planner.NewFiles.Add(Settings(".prog", "Program file") with { Template = new(NewFileContent.Copy, @"C:\template.prog") }, system.WithFileType(".prog", "Prog.1"), nameNow: null)),
            ["new: edit"] = (NewFiles, (planner, system) => planner.NewFiles.Edit(New(system, ".txt"), Settings(".txt", "Renamed"))),
            ["new: edit a copy of all users"] = (NewFiles, (planner, system) => planner.NewFiles.Edit(New(system, ".rar"), NewFileSettings.Of(New(system, ".rar")) with { Template = new(NewFileContent.Text, "text") })),
            ["new: empty a copy of all users"] = (NewFiles, (planner, system) => planner.NewFiles.Edit(New(system, ".rar"), NewFileSettings.Of(New(system, ".rar")) with { Template = new(NewFileContent.Empty, "") })),
            ["new: put below the line"] = (NewFiles, (planner, system) => planner.NewFiles.Edit(New(system, ".zip"), NewFileSettings.Of(New(system, ".zip")) with { IsAboveLine = false })),
            ["new: move"] = (NewFiles, (planner, system) => planner.NewFiles.Move(New(system, ".txt"), -1)),
            ["new: move in a kept order"] = (KeptOrder, (planner, system) => planner.NewFiles.Move(New(system, ".txt"), 1)),
            ["new: keep the order"] = (NewFiles, (planner, _) => planner.NewFiles.KeepOrder(isKept: true)),
            ["send to: turn off"] = (SendTo, (planner, system) => planner.TurnOff([Named(system, "Mail")], "Mail")),
            ["send to: turn on"] = (SendTo, (planner, system) => planner.TurnOn([Named(system, "Hidden")], "Hidden")),
            ["send to: delete"] = (SendTo, (planner, system) => planner.ForSeveral(ChangeKind.Delete, [Named(system, "Tool")])),
            ["send to: add"] = (SendTo, (planner, _) => planner.SendTo.Add(new ShortcutSettings("Tool", @"C:\new.exe", "--in", ""))),
            ["send to: add with letters no file has"] = (SendTo, (planner, _) => planner.SendTo.Add(new ShortcutSettings("Куди: сюди?", @"C:\new.exe", "", ""))),
            ["send to: edit"] = (SendTo, (planner, system) => planner.SendTo.Edit((SendToItem)Named(system, "Tool"), new ShortcutSettings("Renamed", @"C:\new.exe", "", @"C:\a.ico,1"))),
            ["send to: start as administrator"] = (SendTo, (planner, system) => planner.SendTo.Edit((SendToItem)Named(system, "Tool"), Of(system, "Tool") with { AsAdministrator = true })),
            ["send to: rename to another case"] = (SendTo, (planner, system) => planner.SendTo.Edit((SendToItem)Named(system, "Tool"), new ShortcutSettings("TOOL", @"C:\tool.exe", "", ""))),
            ["send to: rename one of Windows"] = (SendTo, (planner, system) => planner.SendTo.Edit((SendToItem)Named(system, "Mail"), Of(system, "Mail") with { Name = "Пошта" })),
            ["send to: bring back"] = (SendToWithoutDefaults, (planner, _) => planner.SendTo.BringBackDefaults()),
            ["win+x: turn off"] = (WinX, (planner, system) => planner.TurnOff([Named(system, "Search")], "Search")),
            ["win+x: turn on"] = (WinX, (planner, system) => planner.TurnOn([Named(system, "Off")], "Off")),
            ["win+x: delete"] = (WinX, (planner, system) => planner.ForSeveral(ChangeKind.Delete, [Named(system, "Search")])),
            ["win+x: add"] = (WinX, (planner, _) => planner.WinX.Add(new ShortcutSettings("Мій", @"C:\my.exe", "-a", ""), "Group2")),
            ["win+x: add to a new group"] = (WinX, (planner, _) => planner.WinX.Add(new ShortcutSettings("My", @"C:\my.exe", "", ""), group: null)),
            ["win+x: edit"] = (WinX, (planner, system) => planner.WinX.Edit((WinXItem)Named(system, "Tool"), new ShortcutSettings("Renamed", @"C:\new.exe", "", ""))),
            ["win+x: add as administrator"] = (WinX, (planner, _) => planner.WinX.Add(new ShortcutSettings("Мій", @"C:\my.exe", "", "") { AsAdministrator = true }, "Group2")),
            ["win+x: start without the rights"] = (WinXAsAdministrator, (planner, system) => planner.WinX.Edit((WinXItem)Named(system, "Tool"), Of(system, "Tool") with { AsAdministrator = false })),
            ["win+x: move up"] = (WinX, (planner, system) => planner.WinX.Move((WinXItem)Named(system, "Run"), -1)),
            ["win+x: move over one that is off"] = (WinX, (planner, system) => planner.WinX.Move((WinXItem)Named(system, "Tool"), 1)),
            ["win+x: move to the next group"] = (WinX, (planner, system) => planner.WinX.Move((WinXItem)Named(system, "Run"), 1)),
            ["win+x: bring back"] = (WinXWithoutDefaults, (planner, _) => planner.WinX.BringBackDefaults()),
            ["open with: turn off"] = (OpenWith, (planner, system) => planner.TurnOff([Named(system, "Editor")], "Editor")),
            ["open with: turn on"] = (OpenWith, (planner, system) => planner.TurnOn([Named(system, "Hidden")], "Hidden")),
            ["open with: add"] = (OpenWith, (planner, _) => planner.OpenWith.Add(@"C:\Нові програми\new.exe", "New program")),
            ["open with: delete"] = (OpenWith, (planner, system) => planner.ForSeveral(ChangeKind.Delete, [Named(system, "Viewer")])),
            ["send to: hide drives"] = (Policies, (planner, _) => planner.Set(MenuPolicy.NoDrivesInSendTo, isSet: true)),
            ["open with: hide the store"] = (Policies, (planner, _) => planner.Set(MenuPolicy.NoStoreInOpenWith, isSet: true)),
            ["open with: offer the store"] = (HiddenStore, (planner, _) => planner.Set(MenuPolicy.NoStoreInOpenWith, isSet: false)),
            ["new: let go of the order"] = (KeptOrder, (planner, _) => planner.NewFiles.KeepOrder(isKept: false)),
        };

    public static MenuItem Named(FakeSystem system, string name) => system.ReadCatalog().Items.Single(item => item.Name == name);

    private static ShortcutSettings Of(FakeSystem system, string name) => ShortcutSettings.Of((FileItem)Named(system, name));

    /// <summary>Two files that Windows gives, one with a name in the user's language, one that is hidden, and a shortcut.</summary>
    public static void SendTo(FakeSystem system)
    {
        const FileAttributes ofNames = FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive;

        system.WithText("@sendmail.dll,-4", "Mail").WithText("@zipfldr.dll,-1", "Archive").WithFile(@"C:\tool.exe").WithFile(@"C:\new.exe");
        system.Files.Add(@"SendTo\Mail Recipient.MAPIMail", "mail").Add(@"SendTo\Hidden.lnk", FakeShortcuts.Text(@"C:\tool.exe"), FileAttributes.Hidden | FileAttributes.Archive)
            .Add(@"SendTo\Tool.lnk", FakeShortcuts.Text(@"C:\tool.exe")).Add(@"SendTo\Papers.mydocs", "")
            .Add(@"SendTo\Desktop.ini", "\r\n[LocalizedFileNames]\r\nMail Recipient.MAPIMail=@sendmail.dll,-4\r\n", ofNames);
        system.Files.AddDefault(@"SendTo\Mail Recipient.MAPIMail", "mail").AddDefault(@"SendTo\Zip.ZFSendToTarget", "zip")
            .AddDefault(@"SendTo\Desktop.ini", "\r\n[LocalizedFileNames]\r\nMail Recipient.MAPIMail=@sendmail.dll,-4\r\nZip.ZFSendToTarget=@zipfldr.dll,-1\r\n", ofNames);
    }

    public static void SendToWithoutDefaults(FakeSystem system)
    {
        SendTo(system);
        system.Files.Remove(@"SendTo\Papers.mydocs").Remove(@"SendTo\Mail Recipient.MAPIMail").Add(@"SendTo\Post.MAPIMail", "mail", FileAttributes.Hidden | FileAttributes.Archive);
    }

    /// <summary>A small menu: from its top "Tool", one that is off, "Search" and "Run", then "Desktop" in a group of its own.</summary>
    public static void WinX(FakeSystem system)
    {
        const FileAttributes ofNames = FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive;

        system.WithText("@shell32.dll,-1", "Run").WithText("@shell32.dll,-2", "Search").WithText("@explorer.exe,-3", "Desktop").WithFile(@"C:\tool.exe").WithFile(@"C:\explorer.exe").WithFile(@"C:\my.exe").WithFile(@"C:\new.exe");
        system.Files.Add(@"WinX\Group1\1 - Desktop.lnk", OfWindows("desktop")).Add(@"WinX\Group1\desktop.ini", "\r\n[LocalizedFileNames]\r\n1 - Desktop.lnk=@explorer.exe,-3\r\n", ofNames)
            .Add(@"WinX\Group2\1 - Run.lnk", OfWindows("run")).Add(@"WinX\Group2\2 - Search.lnk", OfWindows("search"))
            .Add(@"WinX\Group2\3 - Off.lnk.off", FakeShortcuts.Text(@"C:\tool.exe", "off", isForWinX: true)).Add(@"WinX\Group2\4 - Tool.lnk", FakeShortcuts.Text(@"C:\tool.exe", isForWinX: true))
            .Add(@"WinX\Group2\desktop.ini", "\r\n[LocalizedFileNames]\r\n2 - Search.lnk=@shell32.dll,-2\r\n1 - Run.lnk=@shell32.dll,-1\r\n", ofNames);
        system.Files.AddDefault(@"WinX\Group1\1 - Desktop.lnk", OfWindows("desktop")).AddDefault(@"WinX\Group1\desktop.ini", "\r\n[LocalizedFileNames]\r\n1 - Desktop.lnk=@explorer.exe,-3\r\n", ofNames)
            .AddDefault(@"WinX\Group2\1 - Run.lnk", OfWindows("run")).AddDefault(@"WinX\Group2\2 - Search.lnk", OfWindows("search"))
            .AddDefault(@"WinX\Group2\desktop.ini", "\r\n[LocalizedFileNames]\r\n2 - Search.lnk=@shell32.dll,-2\r\n1 - Run.lnk=@shell32.dll,-1\r\n", ofNames);

        static string OfWindows(string arguments) => FakeShortcuts.Text(@"C:\explorer.exe", arguments, isForWinX: true);
    }

    public static void WinXAsAdministrator(FakeSystem system)
    {
        WinX(system);
        system.Files.Add(@"WinX\Group2\4 - Tool.lnk", FakeShortcuts.Text(@"C:\tool.exe", isForWinX: true, asAdministrator: true));
    }

    /// <summary>The user has deleted "Run", taken "Search" to the other group, and put an item of their own where "Run" was.</summary>
    public static void WinXWithoutDefaults(FakeSystem system)
    {
        WinX(system);
        system.Files.Remove(@"WinX\Group2\1 - Run.lnk").Remove(@"WinX\Group2\2 - Search.lnk").Add(@"WinX\Group1\2 - Search.lnk", FakeShortcuts.Text(@"C:\explorer.exe", "search", isForWinX: true))
            .Add(@"WinX\Group2\1 - Mine.lnk", FakeShortcuts.Text(@"C:\my.exe", isForWinX: true)).Add(@"WinX\Group3\1 - Run.lnk.off", FakeShortcuts.Text(@"C:\explorer.exe", "run", isForWinX: true));
    }

    /// <summary>A program of all users, one that is hidden for all and for the user, one of the user, and a key that only hides one.</summary>
    public static void OpenWith(FakeSystem system)
    {
        const string programs = @"Software\Classes\Applications";

        system.WithFile(@"C:\editor.exe").WithFile(@"C:\hidden.exe", new FileDetails("Hidden", null, "Hidden")).WithFile(@"C:\viewer.exe", new FileDetails("Viewer", null, "Viewer"))
            .WithFile(@"C:\Нові програми\new.exe", new FileDetails(null, null, "New program"));
        system.Registry.Add($@"HKLM\{programs}\editor.exe", ("FriendlyAppName", "Editor"), ("Odd", Odd)).Add($@"HKLM\{programs}\editor.exe\shell\edit\command", ("", "\"C:\\editor.exe\" \"%1\""))
            .Add($@"HKLM\{programs}\hidden.exe", ("NoOpenWith", "")).Add($@"HKLM\{programs}\hidden.exe\shell\open\command", ("", @"C:\hidden.exe %1")).Add($@"HKCU\{programs}\hidden.exe", ("noopenwith", ""))
            .Add($@"HKCU\{programs}\viewer.exe\shell\open\command", ("", @"C:\viewer.exe %1"))
            .Add($@"HKLM\{programs}\empty.exe", ("NoOpenWith", ""));
    }

    public static void Policies(FakeSystem system) => system.Registry.Add(@"HKLM\Software\Policies\Microsoft\Windows").Add(@"HKLM\Software\Microsoft\Windows\CurrentVersion\Policies").Add(@"HKCU\Software");

    public static void HiddenStore(FakeSystem system) =>
        system.Registry.Add(@"HKLM\Software\Policies\Microsoft\Windows\Explorer", ("NoUseStoreOpenWith", 1), ("Other", 1)).Add(@"HKCU\Software\Policies\Microsoft\Windows\Explorer", ("NoUseStoreOpenWith", 1));

    public static NewFileItem New(FakeSystem system, string extension) => system.ReadCatalog().Items.OfType<NewFileItem>().Single(item => item.Extension == extension);

    /// <summary>What Windows has for new files: of itself, of another app, moved aside, and twice for one extension.</summary>
    public static void NewFiles(FakeSystem system)
    {
        system.Registry.Add(@"HKCU\Software\Classes")
            .Add($@"HKLM\{Classes}\Folder", ("", "Folder")).Add($@"HKLM\{Classes}\Folder\ShellNew", ("Directory", ""))
            .Add($@"HKLM\{Classes}\.txt", ("", "txtfile")).Add($@"HKLM\{Classes}\.txt\ShellNew", ("NullFile", ""), ("ItemName", "@notepad.exe,-470"), ("Odd", Odd))
            .Add($@"HKLM\{Classes}\txtfile", ("", "Text"))
            .Add($@"HKLM\{Classes}\.rar", ("", "WinRAR")).Add($@"HKLM\{Classes}\.rar\ShellNew", ("FileName", @"C:\rarnew.dat")).Add($@"HKLM\{Classes}\WinRAR", ("FriendlyTypeName", "RAR archive"), ("", "x"))
            .Add($@"HKLM\{Classes}\.zip", ("", "Zip")).Add($@"HKLM\{Classes}\.zip\ShellNew", ("FileName", @"C:\zipnew.dat")).Add($@"HKLM\{Classes}\.zip\Zip\ShellNew", ("Data", new RegistryValue(RegistryValueType.Binary, [80, 75, 5, 6])))
            .Add($@"HKLM\{Classes}\.zip\Zip\ShellNew\Config", ("BeforeSeparator", "")).Add($@"HKLM\{Classes}\Zip", ("", "Archive"))
            .Add($@"HKLM\{Classes}\.off", ("", "Off")).Add($@"HKLM\{Classes}\.off\-ShellNew", ("NullFile", "")).Add($@"HKLM\{Classes}\Off", ("", "Off file"))
            .Add($@"HKLM\{Classes}\.log", ("", "Log.1")).Add($@"HKLM\{Classes}\Log.1")
            .Add($@"HKLM\{Classes}\.prog")
            .Add(OrderKey, ("Classes", RegistryValue.OfTexts([".rar", ".txt", ".zip", "Folder"])));
    }

    public static void NewFilesOfTheUser(FakeSystem system)
    {
        KeptOrder(system);
        system.Registry.Add($@"HKCU\{Classes}\.mine", ("", "WinContextMenuEditor.mine"), ("Content Type", "text/mine")).Add($@"HKCU\{Classes}\.mine\ShellNew", ("NullFile", ""))
            .Add($@"HKCU\{Classes}\WinContextMenuEditor.mine", ("", "Mine")).Add(OrderKey, ("Classes", RegistryValue.OfTexts([".zip", ".mine", ".txt", ".rar", "Folder"])));
    }

    public static void KeptOrder(FakeSystem system)
    {
        NewFiles(system);
        system.Registry.Add(OrderKey, ("Classes", RegistryValue.OfTexts([".zip", ".txt", ".rar", "Folder"])), ("~reserved~", Odd)).WithRights(OrderKey, "D:AI(D;;DC;;;WD)(A;ID;KA;;;BA)");
    }

    private static NewFileSettings Settings(string extension, string name) => new(extension, name, @"%SystemRoot%\System32\imageres.dll,-102", new NewFileTemplate(NewFileContent.Text, "привіт"), IsAboveLine: true);
}
