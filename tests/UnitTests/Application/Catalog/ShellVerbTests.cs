using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Catalog;

public class ShellVerbTests
{
    private const string Verb = @"Software\Classes\*\shell\Tool";
    private const string OfMachine = $@"HKLM\{Verb}";
    private const string OfUser = $@"HKCU\{Verb}";
    private const string Program = @"C:\Tools\tool.exe";

    private const string GoneClass = "{ABCDEF01-2222-3333-4444-555555555555}";

    private static readonly RegistryLocation MachineKey = new(Hive.LocalMachine, Verb);
    private static readonly RegistryLocation UserKey = new(Hive.CurrentUser, Verb);

    private readonly FakeSystem _system = new FakeSystem().WithFile(Program, new FileDetails("Toolbox", "Tool Makers", "The tool"));

    [Fact]
    public void Verb_TellsItsNameCommandIconAndOwner()
    {
        // Arrange
        _system.Registry
            .Add(OfMachine, ("", "Open with &Tool"), ("Icon", $"{Program},-3"))
            .Add($@"{OfMachine}\command", ("", $"\"{Program}\" \"%1\""));

        // Act
        var verb = ReadVerb();

        // Assert
        verb.Should().BeEquivalentTo(new ShellVerb
        {
            Place = MenuPlace.AllFiles,
            Key = MachineKey,
            Name = "Open with Tool",
            Command = $"\"{Program}\" \"%1\"",
            Owner = new OwnerApp("Toolbox", "Tool Makers", Program),
            Icon = new ModuleIcon(Program, -3),
        });
        verb.State.Should().Be(MenuItemState.Enabled);
    }

    [Theory]
    [InlineData("HKLM", "Folder", "open", "", ItemLock.OpensFiles)]
    [InlineData("HKLM", "Folder", "open", "ProgrammaticAccessOnly", ItemLock.OpensFiles)]
    [InlineData("HKCU", "Folder", "open", "", ItemLock.OpensFiles)]
    [InlineData("HKCU", "Folder", "open", "ProgrammaticAccessOnly", null)]
    [InlineData("HKCU", "Directory", "open", "", ItemLock.OpensFiles)]
    [InlineData("HKLM", "Drive", "open", "", ItemLock.OpensFiles)]
    [InlineData("HKLM", "Directory", "cmd", "", null)]
    [InlineData("HKLM", "Folder", "opennewwindow", "", null)]
    [InlineData("HKLM", "*", "open", "", null)]
    [InlineData("HKLM", @"Directory\Background", "open", "", null)]
    public void CommandThatOpensFolders_StaysOn(string hive, string place, string verb, string mark, ItemLock? expected)
    {
        // Arrange
        _system.Registry.Add(@"HKLM\Software\Classes\Directory\shell", ("", "none")).Add(@"HKLM\Software\Classes\Drive\shell", ("", "none"));
        if ((place, verb) != ("Folder", "open"))
            _system.Registry.Add(@"HKLM\Software\Classes\Folder\shell\open");
        _system.Registry.Add($@"{hive}\Software\Classes\{place}\shell\{verb}", [("", verb), .. mark.Length > 0 ? new[] { (mark, (object)"") } : []]);

        // Act
        var item = _system.ReadCatalog().Items.OfType<ShellVerb>().Single(item => item.Key.ToString() == $@"{hive}\Software\Classes\{place}\shell\{verb}");

        // Assert
        item.Lock.Should().Be(expected);
    }

