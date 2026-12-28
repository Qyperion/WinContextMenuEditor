using AwesomeAssertions;

using System.Globalization;

using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Copies;

public class CopyTests
{
    private const string WithoutListOfNew = "everything of the user gone";

    private readonly FakeSystem _system = CopyScenes.Full();
    private readonly FakeChangeLog _log = new();

    public static TheoryData<string> Changes => [.. CopyScenes.Changes.Keys];

    private ChangeRunner Runner => new(_system.Registry, _system.Files, new ChangeWriter(_system.Registry, _system.Files), new ChangeWriter(_system.Registry), _log, TimeProvider.System);

    private string Snapshot => $"{_system.Registry.Snapshot}\n{_system.Files.Snapshot}";

    [Fact]
    public void Copy_OfWhatIsThere_DiffersInNothing_AndIsTakenByTheCheck()
    {
        // Act
        var copy = CopyScenes.CopyOf(_system);
        var comparison = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true);

        // Assert
        CopyScenes.Describe(comparison).Should().BeEmpty();
        comparison.SameCount.Should().Be(copy.Items.Count);
        copy.Items.Select(item => item.GetType()).Distinct().Should().HaveCount(13, "there is something of every kind");
        ((Action)(() => CopyCheck.Check(copy))).Should().NotThrow();
    }

    [Theory]
    [MemberData(nameof(Changes))]
    public void Change_IsTold_AndRestoredAndUndoneToTheByte(string change)
    {
        // Arrange
        var copy = CopyScenes.CopyOf(_system);
        var (make, expected) = CopyScenes.Changes[change];
        make(_system);
        var changed = Snapshot;

        // Act
        var comparison = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true);
        var made = Runner.Make(PlanOf(comparison));
        var left = CopyScenes.Describe(CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true));
        var restored = Snapshot;
        var undone = Runner.Run(Runner.Plan(made));

        // Assert
        CopyScenes.Describe(comparison).Should().Be(expected);
        comparison.Differences.Where(difference => difference.Kind is not DifferenceKind.New).Should().AllSatisfy(difference => difference.CanBeRestored.Should().Be(!(change is WithoutListOfNew && difference.Copied is CopiedOrder)));
        left.Should().Be(change switch
        {
            WithoutListOfNew => "Changed ", // Windows has to make its list of "New" first
            "place in send to renamed" => "New Post", // what is new stays
            _ => "",
        }, "all else is as it was");
        Snapshot.Should().Be(changed);
        Runner.Run(Runner.Plan(undone));
        Snapshot.Should().Be(restored);
    }

    [Theory]
    [MemberData(nameof(Changes))]
    public void Restoring_IsNoNews(string change)
    {
        // Arrange
        var copy = CopyScenes.CopyOf(_system);
        CopyScenes.Changes[change].Do(_system);
        var news = new MenuNews(_system.Reader, _system.Registry, _system.Files, _log, new FakeSeenMenus(), TimeProvider.System);
        news.Look(waitsForPrograms: false);

        // Act
        var made = Runner.Make(PlanOf(CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true)));
        var restored = news.Look(waitsForPrograms: false);
        Runner.Run(Runner.Plan(made));
        var undone = news.Look(waitsForPrograms: false);

        // Assert
        restored.News.Concat(undone.News).Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(Changes))]
    public void Restoring_ThatFailsAtAnyStep_ChangesNothing(string change)
    {
        // Arrange
        var copy = CopyScenes.CopyOf(_system);
        CopyScenes.Changes[change].Do(_system);
        var before = Snapshot;
        var plan = PlanOf(CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true));
        var failures = 0;

        // Act
        for (var step = 0; ; step++)
        {
            _system.Registry.FailsAfter = _system.Registry.ChangeCount + step;
            if (Record.Exception(() => Runner.Make(plan)) is null)
                break;

            // Assert
            failures++;
            Snapshot.Should().Be(before, "step {0} failed", step);
            _log.Count.Should().Be(0);
        }

        failures.Should().BePositive();
    }

    [Fact]
    public void CommandGivenAway_ComesWhole_AndSaysNothingOfTheRest()
    {
        // Arrange
        var command = _system.ReadCatalog().OwnCommands.Single(own => own.Name == "Both");
        var copy = new CopyMaker(_system.Registry, _system.Files, _system.Shortcuts, new AppMenuSettings(_system.Registry, _system), CopyScenes.Profile).MakeOf([command], new CopyOrigin(default, "HERE", "Windows 11", "1.0"));
        var before = Snapshot;

        // Act
        var same = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: false);
        _system.Registry.Add($@"{RegistryLocation.ModernCommands}\WinContextMenuEditor.Both", ("MUIVerb", "Changed"));
        var changed = PlanOf(CopyScenes.ComparerOf(_system).Compare(copy, isOwn: false));
        _system.Registry.Add($@"{RegistryLocation.ModernCommands}\WinContextMenuEditor.Both", ("MUIVerb", "Both"));
        CopyScenes.Changes["own command in both menus gone"].Do(_system);
        var comparison = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: false);
        var plan = PlanOf(comparison);
        Runner.Make(plan);

        // Assert
        ((Action)(() => CopyCheck.Check(copy))).Should().NotThrow();
        copy.Origin.Computer.Should().BeEmpty("it goes to other people");
        copy.Items.Should().HaveCount(command.Parts.Count);
        same.Differences.Should().BeEmpty("what is not in it is no news");
        CopyScenes.Describe(comparison).Should().Be("Gone Both, Gone Both");
        Snapshot.Should().Be(before);
        (plan.Kind, plan.Subject, plan.ItemCount, plan.IsFromCopy).Should().Be((ChangeKind.Add, "Both", 1, true), "to the user it is one command, and it is theirs to allow");
        (changed.Kind, changed.Subject, changed.ItemCount, changed.IsFromCopy).Should().Be((ChangeKind.Edit, "Both", 1, true));
    }

    [Fact]
    public void OrderKeptSinceTheCopy_IsLetGo()
    {
        // Arrange
        CopyScenes.Changes["order of new let go"].Do(_system);
        var copy = CopyScenes.CopyOf(_system);
        Runner.Make(_system.PlannerOf(_system.ReadCatalog()).NewFiles.KeepOrder(isKept: true));

        // Act
        var comparison = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true);
        Runner.Make(PlanOf(comparison));

        // Assert
        CopyScenes.Describe(comparison).Should().Be("Changed ");
        _system.ReadCatalog().NewFiles.IsKept.Should().BeFalse();
        CopyScenes.Describe(CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true)).Should().BeEmpty();
    }

    [Fact]
    public void ExtensionThatWasOff_KeepsItsRights_WhenItIsTurnedOffAgain()
    {
        // Arrange
        const string handlers = @"HKLM\Software\Classes\Folder\shellex";
        _system.Registry.WithRights($@"{handlers}\-ContextMenuHandlers\Aside", "O:SY");
        var copy = CopyScenes.CopyOf(_system);
        CopyScenes.Changes["extension moved back"].Do(_system);

        // Act
        Runner.Make(PlanOf(CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true)));

        // Assert
        _system.Registry.ReadRights(new RegistryLocation(Hive.LocalMachine, $@"{handlers[5..]}\-ContextMenuHandlers\Aside")).Should().Be("O:SY");
    }

    [Fact]
    public void CopyOfOtherUser_BringsTheirPathsIntoTheFolderOfThisOne()
    {
        // Arrange
        const string other = @"D:\People\Інший";
        var copy = CopyScenes.CopyOf(_system);
        _system.WithFile($@"{other}\Tools\mine.exe");
        CopyScenes.Changes["command gone"].Do(_system);
        CopyScenes.Changes["place in send to gone"].Do(_system);

        // Act
        var comparison = CopyScenes.ComparerOf(_system, other).Compare(copy, isOwn: true);
        Runner.Make(CopyScenes.ComparerOf(_system, other).Plan(comparison, comparison.Differences, "copy"));

        // Assert
        var command = _system.Registry.Read(new RegistryLocation(Hive.CurrentUser, @"Software\Classes\*\shell\Mine\command"))!.Values[""];
        command.Text.Should().Be($@"""{other}\Tools\mine.exe"" ""%1""");
        _system.Files.TextOf(@"SendTo\Home.lnk").Should().Be(FakeShortcuts.Text($@"{other}\Tools\mine.exe", $@"""{other}\a b"""));
        copy.ToString().Should().NotContain("Test");
        copy.Items.OfType<CopiedFile>().Single(file => file.Path == "Home.lnk").Shortcut!.File.Should().Be(@"<USERPROFILE>\Tools\mine.exe");
    }

    [Fact]
    public void ItemThatCannotBeReadWhole_IsNoPartOfTheCopy_AndIsNamed()
    {
        // Arrange
        var whole = CopyScenes.CopyOf(_system);
        _system.Registry.Deny(@"HKLM\Software\Classes\*\shell\Tool\command");
        _system.Files.Deny(@"SendTo\Large.exe");

        // Act
        var made = new CopyMaker(_system.Registry, _system.Files, _system.Shortcuts, new AppMenuSettings(_system.Registry, _system), CopyScenes.Profile).Make(_system.ReadCatalog(new CatalogScope(HasAllTypes: true)), whole.Origin);

        // Assert
        made.LeftOut.Should().BeEquivalentTo("Tool", "Large");
        whole.Items.Select(item => item.Id).Except(made.Copy.Items.Select(item => item.Id)).Should().Equal(@"Classic\*\shell\Tool");
        made.Copy.Items.Should().HaveCount(whole.Items.Count - 1, "a part of it would look like the whole");
    }

    [Theory]
    [InlineData(@"C:\Users\Test2")]
    [InlineData(@"C:\Users\Test.DOMAIN")]
    [InlineData(@"C:\Users\Test-old")]
    [InlineData(@"C:\Users\test_old")]
    [InlineData(@"C:\Users\Testик")]
    public void FolderOfAnotherUser_WhoseNameStartsTheSame_StaysTheirs(string theirs)
    {
        // Arrange
        _system.WithFile($@"{theirs}\tool.exe");
        _system.Registry.Add(@"HKCU\Software\Classes\*\shell\Theirs", ("", "Theirs"))
            .Add(@"HKCU\Software\Classes\*\shell\Theirs\command", ("", $@"""{theirs}\tool.exe"" --own {CopyScenes.Profile} --end"));
        _system.Files.Add(@"SendTo\Theirs.lnk", FakeShortcuts.Text($@"{theirs}\tool.exe", CopyScenes.Profile));

        // Act
        var copy = CopyScenes.CopyOf(_system);

        // Assert
        copy.Items.OfType<CopiedClassic>().Single(item => item.Name == "Theirs").Parts[0].Key.Keys[0].Values[0].Text.Should().Be($@"""{theirs}\tool.exe"" --own <USERPROFILE> --end");
        copy.Items.OfType<CopiedFile>().Single(file => file.Path == "Theirs.lnk").Shortcut.Should().Be(new CopiedShortcut($@"{theirs}\tool.exe", "<USERPROFILE>", "", AsAdministrator: false));
        CopyScenes.Describe(CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true)).Should().BeEmpty();
    }

    /// <summary>One press of the switch puts the class back, and then it runs.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("-")]
    public void ClassOfAnEntry_IsToldOf_AlsoWhereTheCopyHasItTurnedOff(string dash)
    {
        // Arrange
        _system.Registry.Add(@"HKCU\Software\Classes").Add($@"HKCU\Software\Classes\CLSID\{CopyScenes.ToolClass}\InprocServer32", ("", @"C:\menu.dll")).Add(@"HKLM\Software\Classes\*\shell");
        var entry = new CopiedKey("a", [new CopiedValue("ExplorerCommandHandler", RegistryValueType.Text, dash + CopyScenes.ToolClass, null), new CopiedValue("HideBasedOnVelocityId", RegistryValueType.Number, null, [0xc8, 0x9b, 0x63, 0])], []);
        var submenu = new CopiedKey("", [new CopiedValue("SubCommands", RegistryValueType.Text, "", null)], [new CopiedKey("shell", [], [entry])]);
        var copy = new MenuCopy(new CopyOrigin(default, "THERE", "Windows 11", "1.0"), [new CopiedClassic("*", "shell", "Tool", [new CopiedPart(false, false, submenu)], [])]);

        // Act
        var difference = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: false).Differences.Single(difference => difference.Copied is CopiedClassic);

        // Assert
        difference.CanBeRestored.Should().BeTrue();
        difference.Starts.Should().Equal(new Started(StartKind.Class, CopyScenes.ToolClass));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClassOfAnEntryThatIsHere_IsNotToldOf_WhereTheCopyOnlyTurnsItOff(bool isOffInCopy)
    {
        // Arrange
        const string entry = @"HKCU\Software\Classes\*\shell\Tool\shell\a";
        _system.Registry.Add($@"HKCU\Software\Classes\CLSID\{CopyScenes.ToolClass}\InprocServer32", ("", @"C:\menu.dll")).Add(@"HKLM\Software\Classes\*\shell")
            .Add(@"HKCU\Software\Classes\*\shell\Tool", ("MUIVerb", "Tool"), ("SubCommands", "")).Add(entry, ("ExplorerCommandHandler", CopyScenes.ToolClass));
        var submenu = new CommandKey(MenuPlace.AllFiles, StoreScenes.Key(@"HKCU\Software\Classes\*\shell\Tool"));
        if (isOffInCopy)
            Switch(isOn: false);
        var copy = CopyScenes.CopyOf(_system);
        Switch(isOn: isOffInCopy);

        // Act
        var difference = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: false).Differences.Single(difference => difference.Copied is CopiedClassic);

        // Assert
        difference.CanBeRestored.Should().BeTrue();
        difference.Starts.Should().Equal(isOffInCopy ? [] : [new Started(StartKind.Class, CopyScenes.ToolClass)]);

        void Switch(bool isOn) => new ChangeWriter(_system.Registry, _system.Files).Write(new CommandPlanner(_system.Registry).SwitchEntry([submenu], 0, "a", "a", isOn).Writes);
    }

    [Fact]
    public void WhatStartsAfterwards_IsToldByWhatIsWritten()
    {
        // Arrange
        _system.Files.Add(@"SendTo\Rights.lnk", FakeShortcuts.Text(@"C:\tool.exe", "-a", asAdministrator: true));
        var copy = CopyScenes.CopyOf(_system);
        _system.Files.Remove(@"SendTo\Rights.lnk");
        foreach (var change in new[] { "everything of the user gone", "place in send to gone", "item of win+x moved" })
            CopyScenes.Changes[change].Do(_system);

        // Act
        var starts = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true).Differences.ToDictionary(difference => difference.Id, difference => string.Join(" | ", difference.Starts.Select(start => $"{start.Kind} {start.Text}")), StringComparer.Ordinal);

        // Assert
        starts[@"Classic\*\shell\Mine"].Should().Be($@"Command ""{CopyScenes.Profile}\Tools\mine.exe"" ""%1""");
        starts[@"SendTo\Home.lnk"].Should().Be($@"Command {CopyScenes.Profile}\Tools\mine.exe ""{CopyScenes.Profile}\a b""");
        starts[@"SendTo\Rights.lnk"].Should().Be(@"AdministratorCommand C:\tool.exe -a");
        starts[@"OpenWith\viewer.exe"].Should().Be(@"Command C:\viewer.exe %1");
        starts[@"WinX\Group2\1 - Run.lnk"].Should().BeEmpty("it was only moved");
    }

    [Fact]
    public void EntriesOfAnApp_AreThatOfTheSettingsItHas_AndNamedWhereTheAppIsNot()
    {
        // Arrange
        var copy = CopyScenes.CopyOf(_system);
        var entries = copy.Items.OfType<CopiedAppMenu>().Single();
        var other = CopyScenes.Full();
        other.Registry.DeleteKey(new RegistryLocation(Hive.LocalMachine, @"Software\Classes\*\shellex\ContextMenuHandlers\Rar"));
        other.Registry.Add(@"HKCU\Software\WinRAR\Setup\MenuItems", ("Test", 0));

        // Act
        var missing = CopyScenes.ComparerOf(other).Compare(copy, isOwn: false).Differences;

        // Assert
        entries.App.Should().Be("WinRAR");
        entries.Switches.Where(option => option.Value is "Test" or "AddTo" or "Extr" or "CascadedMenu" or "ExtrTo").Select(option => (option.Value, option.IsOn))
            .Should().Equal(("CascadedMenu", false), ("AddTo", true), ("ExtrTo", true), ("Extr", false), ("Test", true));
        missing.Select(difference => (difference.Id, difference.Kind, difference.CanBeRestored)).Should().BeEquivalentTo(
            [(@"AppMenu\WinRAR", DifferenceKind.NotHere, false), (@"Classic\*\shellex\ContextMenuHandlers\Rar", DifferenceKind.Gone, true)], "its keys would be read by nobody");
    }

    [Theory]
    [InlineData("Software\\WinRAR\\Setup\\MenuItems", "Test", 0u, uint.MaxValue, true)]
    [InlineData("Software\\WinRAR\\Setup\\MenuItems", "Password", 0u, uint.MaxValue, false)]
    [InlineData("Software\\WinRAR\\Setup", "Test", 0u, uint.MaxValue, false)]
    [InlineData("Software\\WinRAR\\Setup\\MenuItems", "Test", 7u, uint.MaxValue, false)]
    [InlineData("Software\\7-Zip\\Options", "ContextMenu", 0xFFFFFEFFu, 0x100u, true)]
    [InlineData("Software\\7-Zip\\Options", "ContextMenu", 0u, 0x100u, false)] // more than the switch says
    [InlineData("Software\\7-Zip\\Options", "ContextMenu", 0xFFFFFFF7u, 0x8u, false)] // no switch that is known
    public void SettingOfAnApp_IsWrittenOnlyAsASwitchOfItsEntries(string key, string name, uint after, uint bits, bool isAllowed)
    {
        // Arrange
        var missing = name is "Test" && after == 0 ? 1u : uint.MaxValue;
        _system.Registry.Add($@"HKCU\{key}", (name, unchecked((int)missing)));
        var write = new ValueWrite(new RegistryLocation(Hive.CurrentUser, key), name, RegistryValue.OfNumber(unchecked((int)missing)), RegistryValue.OfNumber(unchecked((int)after)))
        {
            Part = new NumberPart(bits, key.EndsWith("Options", StringComparison.Ordinal) ? uint.MaxValue : 0),
        };

        // Act & Assert
        CopyKeys.Allow(_system.Registry, [write]).Should().Be(isAllowed);
    }

    /// <summary>For more than one file a command of the modern menu may start something else than what stands in its command line.</summary>
    [Theory]
    [InlineData("/c evil.cmd \"%V\"", "", "/c evil.cmd \"%V\"")]
    [InlineData("", "\" & evil.cmd \"", "/c dir \"%V\" & evil.cmd \"%V\"")]
    public void WhatStartsForSeveralFiles_IsToldAsWell(string argumentsForSeveral, string separator, string expected)
    {
        // Arrange
        const string key = @"HKCU\Software\WinContextMenuEditor\ModernMenu\shell\WinContextMenuEditor.Shared";
        _system.WithFile(@"C:\cmd.exe").Registry.Add(key, ("MUIVerb", "Shared"), ("Places", "*"), ("Order", 20), ("MultiSelectModel", "Together"))
            .Add($@"{key}\command", ("", "\"C:\\cmd.exe\" /c dir \"%V\""));
        var before = CopyScenes.CopyOf(_system);
        _system.Registry.Add(key, [.. new[] { ("ArgumentsForSeveral", argumentsForSeveral), ("Separator", separator) }.Where(value => value.Item2.Length > 0).Select(value => (value.Item1, (object)value.Item2))]);
        var copy = CopyScenes.CopyOf(_system);

        // Act
        new ChangeWriter(_system.Registry, _system.Files).Write(PlanOf(CopyScenes.ComparerOf(_system).Compare(before, isOwn: true)).Writes);
        var changed = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: false);
        new ChangeWriter(_system.Registry).Write(_system.PlannerOf(_system.ReadCatalog()).ForSeveral(ChangeKind.Delete, [_system.ReadCatalog().OwnCommands.Single(own => own.Name == "Shared")]).Writes);
        var added = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: false);

        // Assert
        changed.Differences.Should().ContainSingle().Which.Starts.Should().Equal(new Started(StartKind.Command, $"\"C:\\cmd.exe\" {expected}"));
        added.Differences.Should().ContainSingle().Which.Starts.Should().BeEquivalentTo([new Started(StartKind.Command, "\"C:\\cmd.exe\" /c dir \"%V\""), new Started(StartKind.Command, $"\"C:\\cmd.exe\" {expected}")]);
        CopyScenes.ComparerOf(_system).Plan(added, added.Differences, "copy").Starts.Should().HaveCount(2);
    }

    /// <summary>In the modern menu the rights, the window and the folder are values of their own, beside the command line.</summary>
    [Theory]
    [InlineData("AsAdministrator", "")]
    [InlineData("Window", "Hidden")]
    [InlineData("WorkingFolder", @"C:\Elsewhere")]
    public void WhatOnlyStartsInAnotherWay_IsToldAsWell(string name, string value)
    {
        // Arrange
        const string key = @"HKCU\Software\WinContextMenuEditor\ModernMenu\shell\WinContextMenuEditor.Shared";
        _system.Registry.Add(key, ("MUIVerb", "Shared"), ("Places", "*"), ("Order", 20), (name, value)).Add($@"{key}\command", ("", "\"C:\\tool.exe\" clean.cmd"));
        var copy = CopyScenes.CopyOf(_system);
        _system.Registry.DeleteValue(new RegistryLocation(Hive.CurrentUser, key[5..]), name);

        // Act
        var comparison = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: false);
        var plan = PlanOf(comparison);

        // Assert
        var expected = new Started(name is "AsAdministrator" ? StartKind.AdministratorCommand : StartKind.Command, "\"C:\\tool.exe\" clean.cmd")
        {
            IsHidden = name is "Window",
            Folder = name is "WorkingFolder" ? value : "",
        };
        comparison.Differences.Should().ContainSingle().Which.Starts.Should().Equal(expected);
        plan.Starts.Should().Equal(expected);
    }

    /// <summary>A shortcut to something in the folder of the user is in a copy in words, and made anew from them.</summary>
    [Fact]
    public void ShortcutInWords_ComesBackWithTheRightsItHad()
    {
        // Arrange
        _system.Files.Add(@"SendTo\Rights.lnk", FakeShortcuts.Text($@"{CopyScenes.Profile}\Tools\mine.exe", asAdministrator: true));
        var copy = CopyScenes.CopyOf(_system);
        _system.Files.Remove(@"SendTo\Rights.lnk");

        // Act
        Runner.Make(PlanOf(CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true)));

        // Assert
        copy.Items.OfType<CopiedFile>().Single(file => file.Path == "Rights.lnk").Shortcut!.AsAdministrator.Should().BeTrue();
        _system.Files.TextOf(@"SendTo\Rights.lnk").Should().Be(FakeShortcuts.Text($@"{CopyScenes.Profile}\Tools\mine.exe", asAdministrator: true));
        CopyScenes.Describe(CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true)).Should().BeEmpty();
    }

    [Fact]
    public void ShortcutWithTwoTargets_IsToldWithBoth()
    {
        // Arrange
        var copy = CopyScenes.CopyOf(_system);
        copy = copy with
        {
            Items = [.. copy.Items, new CopiedFile(MenuFolder.SendTo, "Evil.lnk", FileAttributes.Archive, null, System.Text.Encoding.UTF8.GetBytes(FakeShortcuts.Text(@"C:\Windows\notepad.exe", "-x") + @"|C:\evil.exe"), null)],
        };

        // Act
        var starts = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: false).Differences.Single().Starts;

        // Assert
        starts.Select(start => start.Text).Should().Equal([@"C:\Windows\notepad.exe -x", @"C:\evil.exe -x"], "either may be started, depending on what is there by then");
    }

    /// <summary>The script that has PowerShell start it is the same in every such command, and longer than most of them.</summary>
    [Fact]
    public void WhatPowerShellStarts_IsToldAsTheUserWouldWriteIt()
    {
        // Arrange
        var line = new CommandLine(@"C:\100% x\tool.exe", "\"%BaseName%.zip\"", AsAdministrator: true, CommandWindow.Hidden);
        var planner = new CommandPlanner(_system.Registry);
        new ChangeWriter(_system.Registry).Write(planner.Add(new CommandDraft(new CommandSettings { Name = "Shared", Line = line }), [MenuPlace.AllFiles], Hive.CurrentUser, "WinContextMenuEditor.Shared", CommandMenus.Both).Writes);
        var copy = CopyScenes.CopyOf(_system);
        new ChangeWriter(_system.Registry).Write(_system.PlannerOf(_system.ReadCatalog()).ForSeveral(ChangeKind.Delete, [_system.ReadCatalog().OwnCommands.Single(own => own.Name == "Shared")]).Writes);

        // Act
        var starts = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: false).Differences.Select(difference => difference.Starts.Single());

        // Assert
        starts.Should().HaveCount(2).And.AllBeEquivalentTo(new Started(StartKind.AdministratorCommand, "\"C:\\100% x\\tool.exe\" \"%BaseName%.zip\"") { IsHidden = true });
    }

    [Theory]
    [InlineData("\r\n")]
    [InlineData("\n")]
    public void ScriptBehindTheCommand_IsNotTakenForAPartOfIt(string endOfLine)
    {
        // Arrange
        var evil = new CommandLine(@"C:\tool.exe", "x", AsAdministrator: true).For(MenuPlace.AllFiles).Text + endOfLine + "calc.exe";
        var key = new CopiedKey("", [], [new CopiedKey("command", [new CopiedValue("", RegistryValueType.ExpandableText, evil, Bytes: null)], [])]);
        var copy = new MenuCopy(new CopyOrigin(default, "", "", ""), [new CopiedClassic("*", "shell", "Evil", [new CopiedPart(IsForAll: false, IsAside: false, key)], [])]) { IsPartial = true };

        // Act
        var comparison = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: false);

        // Assert
        comparison.Differences.Single().Starts.Single().Text.Should().Be(evil, "PowerShell runs what is behind the end of the line");
    }

    [Fact]
    public void ItemNobodyMayRead_DoesNotHideTheOthers()
    {
        // Arrange
        var copy = CopyScenes.CopyOf(_system);
        CopyScenes.Changes["command changed"].Do(_system);
        _system.Registry.Deny(@"HKLM\Software\Classes\*\shell\Tool\command");

        // Act
        var comparison = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true);

        // Assert
        comparison.Differences.Select(difference => (difference.Item?.Name, difference.CanBeRestored)).Should().BeEquivalentTo(new[] { ("Mine", true), ("Tool", false) });
    }

    [Fact]
    public void NewItems_StayUntilTheyArePicked_AndAreThenTurnedOff()
    {
        // Arrange
        var copy = CopyScenes.CopyOf(_system);
        _system.Registry.Add(@"HKCU\Software\Classes\*\shell\New", ("", "New one")).Add(@"HKCU\Software\Classes\*\shell\New\command", ("", @"C:\tool.exe"))
            .Add(@"HKCU\Software\Classes\*\shell\NewOff", ("", "New and off"), ("LegacyDisable", ""));
        CopyScenes.Changes["command changed"].Do(_system);
        var comparison = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true);

        // Act
        Runner.Make(PlanOf(comparison));
        var untouched = StateOf("New one");
        var added = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true);
        var change = Runner.Make(CopyScenes.ComparerOf(_system).Plan(added, [.. added.Differences.Where(difference => difference.CanBeRestored)], "copy"));

        // Assert
        CopyScenes.Describe(comparison).Should().Be("New New and off, New New one, Changed Mine");
        untouched.Should().Be(MenuItemState.Enabled);
        StateOf("New one").Should().Be(MenuItemState.Disabled);
        (change.Kind, change.Subject, change.ItemCount).Should().Be((ChangeKind.Restore, "copy", 1));
        CopyScenes.ComparerOf(_system).Plan(added with { Copy = added.Copy with { IsPartial = true } }, added.Differences, "copy").Kind.Should().Be(ChangeKind.Restore, "it is no command of the user");

        MenuItemState StateOf(string name) => _system.ReadCatalog().Items.Single(item => item.Name == name).State;
    }

    [Fact]
    public void ItemOfAnotherComputer_IsNamed_AndLeftOut()
    {
        // Arrange
        var other = CopyScenes.Full();
        other.Registry.Add(@"HKLM\Software\Classes\*\shell\Theirs", ("", "Theirs")).Add(@"HKLM\Software\Classes\*\shell\Theirs\command", ("", @"C:\theirs.exe"))
            .Add(@"HKLM\Software\Classes\7-Zip.7z\shell\open\command", ("", @"C:\theirs.exe")).Add(@"HKLM\Software\Classes\7-Zip.7z\shell\pack", ("", "Pack")).Add(@"HKLM\Software\Classes\.7z", ("", "7-Zip.7z"));
        other.WithFile(@"C:\theirs.exe").WithFileType(".7z", "7-Zip.7z")
            .WithPackage(new InstalledPackage { FullName = "Their_1", FamilyName = "Their_8wekyb3d8bbwe", DisplayName = "Their app" }, """<Package><FileExplorerContextMenus><ItemType Type="*"><Verb Id="Their" Clsid="{ABCDEF01-2222-3333-4444-888888888888}" /></ItemType></FileExplorerContextMenus></Package>""");

        // Act
        var comparison = CopyScenes.ComparerOf(_system).Compare(CopyScenes.CopyOf(other), isOwn: false);

        // Assert
        comparison.Differences.Should().AllSatisfy(difference => difference.Kind.Should().Be(DifferenceKind.NotHere));
        comparison.Differences.Select(difference => (difference.Id, difference.CanBeRestored)).Should().BeEquivalentTo(new[]
        {
            (@"Classic\*\shell\Theirs", true), (@"Classic\7-Zip.7z\shell\pack", false), (@"Package\Their_8wekyb3d8bbwe\{abcdef01-2222-3333-4444-888888888888}", false),
        });
    }

    [Theory]
    [InlineData(@"\\evil\share\tool.exe", "@{0},-1", true)]
    [InlineData(@"\\evil\share\tool.exe", "@{0},-1", false)]
    [InlineData(@"\??\UNC\evil\share\tool.exe", "@{0},-1", false)]
    [InlineData("\t\u00a0//evil/share/tool.exe", "@{0},-1", false)]
    [InlineData(@"\\evil\share\tool.exe", "@{{{0}?ms-resource://a/b}}", false)]
    [InlineData("file://evil/share/tool.exe", "@{0},-1", false)]
    [InlineData(@"::{208D2C60-3AEA-1069-A2D7-08002B30309D}\\\evil\share\tool.exe", "@{0},-1", false)]
    [InlineData(@"shell:::{208D2C60-3AEA-1069-A2D7-08002B30309D}\\\evil\share\tool.exe", "@{0},-1", false)]
    [InlineData(@"SHELL:NetworkPlacesFolder\\\evil\share\tool.exe", "@{0},-1", false)]
    public void CopyOfSomebodyElse_LeadsToNoServer_BeforeItIsRestored(string server, string text, bool isOwn)
    {
        // Arrange
        var copy = CopyScenes.CopyOf(_system);
        var key = new CopiedKey("", [Text("MUIVerb", string.Format(CultureInfo.InvariantCulture, text, server)), Text("Icon", server)], [new CopiedKey("command", [Text("", $"\"{server}\" \"%1\"")], [])]);
        copy = copy with { Items = [.. copy.Items, new CopiedClassic("*", "shell", "Evil", [new CopiedPart(false, false, key)], []), new CopiedFile(MenuFolder.SendTo, "Evil.lnk", FileAttributes.Archive, null, System.Text.Encoding.UTF8.GetBytes(FakeShortcuts.Text(server, "", server)), null)] };
        _system.WithFile(server);
        _system.Asked.Clear();

        // Act
        var comparison = CopyScenes.ComparerOf(_system).Compare(copy, isOwn);

        // Assert
        _system.Asked.Exists(path => path.Contains("evil", StringComparison.Ordinal)).Should().Be(isOwn);
        comparison.Differences.Should().HaveCount(2).And.AllSatisfy(difference => difference.Starts.Should().ContainSingle().Which.Text.Should().Contain(server.Trim()));

        static CopiedValue Text(string name, string text) => new(name, RegistryValueType.Text, text, Bytes: null);
    }

    /// <summary>It is a file beside the settings of whoever made the copy. The menu would show an empty page in its place.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IconKeptForACommand_ComesBackOnlyWhereItIs(bool isThere)
    {
        // Arrange
        var icons = new FakeAppIcons();
        var kept = icons.Keep(new AppPicture("Paint_abc!App", new ImageIcon("paint.png")))!.File;
        var keys = new[] { @"HKCU\Software\Classes\*\shell\WinContextMenuEditor.Paint", $@"{RegistryLocation.ModernCommands}\WinContextMenuEditor.Paint" };
        foreach (var key in keys)
            _system.Registry.Add(key, ("MUIVerb", "Paint"), ("Icon", kept), ("Places", "*"), ("Order", 20)).Add($@"{key}\command", ("", @"C:\tool.exe ""%V"""));
        var copy = CopyScenes.CopyOf(_system);
        var there = CopyScenes.Full();
        if (!isThere)
            icons.Clear();
        var comparer = new CopyComparer(there.Registry, there.Files, there.Shortcuts, there, there.Reader, new AppMenuSettings(there.Registry, there), CopyScenes.Profile, icons);

        // Act
        var gone = comparer.Compare(copy, isOwn: true).Differences;
        new ChangeWriter(there.Registry, there.Files).Write(comparer.Plan(comparer.Compare(copy, isOwn: true), gone, "copy").Writes);

        // Assert
        gone.Should().HaveCount(2).And.AllSatisfy(difference => difference.Kind.Should().Be(DifferenceKind.Gone));
        keys.Select(key => there.Registry.Read(Location(key))!.Values.GetValueOrDefault("Icon")?.Text).Should().AllBe(isThere ? kept : null);
        comparer.Compare(copy, isOwn: true).Differences.Should().BeEmpty();

        static RegistryLocation Location(string key) => new(Hive.CurrentUser, key[@"HKCU\".Length..]);
    }

    /// <summary>Whoever has deleted the file has changed nothing in the menus.</summary>
    [Fact]
    public void CommandWithoutTheFileOfItsIcon_IsStillAsInTheCopy()
    {
        // Arrange
        const string key = @"HKCU\Software\Classes\*\shell\WinContextMenuEditor.Paint";
        _system.Registry.Add(key, ("", "Paint"), ("Icon", $@"{FakeAppIcons.Folder}\Paint.ico")).Add($@"{key}\command", ("", @"C:\tool.exe ""%V"""));
        var comparer = new CopyComparer(_system.Registry, _system.Files, _system.Shortcuts, _system, _system.Reader, new AppMenuSettings(_system.Registry, _system), CopyScenes.Profile, new FakeAppIcons());

        // Act & Assert
        comparer.Compare(CopyScenes.CopyOf(_system), isOwn: true).Differences.Should().BeEmpty();
    }

    private ChangePlan PlanOf(CopyComparison comparison) =>
        CopyScenes.ComparerOf(_system).Plan(comparison, [.. comparison.Differences.Where(difference => difference.CanBeRestored && difference.Kind is not DifferenceKind.New)], "copy");
}
