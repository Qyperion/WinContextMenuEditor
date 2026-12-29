using AwesomeAssertions;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Changes;

public class MenuKeysTests
{
    private const string Blocked = RegistryLocation.BlockedClasses;
    private const string Store = RegistryLocation.CommandStore;
    private const string Share = "{E2BF9676-5F8F-435C-97EB-11607A5BEDF7}";
    private const string ShareWith = "{9AD244DF-E071-4B65-B741-2A4C5F52BF32}";
    private const string SendToMyPhone = "{2F788D0F-1317-441B-86D2-4725301BD49D}";
    private const string Other = "{ABCDEF01-2222-3333-4444-555555555555}";

    [Theory]
    [InlineData(@"Software\Classes\*\shell\Tool", "ProgrammaticAccessOnly")]
    [InlineData(@"SOFTWARE\classes\DIRECTORY\Shell\Tool\command", "")]
    [InlineData(@"Software\Classes\Directory\Background\shell\Tool\shell\Inner", "MUIVerb")]
    [InlineData(@"Software\Classes\Drive\shellex\ContextMenuHandlers\Tool", "")]
    [InlineData(@"Software\Classes\Drive\shellex\-ContextMenuHandlers\Tool", "")]
    [InlineData(@"Software\Classes\CLSID\{645FF040-5081-101B-9F08-00AA002F954E}\shell\empty", "LegacyDisable")]
    [InlineData(Blocked, "{ABCDEF01-2222-3333-4444-555555555555}")]
    [InlineData(Blocked, "ABCDEF01-2222-3333-4444-555555555555")]
    [InlineData($@"{Store}\Windows.ModernShare", "HideBasedOnVelocityId")]
    [InlineData($@"{Store}\Windows.ModernShareFlyout", "HideBasedOnVelocityId")]
    [InlineData(@"Software\Classes\Applications\tool.exe", "NoOpenWith")]
    [InlineData(@"Software\Classes\.txt\ShellNew", "NullFile")]
    [InlineData(@"Software\Classes\.docx\Word.Document.12\-ShellNew", "FileName")]
    [InlineData(@"Software\Classes\.lnk\shellnew\CONFIG", "BeforeSeparator")]
    [InlineData(@"Software\Classes\Directory\shellex\DragDropHandlers\Tool", "")]
    [InlineData(@"Software\Classes\Drive\shellex\-DragDropHandlers\Tool", "")]
    [InlineData(@"Software\Classes\txtfile\shell\print", "ProgrammaticAccessOnly")]
    [InlineData(@"Software\Classes\txtfile\shell\print\command", "")]
    [InlineData(@"Software\Classes\txtfile\shellex\ContextMenuHandlers\Tool", "")]
    [InlineData(@"Software\Classes\.txt\shell\print", "LegacyDisable")]
    [InlineData(@"Software\Classes\Unknown\shell\Tool", "LegacyDisable")]
    [InlineData(@"Software\Classes\SystemFileAssociations\.txt\shell\print", "LegacyDisable")]
    [InlineData(@"Software\Classes\systemfileassociations\IMAGE\shell\edit", "LegacyDisable")]
    [InlineData(@"Software\Classes\SystemFileAssociations\Directory.Audio\shellex\-ContextMenuHandlers\PlayTo", "")]
    [InlineData(@"Software\Classes\SystemFileAssociations\.txt\shell\WinContextMenuEditor.Tool\shell\010.copy", "ExplorerCommandHandler")]
    public void ValueOfAMenu_IsAllowed(string key, string name) => IsAllowed(key, name).Should().BeTrue();