    [Theory]
    [InlineData("HKCU", "Directory", "HKCU")]
    [InlineData("HKLM", "Directory", "HKCU")]
    [InlineData("HKCU", "Drive", "HKLM")]
    public void CommandThatIsNamedToOpenFolders_StaysOn(string hive, string place, string namedIn)
    {
        // Arrange
        _system.Registry.Add($@"{hive}\Software\Classes\{place}\shell\openinfiles\command", ("", $"{Program} %1")).Add($@"{hive}\Software\Classes\{place}\shell\other\command", ("", $"{Program} %1"))
            .Add($@"{namedIn}\Software\Classes\{place}\shell", ("", "OpenInFiles"));

        // Act
        var catalog = _system.ReadCatalog();
        var plan = _system.PlannerOf(catalog).ForSeveral(ChangeKind.TurnOff, catalog.Items, "Files");

        // Assert
        catalog.Items.Select(item => (item.Name, item.Lock)).Should().Equal(("openinfiles", ItemLock.OpensFiles), ("other", null));
        plan.Items.Should().ContainSingle().Which.Name.Should().Be("other");
    }

    [Fact]
    public void CommandOfFolders_StaysOn_WhenItCannotBeToldWhatOpensThem()
    {
        // Arrange
        _system.Registry.Add(@"HKCU\Software\Classes\Folder\shell\tool").Add(@"HKCU\Software\Classes\Directory\shell\tool").Deny(@"HKLM\Software\Classes\Folder\shell");

        // Act
        var verbs = _system.ReadCatalog().Items.OfType<ShellVerb>().ToDictionary(verb => verb.Place, verb => verb.Lock);

        // Assert
        verbs[MenuPlace.Folder].Should().Be(ItemLock.OpensFiles);
        verbs[MenuPlace.Directory].Should().BeNull("only the command of all folders may be named to open them");
    }

    [Theory]
    [InlineData("LegacyDisable", "", DisableMarkKind.LegacyDisable)]
    [InlineData("legacydisable", "", DisableMarkKind.LegacyDisable)]
    [InlineData("ProgrammaticAccessOnly", "", DisableMarkKind.ProgrammaticAccessOnly)]
    [InlineData("ProgrammaticAccessOnly", "Apartment", DisableMarkKind.ProgrammaticAccessOnly)]
    [InlineData("HideBasedOnVelocityId", 0x639bc8, DisableMarkKind.HideBasedOnVelocityId)]
    [InlineData("CommandFlags", 0x8, DisableMarkKind.CommandFlags)]
    [InlineData("CommandFlags", 0x28, DisableMarkKind.CommandFlags)]
    public void Mark_TurnsTheVerbOff_AndTellsWhereItIsWritten(string value, object data, DisableMarkKind kind)
    {
        // Arrange
        AddTool(OfMachine, (value, data));

        // Act
        var verb = ReadVerb();

        // Assert
        verb.State.Should().Be(MenuItemState.Disabled);
        verb.DisableMarks.Should().Equal(new DisableMark(kind, MachineKey, value));
    }

    [Theory]
    [InlineData("HideBasedOnVelocityId", 1)]
    [InlineData("HideBasedOnVelocityId", "")]
    [InlineData("ShowBasedOnVelocityId", 0x639bc8)]
    [InlineData("CommandFlags", 0x20)]
    [InlineData("Extended", "")]
    public void OtherValue_LeavesTheVerbOn(string value, object data)
    {
        // Arrange
        AddTool(OfMachine, (value, data));

        // Act
        var verb = ReadVerb();

        // Assert
        verb.State.Should().Be(MenuItemState.Enabled);
    }

    /// <summary>Seen on the real menu. Windows asks the class of a command whether it is shown, and passes over two of the marks.</summary>
    [Theory]
    [InlineData("LegacyDisable", "", false)]
    [InlineData("ProgrammaticAccessOnly", "", false)]
    [InlineData("HideBasedOnVelocityId", 0x639bc8, true)]
    [InlineData("CommandFlags", 0x8, true)]
    public void MarkOfACommandThatAClassMakes_HidesIt_OnlyWhereWindowsHeedsIt(string value, object data, bool isOn)
    {
        // Arrange
        _system.Registry.Add(@"HKCU\Software");
        AddTool(OfMachine, (value, data), ("ExplorerCommandHandler", "{ABCDEF01-2222-3333-4444-555555555555}"));

        // Act
        var verb = ReadVerb();
        var plan = isOn ? _system.PlannerOf(_system.ReadCatalog()).TurnOff([verb], verb.Name) : _system.PlannerOf(_system.ReadCatalog()).TurnOn([verb], verb.Name);
        new WinContextMenuEditor.Application.Changes.ChangeWriter(_system.Registry).Write(plan.Writes);

        // Assert
        (verb.State is MenuItemState.Enabled, verb.DisableMarks.Count).Should().Be((isOn, isOn ? 0 : 1));
        (ReadVerb().State is MenuItemState.Enabled).Should().Be(!isOn, "it can be switched all the same");
    }

