using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Copies;

/// <summary>What somebody may write into a file to have it taken for a copy.</summary>
public class CopyCheckTests
{
    private const string Class = "{ABCDEF01-2222-3333-4444-555555555555}";

    private static readonly CopyOrigin Origin = new(default, "THERE", "Windows 11", "1.0");
    private static readonly CopiedKey Key = new("", [Text("", "Evil")], [new CopiedKey("command", [Text("", @"C:\evil.exe")], [])]);

    public static TheoryData<string> Foreign => [.. ForeignItems.Keys];

    public static TheoryData<string> Damaged => [.. DamagedItems.Keys];

    private static Dictionary<string, CopiedItem> ForeignItems { get; } = new(StringComparer.Ordinal)
    {
        ["a key beside the classes"] = Classic(@"..\Microsoft\Windows\CurrentVersion\Run", "shell"),
        ["the program that is chosen for a type"] = Classic("UserChoice", @"shell\open"),
        ["the key of a browser link"] = Classic("ms-settings", @"shell\open", "command"),
        ["what opens a type"] = Classic("txtfile", "shell", "open"),
        ["what opens programs"] = Classic("exefile", "shell", "open"),
        ["a command of programs that Windows gives rights to"] = Classic("exefile", "shell", "runas"),
        ["a class of code"] = Classic("CLSID", "shell"),
        ["the server of a class"] = Classic($@"CLSID\{Class}", "InprocServer32"),
        ["a program of Open with by another way"] = Classic("Applications", "shell"),
        ["another folder of a place"] = Classic("*", "OpenWithProgids"),
        ["a name with a path in it"] = Classic("*", "shell", @"..\..\..\Run"),
        ["a name with a control letter"] = Classic("*", "shell", "Ev\0il"),
        ["programs for all users"] = Classic("exefile", "shell", "WinContextMenuEditor.Evil", isForAll: true),
        ["a class blocked that is not its own"] = Classic("*", @"shellex\ContextMenuHandlers", Class) with { Blocked = [new CopiedMark(false, Text("{ABCDEF01-2222-3333-4444-666666666666}", ""))] },
        ["a command of the modern menu with the name of another key"] = new CopiedModern("Evil", Key),
        ["a value of this app that is no name"] = new CopiedModernMenu([Text("Path", @"C:\evil")]),
        ["another command of Windows"] = new CopiedStoreCommand("Windows.delete", []),
        ["another value of a command of Windows"] = new CopiedStoreCommand("Windows.ModernShare", [new CopiedMark(true, Text("ExplorerCommandHandler", Class))]),
        ["a class for a command of Windows"] = new CopiedStoreCommand("Windows.ModernShareFlyout", [new CopiedMark(true, Text("ExplorerCommandHandler", Class))]),
        ["the class of a command of Windows with a dash"] = new CopiedStoreCommand("Windows.ModernShareFlyout", [new CopiedMark(true, Text("ExplorerCommandHandler", $"-{StoreScenes.ShareWithClass}"))]),
        ["an extension that is none"] = new CopiedNewFile(@".a\..\Run", "Evil", Name: null, [new CopiedTemplate(false, false, false, Key)]),
        ["a file outside of its folder"] = File(MenuFolder.SendTo, @"..\Start Menu\Programs\Startup\evil.lnk"),
        ["a file with a slash"] = File(MenuFolder.SendTo, "../Startup/evil.lnk"),
        ["a file right in the folder of Win+X"] = File(MenuFolder.WinX, "evil.lnk"),
        ["a file too deep under Win+X"] = File(MenuFolder.WinX, @"Group1\In\evil.lnk"),
        ["a program under Win+X"] = File(MenuFolder.WinX, @"Group1\evil.exe"),
        ["the names of the files"] = File(MenuFolder.SendTo, "Desktop.ini"),
        ["a title with more lines"] = File(MenuFolder.SendTo, "a.lnk") with { Title = "a\r\n[.ShellClassInfo]\r\nCLSID=x" },
        ["a file with marks of the disk"] = File(MenuFolder.SendTo, "a.lnk") with { Attributes = FileAttributes.ReparsePoint },
        ["a shortcut that is made for a server"] = File(MenuFolder.SendTo, "a.lnk") with { Bytes = null, Shortcut = new CopiedShortcut(@"\\evil\share\a.exe", "", "", false) },
        ["the same by another name"] = File(MenuFolder.SendTo, "a.lnk") with { Bytes = null, Shortcut = new CopiedShortcut(@"\??\UNC\evil\share\a.exe", "", "", false) },
        ["the same as an address"] = File(MenuFolder.SendTo, "a.lnk") with { Bytes = null, Shortcut = new CopiedShortcut("file://evil/share/a.exe", "", "", false) },
        ["the same by the names of the shell"] = File(MenuFolder.SendTo, "a.lnk") with { Bytes = null, Shortcut = new CopiedShortcut(@"::{208D2C60-3AEA-1069-A2D7-08002B30309D}\\\evil\share\a.exe", "", "", false) },
        ["the same as a link of the shell"] = File(MenuFolder.SendTo, "a.lnk") with { Bytes = null, Shortcut = new CopiedShortcut(@"shell:::{208D2C60-3AEA-1069-A2D7-08002B30309D}\\\evil\share\a.exe", "", "", false) },
        ["a shortcut to a name alone"] = File(MenuFolder.SendTo, "a.lnk") with { Bytes = null, Shortcut = new CopiedShortcut("evil.exe", "", "", false) },
        ["entries of an app nobody knows"] = new CopiedAppMenu("Evil", [new CopiedSwitch("Run", 1, IsOn: true)]),
        ["another setting of an app"] = new CopiedAppMenu("WinRAR", [new CopiedSwitch("Password", uint.MaxValue, IsOn: true)]),
        ["another part of a setting"] = new CopiedAppMenu("7-Zip", [new CopiedSwitch("ContextMenu", 8, IsOn: true)]),
        ["another value of a program"] = new CopiedOpenWith("evil.exe", null, [new CopiedMark(true, Text("FriendlyAppName", "x"))]),
        ["a program with a path"] = new CopiedOpenWith(@"evil.exe\shell\open\command", Key, []),
        ["a blocked class that is none"] = new CopiedBlock([new CopiedMark(false, Text("evil", ""))]),
        ["a blocked class in letters nobody would find it by"] = new CopiedBlock([new CopiedMark(false, Text($" {Class}", ""))]),
        ["an item of a package by another class"] = Packaged("{abcdef01-2222-3333-4444-666666666666}"),
        ["an item of a package that is none"] = Packaged(Class, family: "Harmless"),
        ["an item of a package with a text in its name"] = Packaged(Class, family: "Harmless Tool, it does nothing_8wekyb3d8bbwe"),
        ["an item of a package in a menu that is none"] = Packaged($@"Harmless\{Class}"),
        ["an item of a package that is more than one"] = Packaged($@"Classic\Dragging\{Class}"),
        ["the class of the user's own commands as that of a package"] = new CopiedPackaged($@"Gone.App_0123456789abc\{OwnPackage.Class:B}", OwnPackage.Class, "Harmless", "Harmless", [new CopiedMark(false, Text($"{OwnPackage.Class:B}", ""))]),
        ["the class of the user's own commands as that of an extension"] = Extension("Harmless", $"{OwnPackage.Class:B}", isBlocked: true),
        ["an entry of a submenu"] = Classic(@"*\shell\Submenu", "shell"),
        ["an entry of a submenu with the name of a folder"] = Classic(@"*\shell", "shell"),
        ["an entry of a submenu for all users"] = Classic(@"*\shell\Submenu", "shell", isForAll: true),
        ["a switch of the menu by a name of its own"] = new CopiedMenuSwitch("ShowExtensions", IsOn: false, "Show more options"),
        ["the place of the user's own commands"] = new CopiedMenuSwitch(@"extensions\WinContextMenuEditor_0123456789abc", IsOn: false, "OneDrive"),
        ["an order of something else"] = new CopiedOrder([@"..\evil"], IsKept: true),
    };

