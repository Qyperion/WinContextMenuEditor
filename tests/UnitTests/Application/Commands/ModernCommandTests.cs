using AwesomeAssertions;

using System.Text;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Commands;

/// <summary>A command in the modern menu, or in both, as the user sees it in the app.</summary>
public class ModernCommandTests
{
    private const string Name = OwnCommand.KeyPrefix + "Tool";

    private static readonly CommandSettings Settings = new()
    {
        Name = "My &tool",
        Line = new CommandLine(@"C:\tool.exe", "50% \"%1\"", AsAdministrator: true),
        Icon = "light.ico",
        SelectionLimit = SelectionLimit.Together,
        Files = new FileFilter(FileFilterKind.Extensions, ".jpg, .png"),
        Modern = new ModernSettings { IconOnDark = "dark.ico", WorkingFolder = "%W", ArgumentsForSeveral = "-all \"%V\"", Separator = " + ", TakenFrom = "*\\shell\\One\nDrive\\shell\\One" },
    };

    private readonly FakeSystem _system = new();

    public ModernCommandTests() => _system.Registry.Add(@"HKCU\Software\Classes").Add(@"HKLM\Software\Classes");

    private CommandReader Reader => new(_system.Registry, _system, _system);

    [Fact]
    public void Duplicate_IsACommandOfItsOwn_BesideTheFirst()
    {
        // Arrange
        Add(CommandMenus.Both, MenuPlace.AllFiles, MenuPlace.Drive);
        var first = _system.ReadCatalog().OwnCommands.Single();
        var settings = Reader.Read(CommandKey.Of(first.Parts))!.Settings;

        // Act
        new ChangeWriter(_system.Registry).Write(new CommandPlanner(_system.Registry).Duplicate(CommandKey.Of(first.Parts), "My &tool (copy)", OwnCommand.KeyPrefix + "Second").Writes);

        // Assert
        var (own, second) = (_system.ReadCatalog().OwnCommands, OwnCommand.KeyPrefix + "Second");
        own.Select(command => command.Name).Should().Equal("My tool", "My tool (copy)");
        own[1].Parts.Should().HaveCount(3).And.AllSatisfy(part => ((IKeyedCommand)part).Key.Name.Should().Be(second));
        var details = Reader.Read(CommandKey.Of(own[1].Parts))!;
        details.Settings.Should().Be(settings with { Name = "My &tool (copy)", Modern = settings.Modern with { TakenFrom = "" } }, "it may become anything, and what the first was made from is not in the menu twice");
        details.Places.Should().Equal(MenuPlace.AllFiles, MenuPlace.Drive);
        Reader.ReadSubmenu(new CommandKey(Place: null, RegistryLocation.ModernMenu))!.Entries.Select(entry => entry.KeyName).Should().Equal(Name, second);
        Reader.Read(CommandKey.Of(first.Parts))!.Settings.Should().Be(settings);
    }

    [Fact]
    public void CommandInBothMenus_IsOne_WithAllThatWasSet()
    {
        // Arrange
        Add(CommandMenus.Both, MenuPlace.AllFiles, MenuPlace.Drive);

        // Act
        var catalog = _system.ReadCatalog();
        var page = CatalogPage.OfOwn(catalog, hidesTurnedOff: false);

        // Assert
        page.Groups.Single().Should().BeOfType<MenuGroup>().Which.Menu.Should().Be(MenuKind.Both);
        var own = page.Groups.Single().Items.Should().ContainSingle().Subject.Should().BeOfType<OwnCommand>().Subject;
        own.Places.Should().Equal(MenuPlace.AllFiles, MenuPlace.Drive);
        own.Parts.Should().HaveCount(3);
        CatalogPage.Of(catalog, ClickTarget.Files, hidesTurnedOff: false).Groups.Cast<MenuGroup>().Select(group => group.Menu).Should().Equal(MenuKind.Modern, MenuKind.Classic);

        var details = Reader.Read(CommandKey.Of(own.Parts))!;
        details.Settings.Should().BeEquivalentTo(Settings with { Line = Settings.Line with { Arguments = "50%% \"%1\"" } }, "Windows wants the percent sign of the classic menu doubled, which means the same");
        details.Places.Should().Equal(MenuPlace.AllFiles, MenuPlace.Drive);
        details.Menus.Should().Be(CommandMenus.Both);
    }