    [Fact]
    public void EveryMark_IsTold()
    {
        // Arrange
        AddTool(OfMachine, ("LegacyDisable", ""), ("ProgrammaticAccessOnly", ""), ("HideBasedOnVelocityId", 0x639bc8), ("CommandFlags", 8));

        // Act
        var verb = ReadVerb();

        // Assert
        verb.DisableMarks.Select(mark => mark.Kind).Should().Equal(
            DisableMarkKind.LegacyDisable, DisableMarkKind.ProgrammaticAccessOnly, DisableMarkKind.HideBasedOnVelocityId, DisableMarkKind.CommandFlags);
    }

    [Fact]
    public void VerbOfBothHives_IsTwoItems_ThatShareTextAndState()
    {
        // Arrange
        AddTool(OfMachine, ("", "For all"));
        _system.Registry.Add(OfUser, ("", "For me"), ("LegacyDisable", ""));

        // Act
        var verbs = _system.ReadCatalog().Items.Cast<ShellVerb>().ToList();

        // Assert
        verbs.Select(verb => (verb.Key, verb.OtherHiveKey)).Should().Equal((UserKey, MachineKey), (MachineKey, UserKey));
        verbs.Should().AllSatisfy(verb =>
        {
            verb.Name.Should().Be("For me");
            verb.Command.Should().NotBeNull();
            verb.DisableMarks.Should().Equal(new DisableMark(DisableMarkKind.LegacyDisable, UserKey, "LegacyDisable"));
        });
    }

    [Theory]
    [InlineData(0, new Hive[0])]
    [InlineData(0x639bc8, new[] { Hive.CurrentUser, Hive.LocalMachine })]
    public void NumberOfTheUser_DecidesOverTheMachines(int ofUser, Hive[] marked)
    {
        // Arrange
        AddTool(OfMachine, ("HideBasedOnVelocityId", 0x639bc8));
        _system.Registry.Add(OfUser, ("HideBasedOnVelocityId", ofUser));

        // Act
        var items = _system.ReadCatalog().Items;

        // Assert
        items.Should().AllSatisfy(item => item.DisableMarks.Select(mark => mark.Key.Hive).Should().Equal(marked));
    }

    [Fact]
    public void Name_IsTheFirstTextThereIs()
    {
        // Arrange
        _system.WithText("@tool.dll,-1", "From the library").WithText("@windows.storage.dll,-8496", "&Open");
        AddTool(@"HKLM\Software\Classes\*\shell\1", ("MUIVerb", "@tool.dll,-1"), ("", "Default"));
        AddTool(@"HKLM\Software\Classes\*\shell\2", ("MUIVerb", "@gone.dll,-1"), ("", "Default"));
        AddTool(@"HKLM\Software\Classes\*\shell\open");
        AddTool(@"HKLM\Software\Classes\*\shell\5", ("", "Cut && &paste"));
        AddTool(@"HKLM\Software\Classes\*\shell\unnamed", ("", ""));

        // Act
        var names = _system.ReadCatalog().Items.Select(item => item.Name);

        // Assert
        names.Should().Equal("From the library", "Default", "Open", "Cut & paste", "unnamed");
    }