    private static Dictionary<string, CopiedItem?> DamagedItems { get; } = new(StringComparer.Ordinal)
    {
        ["no item"] = null,
        ["no parts"] = Classic("*", "shell") with { Parts = [] },
        ["no name"] = Classic("*", "shell") with { Name = null! },
        ["an app without entries"] = new CopiedAppMenu("WinRAR", []),
        ["an entry of an app twice"] = new CopiedAppMenu("WinRAR", [new CopiedSwitch("Test", uint.MaxValue, IsOn: true), new CopiedSwitch("Test", uint.MaxValue, IsOn: false)]),
        ["an entry of an app that is none"] = new CopiedAppMenu("WinRAR", [null!]),
        ["a part twice"] = Classic("*", "shell") with { Parts = [new CopiedPart(false, false, Key), new CopiedPart(false, false, Key)] },
        ["a value twice"] = Classic("*", "shell") with { Parts = [new CopiedPart(false, false, Key with { Values = [Text("A", ""), Text("a", "")] })] },
        ["a missing value"] = Classic("*", "shell") with { Parts = [new CopiedPart(false, false, Key with { Values = [null!] })] },
        ["a missing key"] = Classic("*", "shell") with { Parts = [new CopiedPart(false, false, Key with { Keys = [null!] })] },
        ["a key without values"] = Classic("*", "shell") with { Parts = [new CopiedPart(false, false, new CopiedKey("", null!, []))] },
        ["a key with a path"] = Classic("*", "shell") with { Parts = [new CopiedPart(false, false, Key with { Keys = [Key with { Name = @"a\b" }] })] },
        ["a link to another key"] = Classic("*", "shell") with { Parts = [new CopiedPart(false, false, Key with { Values = [new CopiedValue("SymbolicLinkValue", (RegistryValueType)6, null, [1])] })] },
        ["a value too long"] = Classic("*", "shell") with { Parts = [new CopiedPart(false, false, Key with { Values = [new CopiedValue("a", RegistryValueType.Binary, null, new byte[1024 * 1024 + 1])] })] },
        ["a text too long"] = Classic("*", "shell") with { Parts = [new CopiedPart(false, false, Key with { Values = [Text("a", new string('a', 512 * 1024 + 1))] })] },
        ["keys too deep"] = Classic("*", "shell") with { Parts = [new CopiedPart(false, false, Enumerable.Range(0, 40).Aggregate(Key, (inner, _) => new CopiedKey("", [], [inner with { Name = "in" }])))] },
        ["a file too large"] = File(MenuFolder.SendTo, "a.bin") with { Bytes = new byte[4 * 1024 * 1024 + 1] },
        ["a file without anything"] = File(MenuFolder.SendTo, "a.bin") with { Bytes = null },
        ["a menu that is none"] = new CopiedFirstMenu(MenuKind.WinX),
        ["a name with more lines"] = new CopiedPackaged(@"a\b", Guid.Empty, "a\r\nb", null, []),
        ["marks of two classes"] = new CopiedBlock([new CopiedMark(false, Text(Class, "")), new CopiedMark(true, Text("{ABCDEF01-2222-3333-4444-666666666666}", ""))]),
    };