    /// <summary>The classic menu has a single icon for both themes, so it may have the one that the modern menu has for the dark.</summary>
    [Fact]
    public void IconOfTheClassicMenu_StaysItsOwn_UntilTheUserChoosesAnother()
    {
        // Arrange
        Make(new CommandPlanner(_system.Registry).Add(
            new CommandDraft(Settings with { IconInClassic = "dark.ico" }), [MenuPlace.AllFiles], Hive.CurrentUser, Name, CommandMenus.Both));
        var (settings, first) = (Read(), Icons());

        // Act
        Edit(settings with { Name = "Renamed" }, MenuPlace.AllFiles, MenuPlace.Drive);
        var (renamed, second) = (Read(), Icons());
        Edit(renamed with { Icon = "mine.ico", IconInClassic = "" }, MenuPlace.AllFiles, MenuPlace.Drive);

        // Assert
        (settings.Icon, settings.IconInClassic, settings.Modern.IconOnDark).Should().Be(("light.ico", "dark.ico", "dark.ico"));
        first.Should().Equal("dark.ico", "light.ico");
        renamed.Should().Be(settings with { Name = "Renamed" });
        second.Should().Equal("dark.ico", "dark.ico", "light.ico");
        Icons().Should().Equal("mine.ico", "mine.ico", "mine.ico");
        Read().IconInClassic.Should().BeEmpty();

        IReadOnlyList<CommandKey> Keys() => CommandKey.Of(_system.ReadCatalog().OwnCommands.Single().Parts);

        CommandSettings Read() => Reader.Read(Keys())!.Settings;

        List<string?> Icons() => [.. Keys().Select(key => _system.Registry.Read(key.Location)!.Values["Icon"].Text)];

        void Edit(CommandSettings after, params MenuPlace[] places) => Make(new CommandPlanner(_system.Registry).Edit(Keys(), Read(), after, places));
    }

    /// <summary>The file by whose name it starts is empty, and tells nothing but that name.</summary>
    [Theory]
    [InlineData(@"C:\Users\me\AppData\Local\Microsoft\WindowsApps\Microsoft.Paint_8wekyb3d8bbwe\mspaint.exe", null)]
    [InlineData(@"C:\Users\me\AppData\Local\Microsoft\WindowsApps\wt.exe", "wt")]
    [InlineData(@"C:\Tools\Paint\mspaint.exe", "mspaint")]
    public void CommandWithAnAppOfTheStore_IsMadeByTheUser_AndNotByANameOfTheApp(string program, string? owner)
    {
        // Arrange
        _system.WithFile(program);

        // Act
        Make(new CommandPlanner(_system.Registry).Add(new CommandDraft(new CommandSettings { Name = "Paint", Line = new CommandLine(program, "\"%V\"") }), [MenuPlace.AllFiles], Hive.CurrentUser, Name, CommandMenus.Both));

        // Assert
        _system.ReadCatalog().OwnCommands.Single().Parts.Should().HaveCount(2).And.AllSatisfy(part => (part.Owner.Name, part.Owner.File).Should().Be((owner, program)));
    }