    [Theory]
    [InlineData(@"Software\Classes\*\shell", "")] // the default command of a type
    [InlineData(@"Software\Classes\Folder\shell\open", "ProgrammaticAccessOnly")]
    [InlineData(@"Software\Classes\folder\Shell\OPEN\command", "DelegateExecute")]
    [InlineData(@"Software\Classes\Directory\shell\open\command", "")]
    [InlineData(@"Software\Classes\Drive\shell\open", "MUIVerb")]
    [InlineData(@"Software\Classes\CLSID\{20D04FE0-3AEA-1069-A2D8-08002B30309D}\shell\open\command", "")]
    [InlineData(@"Software\Classes\CLSID\{645FF040-5081-101B-9F08-00AA002F954E}\shell\open\command", "")]
    [InlineData(@"Software\Classes\*", "")]
    [InlineData(@"Software\Classes\exefile\shell\open\command", "")]
    [InlineData(@"Software\Classes\exefile\shell\runas\command", "")]
    [InlineData(@"Software\Classes\exefile\shell\WinContextMenuEditor.Tool", "MUIVerb")]
    [InlineData(@"Software\Classes\batfile\shell\edit", "LegacyDisable")]
    [InlineData(@"Software\Classes\cmdfile\shellex\ContextMenuHandlers\Tool", "")]
    [InlineData(@"Software\Classes\comfile\shell\Tool", "")]
    [InlineData(@"Software\Classes\lnkfile\shellex\ContextMenuHandlers\Tool", "")]
    [InlineData(@"Software\Classes\Msi.Package\shell\Repair", "LegacyDisable")]
    [InlineData(@"Software\Classes\mscfile\shell\Author", "LegacyDisable")]
    [InlineData(@"Software\Classes\regfile\shell\edit", "LegacyDisable")]
    [InlineData(@"Software\Classes\VBSFile\shell\Edit", "LegacyDisable")]
    [InlineData(@"Software\Classes\Microsoft.PowerShellScript.1\shell\Edit", "LegacyDisable")]
    [InlineData(@"Software\Classes\.exe\shell\Tool", "")]
    [InlineData(@"Software\Classes\SystemFileAssociations\.EXE\shell\Tool", "")]
    [InlineData(@"Software\Classes\SystemFileAssociations\.ps1\shell\Tool", "")]
    [InlineData(@"Software\Classes\txtfile\shell\open", "LegacyDisable")]
    [InlineData(@"Software\Classes\txtfile\shell\OPEN\command", "")]
    [InlineData(@"Software\Classes\SystemFileAssociations\text\shell\open\command", "")]
    [InlineData(@"Software\Classes\txtfile\shell", "")]
    [InlineData(@"Software\Classes\txtfile", "")]
    [InlineData(@"Software\Classes\txtfile", "FriendlyTypeName")]
    [InlineData(@"Software\Classes\.txt", "")]
    [InlineData(@"Software\Classes\.txt\OpenWithProgids", "Tool")]
    [InlineData(@"Software\Classes\txtfile\DefaultIcon", "")]
    [InlineData(@"Software\Classes\txtfile\shell\print\command", "DelegateExecute")]
    [InlineData(@"Software\Classes\txtfile\shell\print", "ExplorerCommandHandler")]
    [InlineData(@"Software\Classes\txtfile\shell\print\DropTarget", "CLSID")]
    [InlineData(@"Software\Classes\SystemFileAssociations\madeup\shell\Tool", "")]
    [InlineData(@"Software\Classes\SystemFileAssociations\shell\Tool", "")]
    [InlineData(@"Software\Classes\CLSID\shell\Tool", "")]
    [InlineData(@"Software\Classes\Interface\shell\Tool", "")]
    [InlineData(@"Software\Classes\AppID\shell\Tool", "")]
    [InlineData(@"Software\Classes\TypeLib\shell\Tool", "")]
    [InlineData(@"Software\Classes\WOW6432Node\shell\Tool", "")]
    [InlineData(@"Software\Classes\WowAA32Node\shell\Tool", "")]
    [InlineData(@"Software\Classes\Applications\shell\Tool", "")]
    [InlineData(@"Software\Classes\Applications\tool.exe\shell\edit", "LegacyDisable")]
    [InlineData(@"Software\Classes\WOW6432Node\txtfile\shell\print", "LegacyDisable")]
    [InlineData(@"Software\Classes\Directory\shellex\ContextMenuHandlers", "")]
    [InlineData(@"Software\Classes\Applications\tool.exe", "FriendlyAppName")]
    [InlineData(@"Software\Classes\Applications\tool.exe", "")]
    [InlineData(@"Software\Classes\Applications", "NoOpenWith")]
    [InlineData(@"Software\Classes\Applications\tool.exe\shell", "NoOpenWith")]
    [InlineData(@"Software\Classes\Applications\tool.exe\shell\open\command", "")]
    [InlineData(@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoDrivesInSendToMenu")] // a text
    [InlineData(@"Software\Classes\Folder\ShellNew", "Directory")]
    [InlineData(@"Software\Classes\txtfile\ShellNew", "Command")]
    [InlineData(@"Software\Classes\.txt\a\b\ShellNew", "Command")]
    [InlineData(@"Software\Classes\.txt\ShellNew\Inner", "Command")]
    [InlineData(@"Software\Classes\ShellNew", "Command")]
    [InlineData(@"Software\Classes\.txt\Config", "BeforeSeparator")]
    [InlineData(@"Software\Classes\.txt\ShellNew2", "Command")]
    [InlineData(@"Software\ShellNew", "Command")]
    [InlineData(@"Software\Classes\Directory\shellex\DragDropHandlers", "")]
    [InlineData(@"Software\Classes\Directory\shellex\CopyHookHandlers\Tool", "")]
    [InlineData(@"Software\Classes\Directory\shellex\--DragDropHandlers\Tool", "")]
    [InlineData(@"Software\Classes\Directory\DefaultIcon", "")]
    [InlineData(@"Software\Classes\CLSID\{ABCDEF01-2222-3333-4444-555555555555}\InprocServer32", "")]
    [InlineData(@"Software\Classes\CLSID\{645FF040-5081-101B-9F08-00AA002F954E}\InprocServer32", "")]
    [InlineData(@"Software\Classes\*\shellX\Tool", "")]
    [InlineData(@"Software\Classes\Directory\Background\..\..\CLSID\shell\Tool", "")]
    [InlineData(@"Software\Classes\*\\shell\Tool", "")]
    [InlineData(@"\Software\Classes\*\shell\Tool", "")]
    [InlineData(@"Software\Classes\*\shell\", "")]
    [InlineData(@"Software/Classes/*/shell/Tool", "")]
    [InlineData(@"Software\Classes\*\shell\Tool" + "\0", "")]
    [InlineData("Software\\Classes\\*\\shell\\Tool\nx", "")]
    [InlineData(@"Software\Classes\*\shell\Tool", "Name\0")]
    [InlineData(@"Software\Microsoft\Windows\CurrentVersion\Run", "Tool")]
    [InlineData(@"Software\WOW6432Node\Classes\*\shell\Tool", "")]
    [InlineData(Blocked, "Tool")]
    [InlineData(Blocked, "")]
    [InlineData($@"{Blocked}\Tool", "{ABCDEF01-2222-3333-4444-555555555555}")]
    [InlineData(Store, "HideBasedOnVelocityId")]
    [InlineData($@"{Store}\Windows.ModernShare", "ExplorerCommandHandler")]
    [InlineData($@"{Store}\Windows.ModernShare\command", "HideBasedOnVelocityId")]
    [InlineData($@"{Store}\Windows.delete", "HideBasedOnVelocityId")]
    [InlineData("", "")]
    public void AnyOtherValue_IsRefused(string key, string name) => IsAllowed(key, name).Should().BeFalse();

    /// <summary>The class of a command of the store runs in Explorer for every user. Whatever comes through the pipe, it is the one of Windows or none.</summary>
    [Theory]
    [InlineData("Windows.ModernShareFlyout", ShareWith, "-" + ShareWith, true)]
    [InlineData("Windows.ModernShareFlyout", "-" + ShareWith, ShareWith, true)]
    [InlineData("windows.modernshareflyout", "{9ad244df-e071-4b65-b741-2a4c5f52bf32}", "-{9ad244df-e071-4b65-b741-2a4c5f52bf32}", true)] // as Windows writes it
    [InlineData("Windows.SendToMyPhone", SendToMyPhone, "-" + SendToMyPhone, true)]
    [InlineData("Windows.SendToMyPhone", "-" + SendToMyPhone, SendToMyPhone, true)]
    [InlineData("Windows.ModernShareFlyout", null, ShareWith, true)]
    [InlineData("Windows.ModernShareFlyout", "", ShareWith, true)]
    [InlineData("Windows.SendToMyPhone", null, SendToMyPhone, true)]
    [InlineData("Windows.ModernShareFlyout", SendToMyPhone, "-" + SendToMyPhone, false)] // the class of the other one
    [InlineData("Windows.ModernShareFlyout", "-" + SendToMyPhone, SendToMyPhone, false)]
    [InlineData("Windows.SendToMyPhone", null, ShareWith, false)]
    [InlineData("Windows.ModernShareFlyout", ShareWith, Other, false)]
    [InlineData("Windows.ModernShareFlyout", ShareWith, "-" + Other, false)]
    [InlineData("Windows.ModernShareFlyout", "-" + ShareWith, Other, false)]
    [InlineData("Windows.ModernShareFlyout", Other, ShareWith, false)]
    [InlineData("Windows.ModernShareFlyout", Other, "-" + Other, false)]
    [InlineData("Windows.ModernShareFlyout", "-" + Other, Other, false)]
    [InlineData("Windows.ModernShareFlyout", null, Other, false)]
    [InlineData("Windows.ModernShareFlyout", "", Other, false)]
    [InlineData("Windows.ModernShareFlyout", null, "-" + ShareWith, false)]
    [InlineData("Windows.ModernShareFlyout", ShareWith, null, false)] // the command would have no name
    [InlineData("Windows.ModernShareFlyout", ShareWith, "", false)]
    [InlineData("Windows.ModernShareFlyout", "-" + ShareWith, null, false)]
    [InlineData("Windows.ModernShareFlyout", "-" + ShareWith, "--" + ShareWith, false)]
    [InlineData("Windows.ModernShareFlyout", ShareWith, ShareWith + " ", false)]
    [InlineData("Windows.ModernShareFlyout", null, "9AD244DF-E071-4B65-B741-2A4C5F52BF32", false)]
    [InlineData("Windows.ModernShare", Share, "-" + Share, false)] // an extension brings that one
    [InlineData("Windows.ModernShare", "-" + Share, Share, false)]
    [InlineData("Windows.ModernShare", null, Share, false)]
    [InlineData("Windows.delete", ShareWith, "-" + ShareWith, false)]
    [InlineData(@"Windows.ModernShareFlyout\command", ShareWith, "-" + ShareWith, false)]
    [InlineData("", ShareWith, "-" + ShareWith, false)]
    public void ClassOfACommandOfWindows_IsOnlyTakenOutAndPutBack(string command, string? before, string? after, bool isAllowed)
    {
        // Arrange
        var key = Machine($@"{Store}\{command}".TrimEnd('\\'));
        var write = new ValueWrite(key, "ExplorerCommandHandler", TextOf(before), TextOf(after));

        // Act & Assert
        MenuKeys.Allow(write).Should().Be(isAllowed);
        MenuKeys.Allow(new FakeRegistry().Add(key.ToString()), [write]).Should().Be(isAllowed);
        MenuKeys.Allow(write with { Name = "CommandStateHandler" }).Should().BeFalse("no other value names a class for it");
        MenuKeys.Allow(write with { Key = key with { Hive = Hive.CurrentUser } }).Should().BeFalse();
        if (after is not null)
        {
            MenuKeys.Allow(write with { After = RegistryValue.OfText(after, RegistryValueType.ExpandableText) }).Should().BeFalse("of another type");
            MenuKeys.Allow(write with { After = RegistryValue.OfTexts([after]) }).Should().BeFalse();
            MenuKeys.Allow(write with { After = new RegistryValue(RegistryValueType.Text, [.. RegistryValue.OfText(after).Bytes, 0x41, 0]) }).Should().BeFalse("with something behind its end");
        }

        if (before is { Length: > 0 })
            MenuKeys.Allow(write with { Before = RegistryValue.OfText(before, RegistryValueType.ExpandableText) }).Should().BeFalse("Windows has no such value");
    }

    /// <summary>An entry of a submenu that a class makes is off only without that class. The one that an administrator has let in there gets a dash, and nothing else takes its
    /// place.</summary>
    [Theory]
    [InlineData(@"txtfile\shell\Tool\shell\Inner", true)]
    [InlineData(@"txtfile\shell\Tool\ExtendedSubCommandsKey\shell\Inner", true)]
    [InlineData(@"SystemFileAssociations\image\shell\Tool\shell\More\shell\Inner", true)]
    [InlineData(@"Tool.Menu\shell\Inner", true)] // named by a submenu for all users
    [InlineData(@"txtfile\shell\Tool", true)] // a command, which a submenu of the user may have for an entry
    [InlineData(@"txtfile\shell\open", false)]
    [InlineData(@"txtfile\shell\Tool\shell\Inner\command", false)]
    [InlineData(@"txtfile\shell\Tool\DropTarget\shell\Inner", false)]
    [InlineData(@"txtfile\shell\open\shell\Inner", false)]
    [InlineData(@"exefile\shell\Tool\shell\Inner", false)]
    [InlineData(@"Other.Menu\shell\Inner", false)]
    [InlineData(@"CLSID\shell\Tool\shell\Inner", false)]
    public void ClassOfAnEntryForAllUsers_IsOnlyTakenOutAndPutBack(string path, bool isAllowed)
    {
        // Arrange
        var registry = new FakeRegistry().Add(@"HKLM\Software\Classes\*\shell\Shared", ("ExtendedSubCommandsKey", "Tool.Menu")).Add(@"HKLM\Software\Classes\txtfile\shell\open\command")
            .Add($@"HKLM\Software\Classes\{path}", ("ExplorerCommandHandler", Other));
        var write = new ValueWrite(Machine($@"Software\Classes\{path}"), "ExplorerCommandHandler", TextOf(Other), TextOf($"-{Other}"));

        // Act & Assert
        IsAllowed(write).Should().Be(isAllowed);
        new ChangeWriter(registry).Write([write]);
        IsAllowed(write.Reversed).Should().Be(isAllowed);
        foreach (var (before, after) in new[]
        {
            (Other, ShareWith), (Other, $"-{ShareWith}"), ($"-{Other}", ShareWith), (Other, null), (Other, ""), (null, Other), ("", Other), (null, $"-{Other}"), ($"-{Other}", null), ("tool", "-tool"), ("", "-"), ($"-{Other}", $"--{Other}"),
        })
        {
            IsAllowed(write with { Before = TextOf(before), After = TextOf(after) }).Should().BeFalse("from {0} to {1}", before, after);
        }

        IsAllowed(write with { Name = "DelegateExecute" }).Should().BeFalse();
        IsAllowed(write with { After = RegistryValue.OfText($"-{Other}", RegistryValueType.ExpandableText) }).Should().BeFalse();
        IsAllowed(new KeyWrite(write.Key, null, new RegistryTree([new NamedValue("ExplorerCommandHandler", TextOf($"-{Other}")!)], []))).Should().BeFalse("a dash is no way to bring a class in");

        bool IsAllowed(RegistryWrite one) => MenuKeys.Allow(registry, [one]);
    }

    /// <summary>The disk images of Windows are opened by a class. A submenu that anybody may ask for can call the commands of any class of files its entries.</summary>
    [Theory]
    [InlineData("mount", "", false)] // the first by name
    [InlineData("mount", "mount", false)]
    [InlineData("open", "", false)]
    [InlineData("open", "mount", true)]
    [InlineData("zoom", "", true)]
    public void CommandOfADoubleClick_KeepsItsClass_WhateverASubmenuNames(string entry, string named, bool isAllowed)
    {
        // Arrange
        const string image = @"HKLM\Software\Classes\Windows.IsoFile\shell";
        var registry = new FakeRegistry().Add(@"HKLM\Software\Classes\*\shell\Shared", ("ExtendedSubCommandsKey", "Windows.IsoFile")).Add(@"HKLM\Software\Classes\.iso", ("", "Windows.IsoFile"))
            .Add(image, ("", named)).Add($@"{image}\mount", ("ExplorerCommandHandler", Other)).Add($@"{image}\zoom", ("ExplorerCommandHandler", Other));
        if (entry is "open")
            registry.Add($@"{image}\open", ("ExplorerCommandHandler", Other));
        var dash = new ValueWrite(Machine($@"Software\Classes\Windows.IsoFile\shell\{entry}"), "ExplorerCommandHandler", TextOf(Other), TextOf($"-{Other}"));
        var mark = new ValueWrite(dash.Key, "HideBasedOnVelocityId", null, RegistryValue.OfNumber(0x639bc8));

        // Act & Assert
        MenuKeys.Allow(registry, [dash]).Should().Be(isAllowed);
        MenuKeys.Allow(registry, [mark]).Should().Be(isAllowed);
        MenuKeys.Allow(registry, [mark, dash]).Should().Be(isAllowed);
        new ChangeWriter(registry).Write([mark, dash]);
        MenuKeys.Allow(registry, [dash.Reversed, mark.Reversed]).Should().Be(isAllowed, "the way back would have it run again");
    }

    /// <summary>What one user has made of the class for themselves is no reason to take what opens it from the others.</summary>
    [Theory]
    [InlineData("", "", "burn")]
    [InlineData(@"\mount", "HideBasedOnVelocityId", 0)]
    [InlineData(@"\mount", "ProgrammaticAccessOnly", "")]
    [InlineData(@"\mount", "Extended", "")]
    public void CommandOfADoubleClick_KeepsItsClassForTheOthers_WhateverThisUserHas(string key, string name, object value)
    {
        // Arrange
        const string image = @"Software\Classes\Windows.IsoFile\shell";
        var registry = new FakeRegistry().Add(@"HKLM\Software\Classes\*\shell\Shared", ("ExtendedSubCommandsKey", "Windows.IsoFile")).Add(@"HKLM\Software\Classes\.iso", ("", "Windows.IsoFile"))
            .Add($@"HKLM\{image}", ("", "mount")).Add($@"HKLM\{image}\mount", ("ExplorerCommandHandler", Other)).Add($@"HKLM\{image}\burn", ("ExplorerCommandHandler", Other))
            .Add($@"HKCU\{image}\mount", ("ExplorerCommandHandler", Other)).Add($@"HKCU\{image}{key}", (name, value));

        // Act & Assert
        MenuKeys.Allow(registry, Off("mount")).Should().BeFalse();
        DoubleClick.IsKept(registry, Off("mount")).Should().BeFalse("the window says why before it asks for anything");
        MenuKeys.Allow(registry, Off("burn")).Should().BeTrue();
        DoubleClick.IsKept(registry, Off("burn")).Should().Be(name is "HideBasedOnVelocityId", "that mark leaves the other one to this user, and the rest does not");

        static RegistryWrite[] Off(string entry)
        {
            var dash = new ValueWrite(Machine($@"{image}\{entry}"), "ExplorerCommandHandler", TextOf(Other), TextOf($"-{Other}"));
            return [new ValueWrite(dash.Key, "HideBasedOnVelocityId", null, RegistryValue.OfNumber(0x639bc8)), dash];
        }
    }

    /// <summary>What makes a class one of files may be where nobody looks: in the keys of another user, or behind the name of an older version.</summary>
    [Theory]
    [InlineData(@"Applications\tool.exe", false)]
    [InlineData("Made.2", false)]
    [InlineData("Made.3", true)]
    public void CommandOfADoubleClick_KeepsItsClass_WhereverItsFilesAreNamed(string name, bool isAllowed)
    {
        // Arrange
        var registry = new FakeRegistry().Add(@"HKLM\Software\Classes\*\shell\Shared", ("ExtendedSubCommandsKey", name)).Add($@"HKLM\Software\Classes\{name}\shell\open", ("ExplorerCommandHandler", Other))
            .Add(@"HKLM\Software\Classes\.made", ("", "Made")).Add(@"HKLM\Software\Classes\Made\CurVer", ("", "Made.2"));

        // Act & Assert
        MenuKeys.Allow(registry, [new ValueWrite(Machine($@"Software\Classes\{name}\shell\open"), "ExplorerCommandHandler", TextOf(Other), TextOf($"-{Other}"))]).Should().Be(isAllowed);
    }

    /// <summary>The entries of a submenu may be anywhere under the classes, but not where Windows looks for what opens something.</summary>
    [Theory]
    [InlineData("Folder")]
    [InlineData("Directory")]
    [InlineData("Drive")]
    [InlineData("https")]
    [InlineData("Tool.Url")]
    [InlineData("Tool.Menu", true)]
    public void SubmenuThatNamesWhatOpensSomething_MakesNoEntryOfIt(string name, bool isAllowed = false)
    {
        // Arrange
        var registry = new FakeRegistry().Add(@"HKLM\Software\Classes\*\shell\Shared", ("ExtendedSubCommandsKey", name)).Add(@"HKLM\Software\Classes\https", ("URL Protocol", "")).Add(@"HKLM\Software\Classes\Tool.Url", ("URL Protocol", ""))
            .Add($@"HKLM\Software\Classes\{name}\shell\open", ("ExplorerCommandHandler", Other));
        var key = Machine($@"Software\Classes\{name}\shell\open");

        // Act & Assert
        MenuKeys.Allow(registry, [new ValueWrite(key, "HideBasedOnVelocityId", null, RegistryValue.OfNumber(0x639bc8))]).Should().Be(isAllowed);
        MenuKeys.Allow(registry, [new ValueWrite(key, "ExplorerCommandHandler", TextOf(Other), TextOf($"-{Other}"))]).Should().Be(isAllowed);
    }

    /// <summary>Some installers end the text with nothing or with more than it takes, or have Windows look for variables in it.</summary>
    [Theory]
    [InlineData(RegistryValueType.Text, new byte[0], true)]
    [InlineData(RegistryValueType.Text, new byte[] { 0, 0, 0, 0, 65, 0 }, true)]
    [InlineData(RegistryValueType.ExpandableText, new byte[] { 0, 0 }, false)]
    public void ClassWithWhateverBehindIt_IsTakenOutAndPutBackAsItIs(RegistryValueType type, byte[] end, bool isAllowedInTheStore)
    {
        // Arrange
        var (with, without) = (Value($"-{ShareWith}"), Value(ShareWith));
        var entry = new ValueWrite(Machine(@"Software\Classes\txtfile\shell\Tool\shell\Inner"), "ExplorerCommandHandler", without, with);
        var command = entry with { Key = Machine($@"{Store}\Windows.ModernShareFlyout") };

        // Act & Assert
        foreach (var (write, isAllowed) in new[] { (entry, true), (command, isAllowedInTheStore) })
        {
            MenuKeys.Allow(write).Should().Be(isAllowed);
            MenuKeys.Allow(write.Reversed).Should().Be(isAllowed);
            MenuKeys.Allow(write with { After = with with { Bytes = [.. with.Bytes, 66, 0] } }).Should().BeFalse("nothing more comes in with it");
            MenuKeys.Allow(write with { After = RegistryValue.OfText($"-{ShareWith}") }).Should().BeFalse("and nothing goes");
        }

        RegistryValue Value(string text) => new(type, [.. System.Text.Encoding.Unicode.GetBytes(text), .. end]);
    }

    /// <summary>That a write only takes a dash away says nothing of what stands there: whoever makes it looks.</summary>
    [Fact]
    public void ClassThatDoesNotStandThere_IsNotPutThere()
    {
        // Arrange
        const string path = @"Software\Classes\txtfile\shell\Tool\shell\Inner";
        var registry = new FakeRegistry().Add(@"HKLM\Software\Classes\txtfile\shell\open\command").Add($@"HKLM\{path}", ("ExplorerCommandHandler", $"-{Other}"));
        var write = new ValueWrite(Machine(path), "ExplorerCommandHandler", TextOf($"-{ShareWith}"), TextOf(ShareWith));

        // Act
        var ask = () => MenuKeys.Allow(registry, [write]);
        var make = () => new ChangeWriter(registry).Write([write]);

        // Assert
        MenuKeys.Allow(write).Should().BeTrue();
        ask.Should().Throw<ChangeConflictException>();
        make.Should().Throw<ChangeConflictException>();
        registry.Read(Machine(path))!.Values["ExplorerCommandHandler"].Text.Should().Be($"-{Other}");
    }

    [Theory]
    [InlineData("nothing", "add submenu", true)]
    [InlineData("submenu", "add submenu inside", true)]
    [InlineData("submenu", "move entry", true)]
    [InlineData("submenu", "edit entry", true)]
    [InlineData("submenu", "turn entry off", true)]
    [InlineData("list of Windows", "move entry", true)]
    [InlineData("submenu inside", "move entry", false)] // its entries are kept in a key of an app, which is no key of a menu
    public void WhatTheUserMakesForAllUsers_IsAllowed_WithinTheMenus(string menu, string action, bool isAllowed)
    {
        // Arrange
        var system = new FakeSystem();
        system.Registry.Add(@"HKLM\Software\Classes\*").Add(@"HKLM\Software\Classes\Drive"); // Windows has every place
        CommandActions.Prepare(menu, system.Registry);
        var item = system.ReadCatalog().Items.FirstOrDefault() ?? TestItems.Verb("None");

        // Act
        var writes = CommandActions.PlanOf(action, new CommandPlanner(system.Registry), item, system).Writes;

        // Assert
        writes.Should().NotBeEmpty().And.AllSatisfy(write => MenuKeys.Allow(write as RegistryWrite).Should().Be(isAllowed));
    }

    /// <summary>PowerShell and others keep the entries of a submenu in a key of their own, which the submenu names.</summary>
    [Theory]
    [InlineData(@"Directory\shell\PowerShell7x64", @"Directory\ContextMenus\PowerShell7x64", "openpwsh")]
    [InlineData(@"Directory\shell\PowerShell7x64", @"Directory\ContextMenus\PowerShell7x64", "runas")]
    [InlineData(@"*\shell\Tool", @"\Tool.Menus\Main\", "first")]
    [InlineData(@"*\shell\Tool", "Tool.Menu", "first")] // it would be what a double-click does, were it a type of files
    [InlineData(@"txtfile\shell\Tool", "Tool.Menu", "second")]
    [InlineData(@"SystemFileAssociations\image\shell\Tool", "Tool.Menu", "second")]
    public void EntryOfASubmenuThatIsKeptElsewhere_IsSwitchedForAllUsers(string submenu, string folder, string entry)
    {
        // Arrange
        var registry = SharedSubmenu(submenu, folder);
        var keys = new[] { new CommandKey(new MenuPlace(submenu[..submenu.IndexOf(@"\shell", StringComparison.Ordinal)]), Machine($@"Software\Classes\{submenu}")) };
        var index = Array.IndexOf(["first", "openpwsh", "runas", "second"], entry);

        // Act
        var write = new CommandPlanner(registry).SwitchEntry(keys, index, entry, entry, isOn: false).Writes.OfType<ValueWrite>().Single();

        // Assert
        write.Key.Should().Be(Machine($@"Software\Classes\{folder.Trim('\\')}\shell\{entry}"));
        MenuKeys.Allow(registry, [write]).Should().BeTrue();
        new ChangeWriter(registry).Write([write]);
        MenuKeys.Allow(registry, [write.Reversed]).Should().BeTrue("it can be turned on again");
    }

    [Fact]
    public void WhatIsKeptElsewhereForASubmenu_IsNotChangedInAnyOtherWay()
    {
        // Arrange
        const string submenu = @"Directory\shell\PowerShell7x64";
        const string folder = @"Directory\ContextMenus\PowerShell7x64";
        var registry = SharedSubmenu(submenu, folder);
        var mark = new ValueWrite(Machine($@"Software\Classes\{folder}\shell\runas"), "HideBasedOnVelocityId", null, RegistryValue.OfNumber(0x639bc8));

        // Act & Assert
        IsAllowed(mark).Should().BeTrue();
        IsAllowed(mark with { After = RegistryValue.OfNumber(1) }).Should().BeFalse("that is no mark of this app");
        IsAllowed(mark with { After = RegistryValue.OfText("x") }).Should().BeFalse();
        IsAllowed(mark with { Name = "LegacyDisable" }).Should().BeFalse("a double-click would pass over it");
        IsAllowed(mark with { Key = mark.Key.Child("command") }).Should().BeFalse();
        IsAllowed(mark with { Key = mark.Key.Parent! }).Should().BeFalse();
        IsAllowed(mark with { Key = Machine(@"Software\Classes\Directory\ContextMenus\Other\shell\runas") }).Should().BeFalse("no submenu names that key");
        IsAllowed(new KeyWrite(mark.Key, new RegistryTree([], []), null)).Should().BeFalse();
        registry.DeleteValue(Machine($@"Software\Classes\{submenu}"), "ExtendedSubCommandsKey");
        registry.Add($@"HKCU\Software\Classes\{submenu}", ("ExtendedSubCommandsKey", folder));
        IsAllowed(mark).Should().BeFalse("any program of the user could name whatever it likes");

        bool IsAllowed(RegistryWrite one) => MenuKeys.Allow(registry, [one]);
    }

    [Theory]
    [InlineData("open", "edit")]
    [InlineData("edit", "zoom")]
    public void SubmenuWithItsEntriesInAClassOfFiles_DoesNotChangeWhatADoubleClickDoes(string first, string second)
    {
        // Arrange
        var registry = new FakeRegistry().Add(@"HKLM\Software\Classes\*\shell\Tool", ("ExtendedSubCommandsKey", "Some.File")).Add(@"HKLM\Software\Classes\.some\OpenWithProgids", ("Some.File", ""));
        foreach (var entry in new[] { first, second })
            registry.Add($@"HKLM\Software\Classes\Some.File\shell\{entry}\command", ("", "tool.exe"));

        // Act & Assert
        IsAllowed(first).Should().BeFalse("a double-click would run the other one");
        IsAllowed(second).Should().BeTrue();

        bool IsAllowed(string entry) =>
            MenuKeys.Allow(registry, [new ValueWrite(Machine($@"Software\Classes\Some.File\shell\{entry}"), "HideBasedOnVelocityId", null, RegistryValue.OfNumber(0x639bc8))]);
    }

    [Theory]
    [InlineData("exefile")]
    [InlineData(@"SystemFileAssociations\.exe")]
    public void SubmenuWithItsEntriesAmongWhatRuns_IsLeftAlone(string folder)
    {
        // Arrange
        var registry = new FakeRegistry().Add(@"HKLM\Software\Classes\*\shell\Tool", ("ExtendedSubCommandsKey", folder)).Add($@"HKLM\Software\Classes\{folder}\shell\open\command", ("", "\"%1\" %*"));

        // Act & Assert
        MenuKeys.Allow(registry, [new ValueWrite(Machine($@"Software\Classes\{folder}\shell\open"), "HideBasedOnVelocityId", null, RegistryValue.OfNumber(0x639bc8))]).Should().BeFalse();
    }

    [Theory]
    [InlineData(@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoDrivesInSendToMenu", true)]
    [InlineData(@"Software\Policies\Microsoft\Windows\Explorer", "NoUseStoreOpenWith", true)]
    [InlineData(@"Software\Policies\Microsoft\Windows\Explorer", "NoDrivesInSendToMenu", false)]
    [InlineData(@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoUseStoreOpenWith", false)]
    [InlineData(@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoDrives", false)]
    [InlineData(@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\Run", "NoDrivesInSendToMenu", false)]
    [InlineData(@"Software\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA", false)]
    public void Policy_IsANumberUnderItsOwnName(string key, string name, bool isAllowed)
    {
        // Act & Assert
        MenuKeys.Allow(new ValueWrite(Machine(key), name, null, RegistryValue.OfNumber(1))).Should().Be(isAllowed);
        MenuKeys.Allow(new ValueWrite(Machine(key), name, RegistryValue.OfNumber(1), null)).Should().Be(isAllowed);
        MenuKeys.Allow(new ValueWrite(Machine(key), name, null, new RegistryValue(RegistryValueType.LargeNumber, new byte[8]))).Should().BeFalse();
        MenuKeys.Allow(new KeyWrite(Machine(key), null, RegistryTree.Empty)).Should().Be(key.EndsWith("Explorer", StringComparison.Ordinal), "one of them may be missing");
    }

    /// <summary>Whatever goes through the helper, the files of all users open with the same command as before.</summary>
    [Theory]
    [InlineData("another command beside open", @"txtfile\shell\open", @"txtfile\shell\Tool", "", true)]
    [InlineData("a command that takes the place of a missing open", @"txtfile\shell\print", @"txtfile\shell\Another", "", false)]
    [InlineData("one that comes first and is never the default, so that the type has none", @"txtfile\shell\print", @"txtfile\shell\Another", "NeverDefault", false)]
    [InlineData("the same after the first command", @"txtfile\shell\print", @"txtfile\shell\Tool", "NeverDefault", true)]
    [InlineData("the first command of a type without one", @"txtfile\shellex", @"txtfile\shell\Tool", "", false)]
    [InlineData("a command the class names", @"txtfile\shell\open", @"txtfile\shell\named", "", false)]
    [InlineData("a command that opens a kind of folders", @"SystemFileAssociations\Directory.Image\shell", @"SystemFileAssociations\Directory.Image\shell\Tool", "", false)]
    [InlineData("the same, but never the default", @"SystemFileAssociations\Directory.Image\shell", @"SystemFileAssociations\Directory.Image\shell\Tool", "NeverDefault", true)]
    [InlineData("a command of an extension, which comes after the program", @"SystemFileAssociations\.txt\shell", @"SystemFileAssociations\.txt\shell\Tool", "", true)]
    [InlineData("a command of links", @"tool-link\shell\open", @"tool-link\shell\Tool", "", false)]
    [InlineData("a command beside that of all folders", @"Folder\shell\open", @"Folder\shell\another", "", true)]
    [InlineData("a command that would open folders", @"Folder\shell\print", @"Folder\shell\another", "", false)]
    [InlineData("a command of folders without a word against it", @"Directory\shell", @"Directory\shell\Tool", "", false)]
    [InlineData("the same, but never the default", @"Directory\shell", @"Directory\shell\Tool", "NeverDefault", true)]
    [InlineData("a command of drives without a word against it", @"Drive\shell", @"Drive\shell\Tool", "", false)]
    [InlineData("the bin, which Windows opens by itself", @"CLSID\{645FF040-5081-101B-9F08-00AA002F954E}\shell", @"CLSID\{645FF040-5081-101B-9F08-00AA002F954E}\shell\empty", "", true)]
    public void CommandOfADoubleClick_StaysTheSame(string what, string there, string added, string value, bool isAllowed)
    {
        // Arrange
        var registry = new FakeRegistry().Add($@"HKLM\Software\Classes\{there}").Add(@"HKLM\Software\Classes\tool-link", ("URL Protocol", ""));
        if (added.EndsWith("named", StringComparison.Ordinal))
            registry.Add(@"HKLM\Software\Classes\txtfile\shell", ("", "named"));
        var tree = new RegistryTree(value.Length > 0 ? [new NamedValue(value, RegistryValue.OfText(""))] : [], []);
        var add = new KeyWrite(Machine($@"Software\Classes\{added}"), null, tree);
        List<RegistryWrite> writes = [add];
        if (registry.Read(add.Key.Parent!) is null)
            writes.Insert(0, new KeyWrite(add.Key.Parent!, null, RegistryTree.Empty));

        // Act
        var mayAdd = MenuKeys.Allow(registry, writes);
        registry.Add(add.Key.ToString(), [.. tree.Values.Select(entry => (entry.Name, (object)entry.Value))]);
        var mayRemove = MenuKeys.Allow(registry, [add.Reversed]);

        // Assert
        mayAdd.Should().Be(isAllowed, what);
        mayRemove.Should().Be(isAllowed, "what may not be put back may not be taken away: {0}", what);
    }

    [Theory]
    [InlineData(@"CLSID\{20D04FE0-3AEA-1069-A2D8-08002B30309D}", "none", false)]
    [InlineData(@"CLSID\{20D04FE0-3AEA-1069-A2D8-08002B30309D}", "Tool", true)]
    [InlineData("Directory", "NONE", false)]
    [InlineData("*", "none", true)]
    public void CommandThatAPlaceNamesToBeOpenedBy_IsNotMade(string place, string verb, bool isAllowed)
    {
        // Arrange
        var registry = new FakeRegistry().Add($@"HKLM\Software\Classes\{place}\shell", ("", "none"));
        var write = new KeyWrite(Machine($@"Software\Classes\{place}\shell\{verb}"), null, RegistryTree.Empty);

        // Act and assert
        MenuKeys.Allow(registry, [write]).Should().Be(isAllowed);
    }

    [Fact]
    public void CommandOfATypeThatAClassRuns_IsNeitherMadeNorDeleted()
    {
        // Arrange
        var tree = new RegistryTree([], [new NamedTree("command", new RegistryTree([new NamedValue("DelegateExecute", RegistryValue.OfText("{…}"))], []))]);
        var drop = new RegistryTree([], [new NamedTree("DropTarget", RegistryTree.Empty)]);

        // Act & Assert
        foreach (var write in new[] { new KeyWrite(Machine(@"Software\Classes\txtfile\shell\print"), null, tree), new KeyWrite(Machine(@"Software\Classes\txtfile\shell\print"), null, drop) })
        {
            MenuKeys.Allow(write).Should().BeFalse();
            MenuKeys.Allow(write.Reversed).Should().BeFalse("it could not be brought back");
            MenuKeys.Allow(write with { Key = Machine(@"Software\Classes\txtfile\shell\WinContextMenuEditor.Tool") }).Should().BeTrue("the user made it");
            MenuKeys.Allow(write with { Key = Machine(@"Software\Classes\*\shell\print") }).Should().BeTrue();
        }
    }

    [Fact]
    public void KeysOfTheUser_AreRefused()
    {
        // Act
        var isAllowed = MenuKeys.Allow(new ValueWrite(new RegistryLocation(Hive.CurrentUser, @"Software\Classes\*\shell\Tool"), "", null, RegistryValue.OfText("")));

        // Assert
        isAllowed.Should().BeFalse("under another account's rights it would be another user's hive");
    }

    [Fact]
    public void Links_AreRefused()
    {
        // Arrange
        var link = new RegistryValue((RegistryValueType)6, [1, 2]);
        var tree = new RegistryTree([], [new NamedTree("Inner", new RegistryTree([new NamedValue("SymbolicLinkValue", link)], []))]);

        // Act & Assert
        MenuKeys.Allow(new ValueWrite(Machine(@"Software\Classes\*\shell\Tool"), "SymbolicLinkValue", null, link)).Should().BeFalse();
        MenuKeys.Allow(new KeyWrite(Machine(@"Software\Classes\*\shell\Tool"), null, tree)).Should().BeFalse();
    }

    [Fact]
    public void KeyOfAnItem_IsCreatedAndDeleted_AndAFolderOnlyWhenEmpty()
    {
        // Arrange
        var item = Machine(@"Software\Classes\*\shell\Tool");
        var tree = new RegistryTree([new NamedValue("", RegistryValue.OfText("Tool"))], [new NamedTree("command", RegistryTree.Empty)]);

        // Act & Assert
        MenuKeys.Allow(new KeyWrite(item, null, tree)).Should().BeTrue();
        MenuKeys.Allow(new KeyWrite(item, tree, null)).Should().BeTrue();
        MenuKeys.Allow(new KeyWrite(item, tree, tree)).Should().BeFalse();
        MenuKeys.Allow(new KeyWrite(item, null, null)).Should().BeFalse();

        foreach (var folder in new[] { @"Software\Classes\*\shell", @"Software\Classes\*\shellex", @"Software\Classes\*\shellex\-ContextMenuHandlers", Blocked })
        {
            MenuKeys.Allow(new KeyWrite(Machine(folder), null, RegistryTree.Empty)).Should().BeTrue();
            MenuKeys.Allow(new KeyWrite(Machine(folder), RegistryTree.Empty, null)).Should().BeTrue();
            MenuKeys.Allow(new KeyWrite(Machine(folder), tree, null)).Should().BeFalse("all items would go with it");
            MenuKeys.Allow(new KeyWrite(Machine(folder), null, RegistryTree.Empty with { Rights = "O:BA" })).Should().BeFalse();
        }

        foreach (var folder in new[] { @"Software\Classes\txtfile\shell", @"Software\Classes\SystemFileAssociations\.wcme", @"Software\Classes\SystemFileAssociations\.wcme\shell" })
        {
            MenuKeys.Allow(new KeyWrite(Machine(folder), null, RegistryTree.Empty)).Should().BeTrue();
            MenuKeys.Allow(new KeyWrite(Machine(folder), null, tree)).Should().BeFalse();
        }

        MenuKeys.Allow(new KeyWrite(Machine(@"Software\Classes\.txt\-ShellNew"), null, tree)).Should().BeTrue();
        MenuKeys.Allow(new KeyWrite(Machine(@"Software\Classes\.txt\ShellNew"), tree, null)).Should().BeTrue();
        foreach (var key in new[] { @"Software\Classes\*", @"Software\Classes\txtfile", @"Software\Classes\.wcme", @"Software\Classes\SystemFileAssociations\image", @"Software\Classes\SystemFileAssociations", @"Software\Classes\SystemFileAssociations\.exe" })
            MenuKeys.Allow(new KeyWrite(Machine(key), RegistryTree.Empty, null)).Should().BeFalse();
        MenuKeys.Allow(new KeyWrite(Machine($@"{Store}\Windows.ModernShare"), RegistryTree.Empty, null)).Should().BeFalse();
    }

    [Theory]
    [InlineData(@"In\ner")]
    [InlineData("")]
    [InlineData("Inner\0")]
    public void TreeWithANameThatIsAPath_IsRefused(string name)
    {
        // Act
        var isAllowed = MenuKeys.Allow(new KeyWrite(
            Machine(@"Software\Classes\*\shell\Tool"), null, new RegistryTree([], [new NamedTree(name, RegistryTree.Empty)])));

        // Assert
        isAllowed.Should().BeFalse();
    }

    [Fact]
    public void WriteWithAMissingPart_IsRefused()
    {
        // Arrange
        var item = Machine(@"Software\Classes\*\shell\Tool");

        // Act & Assert
        MenuKeys.Allow(null).Should().BeFalse();
        MenuKeys.Allow(new ValueWrite(null!, "", null, null)).Should().BeFalse();
        MenuKeys.Allow(new ValueWrite(Machine(null!), "", null, null)).Should().BeFalse();
        MenuKeys.Allow(new KeyWrite(item, null, new RegistryTree([null!], []))).Should().BeFalse();
        MenuKeys.Allow(new KeyWrite(item, null, new RegistryTree([], [null!]))).Should().BeFalse();
        MenuKeys.Allow(new KeyWrite(item, null, new RegistryTree([new NamedValue("", null!)], []))).Should().BeFalse();
        MenuKeys.Allow(new KeyWrite(item, null, new RegistryTree([], [new NamedTree("Inner", null!)]))).Should().BeFalse();
    }

    /// <summary>A submenu for all users that has its entries in the shell key of a folder it names.</summary>
    private static FakeRegistry SharedSubmenu(string submenu, string folder)
    {
        var registry = new FakeRegistry().Add($@"HKLM\Software\Classes\{submenu}", ("MUIVerb", "Tool"), ("ExtendedSubCommandsKey", folder));
        foreach (var name in new[] { "first", "openpwsh", "runas", "second" })
            registry.Add($@"HKLM\Software\Classes\{folder.Trim('\\')}\shell\{name}", ("MUIVerb", name)).Add($@"HKLM\Software\Classes\{folder.Trim('\\')}\shell\{name}\command", ("", @"C:\tool.exe"));
        return registry;
    }

    private static RegistryValue? TextOf(string? text) => text is null ? null : RegistryValue.OfText(text);

    private static bool IsAllowed(string key, string name) => MenuKeys.Allow(new ValueWrite(Machine(key), name, null, RegistryValue.OfText("")));

    private static RegistryLocation Machine(string path) => new(Hive.LocalMachine, path);
}