    [Theory]
    [InlineData("\"C:\\Tools\\tool.exe\" \"%1\"", Program, null)]
    [InlineData(@"C:\Tools\tool.exe --open=""%1""", Program, null)]
    [InlineData(@"C:\My Tools\my tool.exe %1", @"C:\My Tools\my tool.exe", null)]
    [InlineData("cmd.exe /k cd \"%V\"", @"C:\Windows\System32\cmd.exe", null)]
    [InlineData("\"%SystemRoot%\\System32\\cmd.exe\" /e:on /v:off /s /c \"\"C:\\100%% Tools\\my.bat\" \"%V\"\"", @"C:\100% Tools\my.bat", null)]
    [InlineData(@"C:\Gone Tools\gone.exe %1", @"C:\Gone Tools\gone.exe", ReadProblemKind.FileMissing)]
    [InlineData("\"%1\" %*", null, null)]
    public void Owner_IsTheProgramOfTheCommandLine(string command, string? file, ReadProblemKind? problem)
    {
        // Arrange
        _system.WithFile(@"C:\My Tools\my tool.exe").WithFile(@"C:\Windows\System32\cmd.exe").WithFile(@"C:\100% Tools\my.bat");
        _system.Registry.Add($@"{OfMachine}\command", ("", command));

        // Act
        var verb = ReadVerb();

        // Assert
        verb.Owner.File.Should().Be(file);
        verb.Problems.Select(found => (ReadProblemKind?)found.Kind).Should().Equal(problem is null ? [] : [problem]);
        verb.State.Should().Be(MenuItemState.Enabled, "a broken command is still in the menu");
    }

    [Theory]
    [InlineData("", "ExplorerCommandHandler", true)]
    [InlineData(@"\command", "DelegateExecute", false)]
    [InlineData(@"\DropTarget", "CLSID", false)]
    public void Handler_IsTheOwner_WhateverTheCommandLine(string subKey, string value, bool givesTheText)
    {
        // Arrange
        const string classId = "{11111111-2222-3333-4444-555555555555}";
        _system.WithFile(@"C:\Windows\explorer.exe").WithFile(@"C:\Tools\handler.dll", new FileDetails("Handlers", "Tool Makers", null));
        _system.Registry
            .Add($@"{OfMachine}\command", ("", @"C:\Windows\explorer.exe"))
            .Add(OfMachine + subKey, (value, classId))
            .Add($@"HKLM\Software\Classes\CLSID\{classId}\InprocServer32", ("", @"C:\Tools\handler.dll"));

        // Act
        var verb = ReadVerb();

        // Assert
        verb.HandlerClassId.Should().Be(Guid.Parse(classId));
        verb.IsNamedByCode.Should().Be(givesTheText);
        verb.Owner.Should().Be(new OwnerApp("Handlers", "Tool Makers", @"C:\Tools\handler.dll"));
        verb.Problems.Should().BeEmpty();
    }

    [Fact]
    public void Submenu_BelongsToTheLibraryOfItsText()
    {
        // Arrange
        _system.WithFile(@"C:\Tools\texts.dll", new FileDetails("Toolbox", "Tool Makers", null));
        _system.Registry.Add(OfMachine, ("MUIVerb", @"@C:\Tools\texts.dll,-1"), ("SubCommands", ""));

        // Act
        var verb = ReadVerb();

        // Assert
        verb.OpensSubmenu.Should().BeTrue();
        verb.Owner.Name.Should().Be("Toolbox");
        verb.Problems.Should().BeEmpty();
    }

    [Theory]
    [InlineData(@"\command", "", @"C:\Gone\gone.exe ""%1""", null)]
    [InlineData(@"\command", "DelegateExecute", GoneClass, null)]
    [InlineData(@"\DropTarget", "CLSID", GoneClass, null)]
    [InlineData("", "ExplorerCommandHandler", GoneClass, ReadProblemKind.ClassNotRegistered)] // Windows leaves the whole of it out
    [InlineData("", "CommandStateHandler", GoneClass, ReadProblemKind.ClassNotRegistered)]
    public void SubmenuWithSomethingToRunOfItsOwn_WorksWithoutIt(string subKey, string value, string data, ReadProblemKind? expected)
    {
        // Arrange
        _system.Registry.Add(OfMachine, ("MUIVerb", "Tools"), ("SubCommands", "")).Add(OfMachine + subKey, (value, data));

        // Act
        var verb = ReadVerb();

        // Assert
        verb.OpensSubmenu.Should().BeTrue();
        verb.Problems.Select(problem => (ReadProblemKind?)problem.Kind).Should().Equal(expected is null ? [] : [expected]);
        (Leftovers.ReasonOf(verb) is not null).Should().Be(expected is not null);
    }