    /// <summary>The window has a theme too, and one of the two icons may not be seen in it.</summary>
    [Fact]
    public void IconForEachTheme_IsShownInTheLists_AsInTheModernMenu()
    {
        // Arrange
        _system.WithFile("light.ico").WithFile("dark.ico");
        Add(CommandMenus.Both, MenuPlace.AllFiles);

        // Act
        var (own, entry) = (_system.ReadCatalog().OwnCommands.Single(), Reader.ReadSubmenu(new CommandKey(Place: null, RegistryLocation.ModernMenu))!.Entries.Single());

        // Assert
        var both = new ModuleIcon("light.ico", 0) { OnDark = new ModuleIcon("dark.ico", 0) };
        own.Icon.Should().Be(both);
        entry.Icon.Should().Be(both);
        Reader.FindIcon("light.ico", "dark.ico").Should().Be(both);
        Reader.FindIcon("gone.ico", "dark.ico").Should().Be(both.OnDark);
        Reader.FindIcon("light.ico", "gone.ico").Should().Be(new ModuleIcon("light.ico", 0));
    }

    [Fact]
    public void CommandOfTheModernMenu_IsKeptAsTheUserWroteIt()
    {
        // Arrange
        Add(CommandMenus.Modern, MenuPlace.AllFiles, MenuPlace.ThisPC);

        // Act
        var own = _system.ReadCatalog().OwnCommands.Single();

        // Assert
        own.Menu.Should().Be(MenuKind.Modern);
        own.IsOwn.Should().BeTrue();
        own.Places.Should().Equal([MenuPlace.AllFiles], "the modern menu has no commands of apps for This PC");
        own.Parts.Single().Should().BeOfType<ModernVerb>().Which.Command.Should().Be("\"C:\\tool.exe\" 50% \"%1\"");
        Reader.Read(CommandKey.Of(own.Parts))!.Settings.Should().BeEquivalentTo(Settings);
    }

    [Fact]
    public void ClassicMenu_KeepsToTheExtensions_ButOnlyForFiles()
    {
        // Act
        Add(CommandMenus.Both, MenuPlace.AllFiles, MenuPlace.Directory);

        // Assert
        ConditionIn(MenuPlace.AllFiles).Should().Be("System.FileExtension:=\".jpg\" OR System.FileExtension:=\".png\"");
        ConditionIn(MenuPlace.Directory).Should().BeNull();
        Edit(Settings with { Files = new FileFilter(FileFilterKind.NamePattern, "^a") });
        ConditionIn(MenuPlace.AllFiles).Should().BeNull("it knows no expressions");

        string? ConditionIn(MenuPlace place) =>
            _system.Registry.Read(CommandPlanner.KeyIn(place, Hive.CurrentUser, Name).Location)!.Values.GetValueOrDefault("AppliesTo")?.Text;
    }

    /// <summary>The list of commands says it, and each part of the command as well, whichever menu that is for.</summary>
    [Theory]
    [InlineData(CommandMenus.Both)]
    [InlineData(CommandMenus.Modern)]
    [InlineData(CommandMenus.Classic)]
    public void CommandForSomeExtensions_IsListedForThose_AndNotForAllFiles(CommandMenus menus)
    {
        // Arrange
        var (jpg, png) = (new FileType(".jpg").OwnPlace, new FileType(".png").OwnPlace);
        Add(menus, MenuPlace.AllFiles, MenuPlace.Directory);

        // Act
        var own = _system.ReadCatalog().OwnCommands.Single();
        Edit(Settings with { Files = new FileFilter(FileFilterKind.NamePattern, "^a") });
        var byName = _system.ReadCatalog().OwnCommands.Single();

        // Assert
        own.NarrowedPlaces.Should().BeEquivalentTo([jpg, png, MenuPlace.Directory]);
        own.Parts.SelectMany(part => part.NarrowedPlaces).Should().NotContain(MenuPlace.AllFiles);
        byName.NarrowedPlaces.Should().BeEquivalentTo([MenuPlace.AllFiles, MenuPlace.Directory]);
        byName.Parts.OfType<ModernVerb>().Should().OnlyContain(verb => verb.NamePattern == "^a");
    }