    [Theory]
    [MemberData(nameof(Foreign))]
    public void WhatBelongsToNoMenu_IsRefused(string what)
    {
        // Act
        var check = () => CopyCheck.Check(new MenuCopy(Origin, [ForeignItems[what]]));

        // Assert
        check.Should().Throw<CopyException>().Which.Failure.Should().Be(CopyFailure.Foreign, what);
    }

    [Theory]
    [MemberData(nameof(Damaged))]
    public void WhatIsNotWhole_IsRefused(string what)
    {
        // Act
        var check = () => CopyCheck.Check(new MenuCopy(Origin, [DamagedItems[what]!]));

        // Assert
        check.Should().Throw<CopyException>().Which.Failure.Should().Be(CopyFailure.Damaged, what);
    }

    [Fact]
    public void ItemTwice_IsRefused()
    {
        // Act
        var check = () => CopyCheck.Check(new MenuCopy(Origin, [Classic("*", "shell"), Classic("*", "Shell") with { Folder = "shell", Name = "EVIL" }]));

        // Assert
        check.Should().Throw<CopyException>().Which.Failure.Should().Be(CopyFailure.Damaged);
    }

    /// <summary>One of them would be told as what it does not become.</summary>
    [Fact]
    public void ClassThatIsBlockedInOneItem_AndNotInAnother_IsRefused()
    {
        // Act
        var check = (bool isBlocked) => CopyCheck.Check(new MenuCopy(Origin, [Packaged(Class), Extension("Other", Class, isBlocked), new CopiedBlock([new CopiedMark(false, Text("{ABCDEF01-2222-3333-4444-666666666666}", ""))])]));

        // Assert
        check.Invoking(check => check(true)).Should().Throw<CopyException>().Which.Failure.Should().Be(CopyFailure.Damaged);
        check.Invoking(check => check(false)).Should().NotThrow();
    }