    [Theory]
    [InlineData(@"C:\Tools\tool.exe,2", 2)]
    [InlineData(@"C:\Tools\tool.exe, -105", -105)]
    [InlineData("\"C:\\Tools\\tool.exe\",1", 1)]
    [InlineData(@"C:\Tools\tool.exe", 0)]
    [InlineData(@"C:\Gone\gone.ico", 0)]
    public void Icon_IsItsOwn_OrTheProgramsWhenItIsMissing(string stored, int index)
    {
        // Arrange
        AddTool(OfMachine, ("Icon", stored));

        // Act
        var verb = ReadVerb();

        // Assert
        verb.Icon.Should().Be(new ModuleIcon(Program, index));
    }

    [Theory]
    [InlineData("Microsoft® Windows® Operating System")]
    [InlineData("Операційна система Microsoft® Windows®")]
    public void FileOfWindows_IsOfOneApp_InEveryLanguage(string product)
    {
        // Arrange
        _system.WithFile(Program, new FileDetails(product, "Microsoft Corporation", "Tool"));
        AddTool(OfMachine);

        // Act
        var verb = ReadVerb();

        // Assert
        verb.Owner.Name.Should().Be("Windows");
    }

    [Fact]
    public void VerbThatStartsNothing_StaysWithAReason()
    {
        // Arrange
        _system.Registry.Add(OfMachine, ("", "Empty"));

        // Act
        var verb = ReadVerb();

        // Assert
        verb.Problems.Should().Equal(new ReadProblem(ReadProblemKind.NoAction, OfMachine));
    }

    [Fact]
    public void VerbThatMayNotBeRead_StaysWithAReason_AndAnUnknownState()
    {
        // Arrange
        _system.Registry.Deny(OfMachine);

        // Act
        var verb = ReadVerb();

        // Assert
        verb.Name.Should().Be("Tool");
        verb.State.Should().Be(MenuItemState.Unknown);
        verb.Problems.Should().Equal(new ReadProblem(ReadProblemKind.KeyUnreadable, OfMachine));
    }

    [Fact]
    public void CommandLineThatMayNotBeRead_LeavesTheStateKnown()
    {
        // Arrange
        _system.Registry.Add(OfMachine, ("", "Tool")).Deny($@"{OfMachine}\command");

        // Act
        var verb = ReadVerb();

        // Assert
        verb.State.Should().Be(MenuItemState.Enabled);
        verb.Problems.Should().Equal(new ReadProblem(ReadProblemKind.KeyUnreadable, $@"{OfMachine}\command"));
    }

    [Fact]
    public void PlaceThatMayNotBeListed_IsAGap_AndTheOthersAreRead()
    {
        // Arrange
        AddTool(@"HKLM\Software\Classes\Drive\shell\Tool");
        _system.Registry.Deny(@"HKLM\Software\Classes\*\shell");

        // Act
        var catalog = _system.ReadCatalog();

        // Assert
        catalog.Gaps.Should().Equal(new ReadProblem(ReadProblemKind.KeyUnreadable, @"HKLM\Software\Classes\*\shell"));
        catalog.Items.Should().ContainSingle().Which.Places.Should().Equal(MenuPlace.Drive);
    }

    private void AddTool(string key, params (string Name, object Value)[] values) =>
        _system.Registry.Add(key, values).Add($@"{key}\command", ("", $"\"{Program}\" \"%1\""));

    private ShellVerb ReadVerb() => _system.ReadCatalog().Items.Should().ContainSingle().Which.Should().BeOfType<ShellVerb>().Subject;
}