    [Fact]
    public void WhatNobodyHereKnows_SurvivesAnEdit()
    {
        // Arrange
        Add(CommandMenus.Both, MenuPlace.AllFiles);
        _system.Registry.Add(CommandPlanner.ModernKey(Name).Location.ToString(), ("Of the next version", 7)).Add($@"{CommandPlanner.ModernKey(Name).Location}\Inner", ("x", "y"));

        // Act
        Edit(Settings with { Name = "Renamed" });

        // Assert
        var stored = _system.Registry.Read(CommandPlanner.ModernKey(Name).Location)!;
        stored.Values["MUIVerb"].Text.Should().Be("Renamed");
        stored.Values["Of the next version"].Number.Should().Be(7);
        stored.SubKeys.Should().Contain("Inner");
    }

    [Theory]
    [InlineData(LibraryFit.Fits, false)]
    [InlineData(LibraryFit.EmulatedX64, true)]
    public void PackageOfTheApp_IsNoItem_ButItsAbsenceIsAProblem(LibraryFit fit, bool isAsGoodAsAbsent)
    {
        // Arrange
        const string library = @"C:\Own\WinContextMenuEditor.ExplorerCommand.dll";
        Add(CommandMenus.Modern, MenuPlace.AllFiles);
        var before = _system.ReadCatalog().OwnCommands.Single();

        // Act
        _system.WithFile(library).WithPackage(
            new InstalledPackage { FullName = "Own_1", FamilyName = "Own_x", DisplayName = "Own", InstallPath = @"C:\Own", ContentPath = @"C:\Own" },
            File.ReadAllText(RepositoryFiles.PathOf("src/ExplorerCommand/Package/AppxManifest.xml"))).Fits[library] = fit;
        var catalog = _system.ReadCatalog();

        // Assert
        before.Problems.Select(problem => problem.Kind).Should().Contain(ReadProblemKind.NotInModernMenu);
        catalog.Items.OfType<PackagedCommand>().Should().BeEmpty();
        catalog.OwnCommands.Single().Problems.Any(problem => problem.Kind is ReadProblemKind.NotInModernMenu).Should().Be(isAsGoodAsAbsent);
    }