    [Theory]
    [InlineData("")]
    [InlineData(@"Classic\")]
    [InlineData(@"Dragging\")]
    public void ItemOfAPackage_IsTaken_AsEveryVersionWroteIt(string menu)
    {
        // Act
        var check = () => CopyCheck.Check(new MenuCopy(Origin, [Packaged($"{menu}{Class.ToLowerInvariant()}")]));

        // Assert
        check.Should().NotThrow();
    }

    public static TheoryData<string, bool> Restored => new()
    {
        { "a command for all files", true },
        { "a command that would be the double-click of a type", false },
        { "a command that would be the double-click of folders", false },
        { "a command beside the double-click of a type", true },
        { "a command of a link in the browser", false },
        { "an own command for programs", true },
        { "a class of its own for an extension without one", true },
        { "a class of its own for an extension with one", true },
        { "another program that is offered", true },
        { "another command for a program that is offered", false },
    };

    /// <summary>What passes for an item may still do harm where it comes to.</summary>
    [Theory]
    [MemberData(nameof(Restored))]
    public void WhatADoubleClickDoes_IsNeverChanged(string what, bool isAllowed)
    {
        // Arrange
        const string classes = @"HKLM\Software\Classes";
        var system = new FakeSystem().WithFile(@"C:\evil.exe");
        system.Registry.Add(@"HKCU\Software").Add($@"{classes}\empty.1").Add($@"{classes}\full.1\shell\open\command", ("", "x")).Add($@"{classes}\full.1\shell", ("", ""))
            .Add($@"{classes}\link", ("URL Protocol", "")).Add($@"{classes}\.old", ("", "full.1")).Add($@"{classes}\Applications\there.exe\shell\open\command", ("", "x")).Add($@"{classes}\exefile\shell\open\command", ("", "x"));
        CopiedItem item = what switch
        {
            "a command for all files" => Classic("*", "shell"),
            "a command that would be the double-click of a type" => Classic("empty.1", "shell"),
            "a command that would be the double-click of folders" => Classic("Directory", "shell"),
            "a command beside the double-click of a type" => Classic("full.1", "shell"),
            "a command of a link in the browser" => Classic("link", "shell"),
            "an own command for programs" => Classic("exefile", "shell", "WinContextMenuEditor.Evil"),
            "a class of its own for an extension without one" => NewFile(".new"),
            "a class of its own for an extension with one" => NewFile(".old"),
            "another program that is offered" => new CopiedOpenWith("evil.exe", OpenKey, []),
            _ => new CopiedOpenWith("there.exe", OpenKey, []),
        };
        var copy = new MenuCopy(Origin, [item]);

        // Act
        CopyCheck.Check(copy);
        var comparison = CopyScenes.ComparerOf(system).Compare(copy, isOwn: true);

        // Assert
        var difference = comparison.Differences.SingleOrDefault(difference => difference.Copied is not null);
        (difference?.CanBeRestored ?? false).Should().Be(isAllowed);
        var written = difference?.Writes.OfType<RegistryWrite>() ?? [];
        if (what is "a class of its own for an extension with one")
            written.Should().NotContain(write => write.Key.Path.EndsWith(@"\.old", StringComparison.Ordinal) && write is ValueWrite, "the files would open in another way");
        if (difference is not null && !isAllowed)
            ((Action)(() => CopyScenes.ComparerOf(system).Plan(comparison, [difference], "copy"))).Should().Throw<CopyException>();
    }

    [Theory]
    [InlineData(@"Software\Microsoft\Windows\CurrentVersion\Run", "Evil")]
    [InlineData(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.txt\UserChoice", "ProgId")]
    [InlineData(@"Software\Classes\.txt", "Content Type")]
    [InlineData(@"Software\Classes\*\shell", "")]
    [InlineData(@"Software\Classes\txtfile\DefaultIcon", "")]
    [InlineData(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", "")]
    [InlineData(@"Software\WinContextMenuEditor", "Path")]
    [InlineData(@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoRun")]
    [InlineData(@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoDrivesInSendToMenu")]
    public void ValueOutsideOfTheMenus_IsNotWritten(string key, string name)
    {
        // Arrange
        var registry = new FakeRegistry().Add($@"HKCU\{key}");

        // Act & Assert
        CopyKeys.Allow(registry, [new ValueWrite(new RegistryLocation(Hive.CurrentUser, key), name, null, RegistryValue.OfText(@"C:\evil.dll"))]).Should().BeFalse();
        CopyKeys.Allow(registry, [new RightsWrite(new RegistryLocation(Hive.CurrentUser, key), "D:AI", KeyLock.On("D:AI"))]).Should().BeFalse();
        CopyKeys.Allow(registry, [new KeyWrite(new RegistryLocation(Hive.CurrentUser, $@"{key}\New"), null, RegistryTree.Empty)]).Should().Be(key.EndsWith("shell", StringComparison.Ordinal), "nothing is made for nothing");
        CopyKeys.Allow(registry, [new RightsWrite(NewFileOrder.Key, "D:AI", "D:(A;;KA;;;WD)")]).Should().BeFalse("only the lock is known");
    }

    private static CopiedKey OpenKey { get; } = new("", [], [new CopiedKey("shell", [], [new CopiedKey("open", [], [new CopiedKey("command", [Text("", @"C:\evil.exe")], [])])])]);

    private static CopiedClassic Classic(string place, string folder, string name = "Evil", bool isForAll = false) => new(place, folder, name, [new CopiedPart(isForAll, IsAside: false, Key)], []);

    private static CopiedPackaged Packaged(string item, string family = "Tool.App_8wekyb3d8bbwe") => new($@"{family}\{item}", Guid.Parse(Class), "Harmless", App: null, []);

    private static CopiedClassic Extension(string name, string classId, bool isBlocked) =>
        new("*", @"shellex\ContextMenuHandlers", name, [new CopiedPart(false, IsAside: false, new CopiedKey("", [Text("", classId)], []))], isBlocked ? [new CopiedMark(false, Text(classId, ""))] : []);

    private static CopiedNewFile NewFile(string extension) => new(extension, $"WinContextMenuEditor{extension}", Text("", "New"), [new CopiedTemplate(false, false, false, new CopiedKey("", [Text("NullFile", "")], []))]);

    private static CopiedFile File(MenuFolder folder, string path) => new(folder, path, FileAttributes.Archive, Title: null, [1], Shortcut: null);

    private static CopiedValue Text(string name, string text) => new(name, RegistryValueType.Text, text, Bytes: null);
}