    /// <summary>What is said to be missing is not brought to another computer either.</summary>
    [Theory]
    [InlineData("https://example.com/", null)]
    [InlineData(@"shell:AppsFolder\Some.App_8wekyb3d8bbwe!App", null)]
    [InlineData(@"C:\Work\", null)]
    [InlineData(@"C:\100% ready.docx", null)]
    [InlineData(@"C:\100% gone.docx", @"C:\100% gone.docx")]
    public void WhatIsOnlyOpened_IsMissing_OnlyWhenItIsAFileThatIsNotThere(string program, string? missing)
    {
        // Arrange
        _system.WithFile(@"C:\100% ready.docx");
        Make(new CommandPlanner(_system.Registry).Add(new CommandDraft(new CommandSettings { Name = "Open", Line = new CommandLine(program, "") }), [MenuPlace.AllFiles], Hive.CurrentUser, Name, CommandMenus.Both));

        // Act
        var parts = _system.ReadCatalog().OwnCommands.Single().Parts;

        // Assert
        parts.Should().HaveCount(2).And.AllSatisfy(part => part.Problems.Where(problem => problem.Kind is not ReadProblemKind.NotInModernMenu)
            .Should().Equal(missing is null ? [] : [new ReadProblem(ReadProblemKind.FileMissing, missing)]));
    }

    /// <summary>What the look of the window was before the classic menu had one too.</summary>
    [Fact]
    public void WindowOnlyTheModernMenuKnows_IsShown_AndCanBeTakenBack()
    {
        // Arrange
        Add(CommandMenus.Both, MenuPlace.AllFiles);
        Edit(Settings with { Line = new CommandLine(@"C:\tool.exe", "x") });
        _system.Registry.Add(CommandPlanner.ModernKey(Name).Location.ToString(), ("Window", "Hidden"));

        // Act
        var before = Reader.Read(CommandKey.Of(_system.ReadCatalog().OwnCommands.Single().Parts))!.Settings;
        Edit(before with { Line = before.Line with { Window = CommandWindow.Usual } });

        // Assert
        before.Line.Should().Be(new CommandLine(@"C:\tool.exe", "x", Window: CommandWindow.Hidden));
        _system.Registry.Read(CommandPlanner.ModernKey(Name).Location)!.Values.Should().NotContainKey("Window");
        Reader.Read(CommandKey.Of(_system.ReadCatalog().OwnCommands.Single().Parts))!.Settings.Line.Window.Should().Be(CommandWindow.Usual);
    }

    /// <summary>Once only the classic menu was told so, though the user had said it of the command.</summary>
    [Fact]
    public void CommandNotForTheDesktop_IsSaidToBeSo_OnlyWhenBothMenusKnow()
    {
        // Arrange
        Add(CommandMenus.Both, MenuPlace.AllFiles);
        _system.Registry.Add(CommandPlanner.KeyIn(MenuPlace.AllFiles, Hive.CurrentUser, Name).Location.ToString(), ("OnlyInBrowserWindow", ""));
        var before = SettingsNow();

        // Act
        Edit(before with { Name = "Renamed" });
        var renamed = MarkedKeys();
        Edit(SettingsNow() with { IsOnlyInExplorer = true });
        var (after, marked) = (SettingsNow(), MarkedKeys());
        Edit(after with { IsOnlyInExplorer = false });

        // Assert
        before.IsOnlyInExplorer.Should().BeFalse("the modern menu has it on the desktop");
        renamed.Should().Equal([MenuPlace.AllFiles], "what the user did not change stays");
        after.IsOnlyInExplorer.Should().BeTrue();
        marked.Should().Equal(MenuPlace.AllFiles, null);
        MarkedKeys().Should().BeEmpty();

        CommandSettings SettingsNow() => Reader.Read(CommandKey.Of(_system.ReadCatalog().OwnCommands.Single().Parts))!.Settings;

        IEnumerable<MenuPlace?> MarkedKeys() =>
            [.. CommandPlanner.KeysIn(CommandMenus.Both, [MenuPlace.AllFiles], Hive.CurrentUser, Name).Where(key => _system.Registry.Read(key.Location)!.Values.ContainsKey("OnlyInBrowserWindow")).Select(key => key.Place)];
    }

    /// <summary>The classic menu asks the class of such an entry, the modern one looks for a value of this app.</summary>
    [Theory]
    [InlineData(CommandMenus.Classic)]
    [InlineData(CommandMenus.Modern)]
    public void EntryOfWindowsThatIsOff_IsOffInTheOtherMenu_AndHasItsClassThere_OnceItIsOn(CommandMenus menus)
    {
        // Arrange
        const string classId = "{ABCDEF01-2222-3333-4444-555555555555}";
        _system.Registry.Add($@"HKLM\{RegistryLocation.CommandStore}\Windows.tool", ("ExplorerCommandHandler", classId));
        Make(new CommandPlanner(_system.Registry).Add(new SubmenuDraft(Settings, [new StoreCommandDraft("Windows.tool", "Tool")]), [MenuPlace.AllFiles], Hive.CurrentUser, Name, menus));
        Switch(isOn: false);

        // Act
        var details = Reader.Read(Keys())!;
        Make(new CommandPlanner(_system.Registry).Edit(details.Keys, details.Settings, details.Settings, details.Places, CommandMenus.Both));
        var off = Handlers();
        var areOff = Keys().Select(key => Reader.ReadSubmenu(key)!.Entries.Single().IsOn).ToList();
        Switch(isOn: true);

        // Assert
        areOff.Should().Equal(false, false);
        off[0].Should().Be($"-{classId}", "the classic menu comes first");
        Handlers().Should().Equal(classId, classId);
        Keys().Select(key => Reader.ReadSubmenu(key)!.Entries.Single().IsOn).Should().Equal(true, true);

        IReadOnlyList<CommandKey> Keys() => CommandKey.Of(_system.ReadCatalog().OwnCommands.Single().Parts);

        void Switch(bool isOn) => Make(new CommandPlanner(_system.Registry).SwitchEntry(Keys(), 0, Reader.ReadSubmenu(Keys()[0])!.Entries[0].KeyName, "Tool", isOn));

        List<string?> Handlers() => [.. Keys().Select(key => _system.Registry.Read(key.Location.Child($@"shell\{Reader.ReadSubmenu(key)!.Entries.Single().KeyName}"))!.Values["ExplorerCommandHandler"].Text)];
    }

    [Theory]
    [InlineData(CommandMenus.Classic)]
    [InlineData(CommandMenus.Modern)]
    public void WhatIsOff_StaysOff_InTheMenuItIsTakenTo(CommandMenus menus)
    {
        // Arrange
        Make(new CommandPlanner(_system.Registry).Add(new SubmenuDraft(Settings, [new CommandDraft(Settings with { Name = "On" }), new CommandDraft(Settings with { Name = "Off" })]), [MenuPlace.AllFiles], Hive.CurrentUser, Name, menus));
        var keys = CommandKey.Of(_system.ReadCatalog().OwnCommands.Single().Parts);
        Make(new CommandPlanner(_system.Registry).SwitchEntry(keys, 1, Reader.ReadSubmenu(keys[0])!.Entries[1].KeyName, "Off", isOn: false));

        // Act
        TakeToBothMenus();
        var ofSubmenu = _system.ReadCatalog().OwnCommands.Single();
        Make(_system.PlannerOf(_system.ReadCatalog()).ForSeveral(ChangeKind.Delete, [ofSubmenu]));
        Add(menus, MenuPlace.AllFiles);
        Make(_system.PlannerOf(_system.ReadCatalog()).TurnOff([_system.ReadCatalog().OwnCommands.Single()], "My tool"));
        TakeToBothMenus();

        // Assert
        ofSubmenu.State.Should().Be(MenuItemState.Enabled);
        _system.ReadCatalog().OwnCommands.Single().Parts.Should().HaveCount(2).And.AllSatisfy(part => part.State.Should().Be(MenuItemState.Disabled));

        void TakeToBothMenus()
        {
            var details = Reader.Read(CommandKey.Of(_system.ReadCatalog().OwnCommands.Single().Parts))!;
            Make(new CommandPlanner(_system.Registry).Edit(details.Keys, details.Settings, details.Settings, details.Places, CommandMenus.Both));
            foreach (var key in CommandKey.Of(_system.ReadCatalog().OwnCommands.Single().Parts).Where(_ => details.IsSubmenu))
                Reader.ReadSubmenu(key)!.Entries.Select(entry => entry.IsOn).Should().Equal([true, false], "of {0}", key.Location);
        }
    }

    [Fact]
    public void PlacesOfASubmenu_AreThoseOfTheOneAtTheTop()
    {
        // Arrange
        var inner = new SubmenuDraft(Settings, [new CommandDraft(Settings)]);
        Make(new CommandPlanner(_system.Registry).Add(new SubmenuDraft(Settings, [inner]), [MenuPlace.AllFiles, MenuPlace.Drive], Hive.CurrentUser, Name, CommandMenus.Modern));
        IReadOnlyList<CommandKey> top = [CommandPlanner.ModernKey(Name)];

        // Act & Assert
        Reader.PlacesOf(top).Should().Equal(MenuPlace.AllFiles, MenuPlace.Drive);
        Reader.PlacesOf(Reader.KeysOf(top, Reader.ReadSubmenu(top[0])!.Entries.Single())).Should().Equal(MenuPlace.AllFiles, MenuPlace.Drive);
        Reader.PlacesOf([CommandPlanner.KeyIn(MenuPlace.Directory, Hive.CurrentUser, Name)]).Should().Equal(MenuPlace.Directory);
    }

    [Fact]
    public void CommandThatMayNotBeRead_KeepsNoOtherFromBeingListed()
    {
        // Arrange
        Add(CommandMenus.Modern, MenuPlace.AllFiles);
        _system.Registry.Deny($@"{RegistryLocation.ModernCommands}\{OwnCommand.KeyPrefix}Closed");

        // Act
        var own = _system.ReadCatalog().OwnCommands;

        // Assert
        own.Select(command => (command.Key.Name, command.State)).Should().BeEquivalentTo(new[] { (Name, MenuItemState.Enabled), ($"{OwnCommand.KeyPrefix}Closed", MenuItemState.Unknown) });
    }

    [Fact]
    public void CommandWhoseClassIsBlocked_IsOff_AndComesBackWhenTurnedOn()
    {
        // Arrange
        Add(CommandMenus.Modern, MenuPlace.AllFiles);
        _system.Registry.Add($@"HKCU\{RegistryLocation.BlockedClasses}", (ClassIds.Text(OwnPackage.Class), ""));
        var item = _system.ReadCatalog().OwnCommands.Single();

        // Act
        Make(_system.PlannerOf(_system.ReadCatalog()).TurnOn([item], item.Name));

        // Assert
        item.State.Should().Be(MenuItemState.Disabled);
        _system.ReadCatalog().OwnCommands.Single().State.Should().Be(MenuItemState.Enabled);
    }

    [Fact]
    public void CommandForAllUsers_InTheModernMenuToo_StaysOne()
    {
        // Arrange
        Make(new CommandPlanner(_system.Registry).Add(new CommandDraft(Settings), [MenuPlace.AllFiles], Hive.LocalMachine, Name));
        var keys = CommandKey.Of(_system.ReadCatalog().OwnCommands.Single().Parts);

        // Act
        Make(new CommandPlanner(_system.Registry).Edit(keys, Settings, Settings, [MenuPlace.AllFiles], CommandMenus.Both));

        // Assert
        var own = _system.ReadCatalog().OwnCommands.Should().ContainSingle().Subject;
        own.Menu.Should().Be(MenuKind.Both);
        own.IsOfAllUsers.Should().BeTrue();
        own.NeedsAdministrator.Should().BeFalse("the switch is for this user alone, in either menu");
    }

    [Fact]
    public void Manifest_NamesWhatTheAppNames()
    {
        // Act
        var text = File.ReadAllText(RepositoryFiles.PathOf("src/ExplorerCommand/Package/AppxManifest.xml"));
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var manifest = PackageManifest.Parse(stream);

        // Assert
        text.Should().Contain($"<Identity Name=\"{OwnPackage.Name}\"").And.Contain("Version=\"0.0.0.0\"", "the publish puts the version of the app there");
        text.Should().NotContain(";", "the publish writes the file line by line, and MSBuild takes this sign for the end of one");
        manifest.Classes.Should().ContainSingle().Which.Key.Should().Be(OwnPackage.Class);
        manifest.Classes.Single().Value.File.Should().Be(OwnPackage.Library);
        manifest.Verbs.Select(verb => verb.Verb.Place).Should().BeEquivalentTo(OwnPackage.Places.Except([MenuPlace.DesktopBackground]));
        manifest.Verbs.Should().AllSatisfy(verb => verb.Verb.Id.Should().MatchRegex("^0[A-Za-z0-9]+$", "Windows takes no other signs, and a digit comes first"));
    }

    private void Add(CommandMenus menus, params MenuPlace[] places) =>
        Make(new CommandPlanner(_system.Registry).Add(new CommandDraft(Settings), places, Hive.CurrentUser, Name, menus));

    private void Edit(CommandSettings after)
    {
        var details = Reader.Read(CommandKey.Of(_system.ReadCatalog().OwnCommands.Single().Parts))!;
        Make(new CommandPlanner(_system.Registry).Edit(details.Keys, details.Settings, after, details.Places, details.Menus));
    }

    private void Make(ChangePlan plan) => new ChangeWriter(_system.Registry).Write(plan.Writes);
}
