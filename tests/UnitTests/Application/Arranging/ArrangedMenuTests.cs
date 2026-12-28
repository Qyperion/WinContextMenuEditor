using AwesomeAssertions;

using WinContextMenuEditor.Application.Advice;
using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Clicked;
using WinContextMenuEditor.Application.Export;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Arranging;

/// <summary>The modern menu that the user can arrange in the settings of Windows, as it was measured on the real one.</summary>
public class ArrangedMenuTests
{
    private const string Rotation = "{FFE2A43C-56B9-4BF5-9A79-CC6D4285608A}";

    private readonly FakeChangeLog _log = new();

    /// <summary>What a value of the user may be that is no number to Windows.</summary>
    public static TheoryData<string> Broken => ["a text", "a long number", "no bytes"];

    private static RegistryValue BrokenValue(string which) => which switch
    {
        "a text" => RegistryValue.OfText("1"),
        "a long number" => new RegistryValue(RegistryValueType.LargeNumber, [1, 0, 0, 0, 0, 0, 0, 0]),
        _ => new RegistryValue(RegistryValueType.Number, []),
    };

    [Fact]
    public void WhereTheMenuHasNotOpened_NothingOfItIsSeen_AndNothingIsWritten()
    {
        // Arrange
        var system = ArrangedScenes.Installed().WithApps().WithOwnPackage();
        system.Registry.Add($@"{ArrangedScenes.Store}\Windows.ModernShareFlyout")
            .Add($@"{ArrangedScenes.User}\extensions\{ArrangedScenes.OwnFamily}", ("Enabled", 1)); // this app writes that before Windows has the menu

        // Act
        var catalog = system.ReadCatalog();
        var planner = system.PlannerOf(catalog);
        var plans = new[] { planner.Switch(MenuSwitch.ShowMore, isOn: true), planner.Place(CommandOf(catalog, "One"), isInMainMenu: true), planner.PlaceOwnCommands(ArrangedScenes.OwnFamily, isInMainMenu: false) };

        // Assert
        catalog.Arrangement.Should().BeNull();
        catalog.Items.Should().NotContain(item => item is SwitchedCommand).And.ContainSingle(item => item is SystemCommand);
        catalog.Items.OfType<PackagedCommand>().Should().HaveCount(3).And.AllSatisfy(command => command.ArrangedIn.Should().BeNull());
        plans.Should().AllSatisfy(plan => plan.Writes.Should().BeEmpty());
    }

    [Fact]
    public void CommandsOfWindows_AreItemsOfTheModernMenu_EachWhereWindowsHasIt()
    {
        // Arrange
        var system = ArrangedScenes.Live();
        system.WithText("@shell32.dll,-30312", "На&діслати").WithText(OnPage("CS"), "Створити ярлик").WithText("@appwiz.cpl,-2200", "Інакше");

        // Act
        var catalog = system.ReadCatalog();

        // Assert
        catalog.Items.OfType<SwitchedCommand>().Select(item => (item.Name, item.State, string.Join(' ', item.Targets))).Should().Equal(
            ("Надіслати", MenuItemState.Disabled, "Files Folders Libraries"), (@"verbs\print", MenuItemState.Disabled, "Files"),
            ("Створити ярлик", MenuItemState.Disabled, "Files Folders Drives ThisPC RecycleBin Libraries"),
            (@"verbs\copyaspath", MenuItemState.Enabled, "Files Folders"), (@"verbs\rotate90", MenuItemState.Disabled, "Files"));
        catalog.Items.Should().AllSatisfy(item =>
        {
            (item.Menu, item.Owner.IsWindows, item.NeedsAdministrator, item.Lock, item.CanBeDeleted, item.MayBeBlocked).Should().Be((MenuKind.Modern, true, false, null, false, false));
            PickedItems.Allows(item).Should().BeTrue();
            ListedItem.Of(item).Registered.Should().StartWith($@"{ArrangedScenes.User}\verbs\");
        });
        CatalogPage.ByApp(catalog, hidesTurnedOff: false).Groups.Should().ContainSingle().Which.Items.Should().HaveCount(5);
        CatalogPage.Of(catalog, SearchQuery.Parse(@"verbs\copyaspath")!, hidesTurnedOff: false).Count.Should().Be(1);
        CatalogPage.OfAll(catalog).Count.Should().Be(5);
    }

    [Theory]
    [InlineData("sendto", null, null, false, false)]
    [InlineData("copyaspath", null, null, true, false)]
    [InlineData("sendto", null, 1, true, false)]
    [InlineData("copyaspath", null, 0, false, false)]
    [InlineData("sendto", 1, 0, true, true)]
    [InlineData("sendto", 2, null, true, true)] // measured: any number but zero is on
    [InlineData("copyaspath", 0, 1, false, true)]
    [InlineData("copyaspath", -1, 0, true, true)]
    public void Command_IsOn_ByTheUser_ElseByWhatIsSetForAll_ElseByWindows(string verb, int? ofUser, int? ofAll, bool isOn, bool isSet)
    {
        // Arrange
        var system = new FakeSystem();
        system.Registry.Add($@"{ArrangedScenes.Folder}\DefaultState").Add($@"{ArrangedScenes.User}\verbs\{verb}"); // a key without a value says nothing
        if (ofUser is { } user)
            system.Registry.Add($@"{ArrangedScenes.User}\verbs\{verb}", ("Enabled", user));
        if (ofAll is { } all)
            system.Registry.Add($@"{ArrangedScenes.ForAll}\verbs\{verb}", ("DefaultEnabled", all));

        // Act
        var item = Command(system.ReadCatalog(), verb);

        // Assert
        (item.State, item.Problems.Count).Should().Be((isOn ? MenuItemState.Enabled : MenuItemState.Disabled, 0));
        if (!isOn)
            item.DisableMarks.Should().ContainSingle().Which.Should().Match<DisableMark>(mark => mark.Kind == (isSet ? DisableMarkKind.SwitchedOff : DisableMarkKind.OffByDefault) && mark.Key.Hive == (isSet ? Hive.CurrentUser : Hive.LocalMachine));
    }

    [Theory]
    [MemberData(nameof(Broken))]
    public void ValueThatIsNoNumber_CountsForNothing_IsAProblem_AndIsPutRight(string which)
    {
        // Arrange
        var system = ArrangedScenes.Live();
        system.Registry.Add($@"{ArrangedScenes.User}\verbs\sendto", ("Enabled", BrokenValue(which)));
        var catalog = system.ReadCatalog();
        var item = Command(catalog, "sendto");

        // Act
        var change = Runner(system).Make(system.PlannerOf(catalog).TurnOn([item], item.Name));
        var isOn = Command(system.ReadCatalog(), "sendto");
        Runner(system).Run(Runner(system).Plan(change));
        var undone = Command(system.ReadCatalog(), "sendto");

        // Assert
        (item.State, item.Problems.Single().Kind).Should().Be((MenuItemState.Disabled, ReadProblemKind.BrokenSwitch));
        (isOn.State, isOn.Problems.Count, change.CanBeUndone).Should().Be((MenuItemState.Enabled, 0, true));
        (undone.State, undone.Problems.Count).Should().Be((MenuItemState.Disabled, 0), "it is off again, but the menu still opens");
        system.ValueOf($@"{ArrangedScenes.User}\verbs\sendto").Should().BeNull();
    }

    [Fact]
    public void Switch_WritesWhatThePageOfWindowsWrites()
    {
        // Arrange
        var system = ArrangedScenes.Live();
        var catalog = system.ReadCatalog();

        // Act
        var on = system.PlannerOf(catalog).TurnOn([Command(catalog, "sendto")], "Send to");
        var off = system.PlannerOf(catalog).TurnOff([Command(catalog, "copyaspath")], "Copy as path");

        // Assert
        on.Writes.OfType<ValueWrite>().Should().Equal(new ValueWrite(ArrangedScenes.Key($@"{ArrangedScenes.User}\verbs\sendto"), "Enabled", Before: null, RegistryValue.OfNumber(1)));
        off.Writes.OfType<ValueWrite>().Should().Equal(new ValueWrite(ArrangedScenes.Key($@"{ArrangedScenes.User}\verbs\copyaspath"), "Enabled", Before: null, RegistryValue.OfNumber(0)));
        (on.NeedsAdministrator, off.NeedsAdministrator).Should().Be((false, false));
        Runner(system).Make(on).RestartNeedIn(catalog).Should().Be(RestartNeed.None);
    }

    [Fact]
    public void SwitchOfTheUser_IsPutBack_ThoughItsKeyIsGoneMeanwhile()
    {
        // Arrange
        var system = ArrangedScenes.Live();
        system.Registry.Add($@"{ArrangedScenes.User}\verbs\copyaspath", ("Enabled", 0));
        var catalog = system.ReadCatalog();
        var change = Runner(system).Make(system.PlannerOf(catalog).TurnOn([Command(catalog, "copyaspath")], "Copy as path"));
        system.Registry.DeleteKey(ArrangedScenes.Key($@"{ArrangedScenes.User}\verbs\copyaspath"));

        // Act
        Runner(system).Run(Runner(system).Plan(change));

        // Assert
        Command(system.ReadCatalog(), "copyaspath").State.Should().Be(MenuItemState.Disabled, "the user had it off");
    }

    [Fact]
    public void CommandsThatOnlyTheOlderMenuHas_AreNeitherListedHere_NorSuggested()
    {
        // Arrange
        var system = ArrangedScenes.Live().WithStoreCommands();

        // Act
        var catalog = system.ReadCatalog();

        // Assert
        catalog.Items.OfType<SystemCommand>().Select(item => item.Key.Name).Should().Equal("Windows.ModernShare");
        Adviser.In(catalog, isAtWork: false).Select(advice => advice.Known.Id).Should().Equal(["Share"], "nobody is to give the rights of an administrator for what is in no menu");
    }

    [Theory]
    [InlineData(@"C:\a.txt", "sendto print link copyaspath")]
    [InlineData(@"C:\a.png", "sendto print link copyaspath rotate90")]
    [InlineData(@"C:\a.jxr", "sendto link copyaspath rotate90")]
    [InlineData(@"C:\a.webp", "sendto link copyaspath")] // measured: the extension is registered, but adds nothing there
    [InlineData(@"C:\a.GIF", "sendto link copyaspath")]
    [InlineData(@"C:\a.emf", "sendto link copyaspath")]
    [InlineData(@"C:\a.bin", "sendto link copyaspath")]
    [InlineData(@"C:\a.lnk", "sendto link copyaspath")]
    [InlineData(@"C:\Folder", "sendto link copyaspath")]
    [InlineData(@"C:\", "link")]
    [InlineData(@"C:\Documents.library-ms", "sendto link")]
    public void MenuOfAThing_HasTheCommandsThatAreCertain(string path, string expected)
    {
        // Arrange
        var system = WithTypes(ArrangedScenes.Live());
        var thing = path.EndsWith(".lnk", StringComparison.Ordinal) ? ClickedThings.ByName(path) with { LeadsTo = ClickedThings.ByName(@"C:\a.png") } : ClickedThings.ByName(path);

        // Act
        var menu = system.ReadCatalog(new CatalogScope(Clicked: thing)).Clicked!;

        // Assert
        string.Join(' ', menu.Items.Select(entry => entry.Item).OfType<SwitchedCommand>().Select(item => item.Key.Name)).Should().Be(expected);
        menu.OfTarget.Should().NotContain(entry => entry.Item is SwitchedCommand, "nobody has seen what Windows adds of these");
    }

    [Theory]
    [InlineData(".txt", "print")]
    [InlineData(".png", "print rotate90")]
    [InlineData(".bin", "")]
    [InlineData(".gif", "")]
    [InlineData("image", "print rotate90")]
    [InlineData("Directory.Image", "")]
    public void PageOfAType_HasTheCommandsThatOnlySomeTypesHave(string type, string expected)
    {
        // Arrange
        var system = WithTypes(ArrangedScenes.Live());

        // Act
        var page = CatalogPage.OfType(system.ReadCatalog(new CatalogScope(new FileType(type))), hidesTurnedOff: false);

        // Assert
        string.Join(' ', page.Groups.SelectMany(group => group.Items).OfType<SwitchedCommand>().Select(item => item.Key.Name)).Should().Be(expected);
    }

    [Fact]
    public void Print_IsNotSaidToBeThere_WhereTheCommandOfTheTypeIsOff()
    {
        // Arrange
        var system = WithTypes(ArrangedScenes.Live());
        system.Registry.Add(@"HKLM\Software\Classes\Text\shell\print", ("LegacyDisable", ""));

        // Act
        var catalog = system.ReadCatalog(new CatalogScope(new FileType(".txt")));

        // Assert
        catalog.Type!.Has(Command(catalog, "print")).Should().BeFalse();
    }

    [Fact]
    public void Switches_AreNeverNews_NorSuggested()
    {
        // Arrange
        var system = ArrangedScenes.Installed().WithApps();
        var news = new MenuNews(system.Reader, system.Registry, system.Files, _log, new FakeSeenMenus(), TimeProvider.System);
        news.Look(waitsForPrograms: false);
        List<NewsEntry> told = [];

        // Act
        system.Registry.Add($@"{ArrangedScenes.Folder}\DefaultState"); // Windows brings the menu
        Look();
        system.Registry.Add($@"{ArrangedScenes.User}\verbs\sendto", ("Enabled", 0)).Add($@"{ArrangedScenes.User}\verbs\copyaspath", ("Enabled", 0));
        Look();
        system.Registry.Add($@"{ArrangedScenes.User}\verbs\sendto", ("Enabled", 1)).Add($@"{ArrangedScenes.User}\verbs\copyaspath", ("Enabled", 1)).Add($@"{ArrangedScenes.User}\extensions\{ArrangedScenes.Family}", ("Enabled", 1));
        Look();
        var catalog = system.ReadCatalog();

        // Assert
        told.Should().BeEmpty();
        Adviser.In(catalog, isAtWork: false).Should().BeEmpty();
        MenuNews.ById(catalog).Should().HaveCount(3, "the commands of the apps are watched as before");

        void Look() => told.AddRange(news.Look(waitsForPrograms: false).News);
    }

    [Theory]
    [InlineData(null, null, null, null, ArrangedPlace.Submenu)]
    [InlineData(null, null, null, 0, ArrangedPlace.Nowhere)]
    [InlineData(1, null, null, 0, ArrangedPlace.MainMenu)]
    [InlineData(0, 1, 1, null, ArrangedPlace.Submenu)]
    [InlineData(null, 1, null, null, ArrangedPlace.MainMenu)]
    [InlineData(null, null, 1, null, ArrangedPlace.MainMenu)] // Windows itself puts some there
    [InlineData(null, 1, 0, null, ArrangedPlace.Submenu)]
    public void CommandOfAnApp_StandsWhereWindowsPutsIt(int? ofUser, int? ofAll, int? ofWindows, int? submenu, ArrangedPlace expected)
    {
        // Arrange
        var system = ArrangedScenes.Live().WithApps();
        Add($@"{ArrangedScenes.User}\extensions\{ArrangedScenes.Family.ToUpperInvariant()}", "Enabled", ofUser); // in any letter case
        Add($@"{ArrangedScenes.ForAll}\extensions\{ArrangedScenes.Family}", "DefaultEnabled", ofAll);
        Add($@"{ArrangedScenes.Folder}\DefaultState\extensions\{ArrangedScenes.Family}", "Enabled", ofWindows);
        Add($@"{ArrangedScenes.User}\ShowExtensions", "Enabled", submenu);

        // Act
        var item = CommandOf(system.ReadCatalog(), "One");

        // Assert
        (item.ArrangedIn, item.State).Should().Be((expected, MenuItemState.Enabled), "nobody has turned it off");

        void Add(string key, string name, int? value)
        {
            if (value is { } number)
                system.Registry.Add(key, (name, number));
        }
    }

    [Fact]
    public void Place_IsThatOfAllCommandsOfThePackage_AndOfNoOther()
    {
        // Arrange
        var system = ArrangedScenes.Live().WithApps();
        var (catalog, before) = (system.ReadCatalog(), system.Registry.Snapshot);

        // Act
        var plan = system.PlannerOf(catalog).Place(CommandOf(catalog, "Two"), isInMainMenu: true);
        var change = Runner(system).Make(plan);
        var placed = system.ReadCatalog().Items.OfType<PackagedCommand>().Select(command => (command.Name, command.ArrangedIn)).ToList();
        var single = system.PlannerOf(catalog).Place(CommandOf(catalog, "Three"), isInMainMenu: true);
        var back = system.PlannerOf(catalog).Place(CommandOf(catalog, "Two"), isInMainMenu: false);
        Runner(system).Run(Runner(system).Plan(change));

        // Assert
        catalog.OthersOfPackage(CommandOf(catalog, "Two")).Select(command => command.Name).Should().Equal("One");
        placed.Should().BeEquivalentTo(new[] { ("One", ArrangedPlace.MainMenu), ("Two", ArrangedPlace.MainMenu), ("Three", (ArrangedPlace?)ArrangedPlace.Submenu) });
        (plan.Kind, plan.Subject, plan.ItemCount).Should().Be((ChangeKind.PutIntoMainMenu, "Tool", 2));
        (single.Subject, back.Kind).Should().Be(("Three", ChangeKind.PutUnderExtensions));
        back.Writes.OfType<ValueWrite>().Single().After.Should().Be(RegistryValue.OfNumber(0), "Windows never takes a value away either");
        system.Registry.Snapshot.Should().Be(before);
    }

    [Fact]
    public void BrokenPlace_IsAProblemOfTheCommand_ThatItsSwitchDoesNotMend_ButItsPlaceDoes()
    {
        // Arrange
        var system = ArrangedScenes.Live().WithApps();
        system.Registry.Add($@"{ArrangedScenes.User}\extensions\{ArrangedScenes.Family}", ("Enabled", "1"));
        var catalog = system.ReadCatalog();

        // Act
        Runner(system).Make(system.PlannerOf(catalog).TurnOff([CommandOf(catalog, "One")], "One"));
        var off = system.ReadCatalog();
        Runner(system).Make(system.PlannerOf(off).TurnOn([CommandOf(off, "One")], "One"));
        var switched = CommandOf(system.ReadCatalog(), "One").Problems;
        Runner(system).Make(system.PlannerOf(catalog).Place(CommandOf(catalog, "One"), isInMainMenu: false));

        // Assert
        CommandOf(catalog, "One").Problems.Should().Equal(new ReadProblem(ReadProblemKind.BrokenPlace, $@"{ArrangedScenes.User}\extensions\{ArrangedScenes.Family}"));
        switched.Should().ContainSingle();
        CommandOf(system.ReadCatalog(), "One").Problems.Should().BeEmpty();
        system.ValueOf($@"{ArrangedScenes.User}\extensions\{ArrangedScenes.Family}").Should().Be(RegistryValue.OfNumber(0));
    }

    [Theory]
    [InlineData("ShowExtensions", "ShowExtensions", null)]
    [InlineData(@"verbs\sendto", "Надіслати", "Надіслати")]
    [InlineData($@"extensions\{ArrangedScenes.Family}", "Tool", "Tool")]
    [InlineData($@"extensions\{ArrangedScenes.OwnFamily}", "", null)]
    public void WhateverKeepsTheMenuFromOpening_IsNamed_AndPutRightWithoutMovingIt(string name, string subject, string? shown)
    {
        // Arrange
        var system = ArrangedScenes.Live().WithApps().WithOwnPackage().WithText("@shell32.dll,-30312", "Надіслати");
        var before = system.ReadCatalog().Arrangement!;
        system.Registry.Add($@"{ArrangedScenes.User}\{name}", ("Enabled", "1"));
        var catalog = system.ReadCatalog();

        // Act
        var broken = catalog.BrokenIn(catalog.Arrangement!).Should().ContainSingle().Subject;
        var change = Runner(system).Make(system.PlannerOf(catalog).PutRight(broken.Switch));
        var after = system.ReadCatalog();
        Runner(system).Run(Runner(system).Plan(change));
        var undone = system.ReadCatalog();

        // Assert
        (broken.Switch.Name, broken.Name, broken.Problem.Detail).Should().Be((name, shown, $@"{ArrangedScenes.User}\{name}"));
        (change.Kind, change.Subject, change.ItemCount, change.RestartNeedIn(catalog)).Should().Be((ChangeKind.PutRight, subject, 1, RestartNeed.None));
        after.Arrangement!.IsSameAs(before).Should().BeTrue("nobody has chosen anything by that");
        after.BrokenIn(after.Arrangement!).Should().BeEmpty();
        undone.BrokenIn(undone.Arrangement!).Should().BeEmpty("the way back does not lead to a menu that does not open");
        change.CanBeUndone.Should().BeFalse("nothing comes of it");
        system.PlannerOf(after).PutRight(broken.Switch).Writes.Should().BeEmpty();
    }

    [Fact]
    public void BrokenPlaceOfTheOwnCommands_IsAProblemOfEachOfThem()
    {
        // Arrange
        var system = ArrangedScenes.Live().WithOwnPackage();
        system.Registry.Add($@"HKCU\{RegistryLocation.ModernCommands.Path}\{OwnCommand.KeyPrefix}Mine", ("MUIVerb", "Mine"), ("Places", "*"), ("", ""))
            .Add($@"{ArrangedScenes.User}\extensions\{ArrangedScenes.OwnFamily}", ("Enabled", "1"));

        // Act
        var catalog = system.ReadCatalog();

        // Assert
        var expected = new ReadProblem(ReadProblemKind.BrokenPlace, $@"{ArrangedScenes.User}\extensions\{ArrangedScenes.OwnFamily}");
        catalog.Arrangement!.OwnCommands!.Problem.Should().Be(expected);
        catalog.OwnCommands.Should().ContainSingle().Which.Problems.Should().Contain(expected);
    }

    /// <summary>Measured: with the family of an app that is not here as a text the modern menu opens as ever.</summary>
    [Fact]
    public void BrokenPlaceOfAnAppThatIsGone_IsNoProblem()
    {
        // Arrange
        var system = ArrangedScenes.Live().WithApps();
        system.Registry.Add($@"{ArrangedScenes.User}\extensions\Gone.App_0123456789abc", ("Enabled", "1")).Add($@"{ArrangedScenes.User}\extensions\{ArrangedScenes.OwnFamily}", ("Enabled", "1"));

        // Act
        var catalog = system.ReadCatalog();

        // Assert
        catalog.BrokenIn(catalog.Arrangement!).Should().BeEmpty();
    }

    [Theory]
    [InlineData("the menu is opened", @"DefaultState\extensions", null, false)]
    [InlineData("the menu counts its tip", "Preferences", "CustomizeMenuTipSessionCount", false)]
    [InlineData("a switch of the menu", @"Preferences\ShowMore", "Enabled", true)]
    [InlineData("a command of Windows", @"Preferences\verbs\sendto", "Enabled", true)]
    [InlineData("an app", $@"Preferences\extensions\{ArrangedScenes.Family}", "Enabled", true)]
    [InlineData("the own commands", $@"Preferences\extensions\{ArrangedScenes.OwnFamily}", "Enabled", true)]
    [InlineData("the protection", @"Preferences2\verbs", "IntegrityInitialized", true)]
    public void WhatIsMovedInTheSettingsOfWindows_IsNoticed_AndNothingElse(string what, string key, string? value, bool isNoticed)
    {
        // Arrange
        var system = ArrangedScenes.Live().WithApps().WithOwnPackage();
        var before = system.ReadCatalog().Arrangement!;

        // Act
        if (value is null)
            system.Registry.Add($@"{ArrangedScenes.Folder}\{key}");
        else
            system.Registry.Add($@"{ArrangedScenes.Folder}\{key}", (value, 1));

        // Assert
        new ArrangedMenu(system.Registry).Read(ArrangedScenes.OwnFamily)!.IsSameAs(before).Should().Be(!isNoticed, what);
    }

    [Fact]
    public void SwitchesOfTheMenuItself_AreReadAndMoved_EachAsAChangeOfItsOwn()
    {
        // Arrange
        var system = ArrangedScenes.Live();
        var before = system.ReadCatalog().Arrangement!;

        // Act
        var changes = MenuSwitch.OfMenu.Select(option => Runner(system).Make(system.PlannerOf(system.ReadCatalog()).Switch(option, !before.IsOn(option)))).ToList();
        var after = system.ReadCatalog().Arrangement!;

        // Assert
        string.Join(' ', before.Switches.Where(state => state.IsOn).Select(state => state.Switch.Name)).Should().Be("ShowExtensions CloudStorageActions ShowCustomizeMenu");
        string.Join(' ', after.Switches.Where(state => state.IsOn).Select(state => state.Switch.Name)).Should().Be("ShowMore DemoteTopBar MoveProperties");
        (before.HasMoreOptions, after.HasMoreOptions, before.IsProtected).Should().Be((false, true, false));
        after.Switches.Should().AllSatisfy(state => state.IsSet.Should().BeTrue());
        changes.Select(change => (change.Kind, change.Subject)).Should().StartWith([(ChangeKind.SwitchOff, "ShowExtensions"), (ChangeKind.SwitchOn, "ShowMore")]);
        changes.Should().AllSatisfy(change => change.NeedsExplorerRestart.Should().BeFalse());
        foreach (var change in changes)
            Runner(system).Run(Runner(system).Plan(change));
        system.ReadCatalog().Arrangement.Should().BeEquivalentTo(before);
    }

    [Fact]
    public void ProtectedSwitches_AreShownAsWindowsKeepsThem_AndCannotBeMoved()
    {
        // Arrange
        var system = ArrangedScenes.Live().WithApps();
        system.Registry.Add($@"{ArrangedScenes.User}\verbs\sendto", ("Enabled", 1)).Add($@"{ArrangedScenes.User}\extensions\{ArrangedScenes.Family}", ("Enabled", 1)).Add($@"{ArrangedScenes.User}\ShowMore", ("Enabled", 1));
        system.Protect();
        system.Registry.Add($@"{ArrangedScenes.User}\verbs\sendto", ("Enabled", 0)).Add($@"{ArrangedScenes.User}\verbs\link", ("Enabled", 1)) // without any effect now
            .Add($@"{ArrangedScenes.Protected}\DemoteTopBar", ("Enabled", 1)).Add($@"{ArrangedScenes.User}\DemoteTopBar", ("Enabled", 0));

        // Act
        var catalog = system.ReadCatalog();
        var planner = system.PlannerOf(catalog);
        var moves = new Action[]
        {
            () => planner.Switch(MenuSwitch.ShowMore, isOn: false), () => planner.Place(CommandOf(catalog, "One"), isInMainMenu: false), () => planner.PlaceOwnCommands(ArrangedScenes.OwnFamily, isInMainMenu: true),
            () => planner.PutRight(MenuSwitch.ShowMore),
        };

        // Assert
        string.Join(' ', catalog.Items.OfType<SwitchedCommand>().Where(item => item.State is MenuItemState.Enabled).Select(item => item.Key.Name)).Should().Be("sendto copyaspath");
        catalog.Items.OfType<SwitchedCommand>().Should().AllSatisfy(item => item.Lock.Should().Be(ItemLock.OnlyInWindows));
        CommandOf(catalog, "One").Should().Match<PackagedCommand>(command => command.ArrangedIn == ArrangedPlace.MainMenu && command.Lock == null);
        (catalog.Arrangement!.IsProtected, catalog.Arrangement.HasMoreOptions, catalog.Arrangement.IsOn(MenuSwitch.DemoteTopBar)).Should().Be((true, true, true));
        moves.Should().AllSatisfy(move => move.Should().Throw<ProtectedMenuException>());
        planner.TurnOff([Command(catalog, "sendto")], "Send to").Writes.Should().BeEmpty();
        planner.Switch(MenuSwitch.ShowMore, isOn: true).Writes.Should().BeEmpty("it is so already");
    }

    /// <summary>Measured: Windows takes such a value for that of another program, which it is.</summary>
    [Fact]
    public void ProtectedValueWithoutAHash_CountsForNothing_ButForAMenuSwitchThatNeverHasOne()
    {
        // Arrange
        var system = ArrangedScenes.Live().WithApps().Protect();
        system.Registry.Add($@"{ArrangedScenes.Protected}\verbs\sendto", ("Enabled", 1)).Add($@"{ArrangedScenes.Protected}\verbs\copyaspath", ("Enabled", 0))
            .Add($@"{ArrangedScenes.Protected}\extensions\{ArrangedScenes.Family}", ("Enabled", 1)).Add($@"{ArrangedScenes.Protected}\ShowMore", ("Enabled", 1))
            .Add($@"{ArrangedScenes.Protected}\verbs\link", ("Enabled", 1), ("Enabled_Hash", "abc="));

        // Act
        var catalog = system.ReadCatalog();

        // Assert
        string.Join(' ', catalog.Items.OfType<SwitchedCommand>().Where(item => item.State is MenuItemState.Enabled).Select(item => item.Key.Name)).Should().Be("link copyaspath");
        Command(catalog, "sendto").DisableMarks.Should().ContainSingle().Which.Kind.Should().Be(DisableMarkKind.OffByDefault, "the user has not set it");
        CommandOf(catalog, "One").ArrangedIn.Should().Be(ArrangedPlace.Submenu);
        catalog.Arrangement!.HasMoreOptions.Should().BeTrue();
    }

    [Fact]
    public void ProtectionThatCameSinceTheMenusWereRead_IsNoticed()
    {
        // Arrange
        var system = ArrangedScenes.Live().WithApps();
        var catalog = system.ReadCatalog();
        var (planner, sendTo) = (system.PlannerOf(catalog), Command(catalog, "sendto"));
        var made = planner.TurnOn([sendTo], "Send to");
        system.Protect();
        var before = system.Registry.Snapshot;

        // Act
        var plan = () => planner.TurnOn([sendTo], "Send to");
        var make = () => Runner(system).Make(made);
        var several = planner.ForSeveral(ChangeKind.TurnOff, [Command(catalog, "copyaspath"), CommandOf(catalog, "One")]);

        // Assert
        plan.Should().Throw<ProtectedMenuException>();
        make.Should().Throw<ProtectedMenuException>();
        system.Registry.Snapshot.Should().Be(before);
        _log.Count.Should().Be(0);
        (string.Join(' ', several.Items.Select(item => item.Name)), string.Join(' ', several.LeftAlone.Select(item => item.Name))).Should().Be(("One", @"verbs\copyaspath"));
    }

    [Fact]
    public void BlockingACommand_WorksOnWhereTheSwitchesAreProtected_AndTouchesNoOther()
    {
        // Arrange
        var system = ArrangedScenes.Live().WithApps().Protect();
        var catalog = system.ReadCatalog();

        // Act
        var change = Runner(system).Make(system.PlannerOf(catalog).TurnOff([CommandOf(catalog, "One")], "One"));

        // Assert
        system.ReadCatalog().Items.OfType<PackagedCommand>().Where(command => command.State is MenuItemState.Disabled).Select(command => command.Name).Should().Equal("One");
        change.RestartNeedIn(catalog).Should().Be(RestartNeed.OnlyForClassicMenu);
        Runner(system).Run(Runner(system).Plan(change)).State.Should().Be(ChangeState.Undone);
    }

    [Fact]
    public void ChangeOfSwitches_IsNotUndone_OnceTheyAreProtected()
    {
        // Arrange
        var system = ArrangedScenes.Live().WithApps();
        var catalog = system.ReadCatalog();
        var switched = Runner(system).Make(system.PlannerOf(catalog).Switch(MenuSwitch.ShowMore, isOn: true));
        var placed = Runner(system).Make(system.PlannerOf(catalog).Place(CommandOf(catalog, "One"), isInMainMenu: true));
        var mixed = Runner(system).Make(system.PlannerOf(catalog).ForSeveral(ChangeKind.TurnOff, [Command(catalog, "copyaspath"), CommandOf(catalog, "One")]));
        system.Protect();

        // Act
        var undo = new[] { switched, placed }.Select(change => (Action)(() => Runner(system).Plan(change))).ToList();
        var replay = Runner(system).Plan(mixed);
        Runner(system).Run(replay);

        // Assert
        undo.Should().AllSatisfy(plan => plan.Should().Throw<ProtectedMenuException>());
        replay.LeavesSwitches.Should().BeTrue();
        replay.Writes.Should().NotContain(write => write.Place.Contains("ContextMenu", StringComparison.Ordinal));
        CommandOf(system.ReadCatalog(), "One").State.Should().Be(MenuItemState.Enabled, "the rest is undone");
        Command(system.ReadCatalog(), "copyaspath").State.Should().Be(MenuItemState.Disabled);
    }

    [Theory]
    [InlineData(false, "One", RestartNeed.ForAll)]
    [InlineData(true, "One", RestartNeed.OnlyForClassicMenu)]
    [InlineData(true, "Tool", RestartNeed.ForAll)]
    public void BlockedClass_NeedsARestart_OnlyForTheMenusThatDoNotAsk(bool isLive, string item, RestartNeed expected)
    {
        // Arrange
        var system = (isLive ? ArrangedScenes.Live() : ArrangedScenes.Installed()).WithApps();
        system.Registry.Add($@"HKLM\Software\Classes\*\shellex\ContextMenuHandlers\Tool", ("", "{ABCDEF01-2222-3333-4444-000000000004}"));
        var catalog = system.ReadCatalog();

        // Act
        var change = Runner(system).Make(system.PlannerOf(catalog).Block(catalog.Items.Single(other => other.Name == item), Hive.CurrentUser));

        // Assert
        change.RestartNeedIn(catalog).Should().Be(expected);
    }

    /// <summary>Measured: to have the classic menu open first takes a restart, and the next right-click after it is given up opens the modern one.</summary>
    [Theory]
    [InlineData(true, RestartNeed.None)]
    [InlineData(false, RestartNeed.ForAll)] // that menu was not tried
    public void ModernMenuThatOpensFirstAgain_NeedsNoRestart_WhereItCanBeArranged(bool isLive, RestartNeed expected)
    {
        // Arrange
        var system = isLive ? ArrangedScenes.Live() : ArrangedScenes.Installed();
        var (catalog, first) = (system.ReadCatalog(), new FirstMenu(system.Registry));

        // Act
        var classic = Runner(system).Make(first.Open(MenuKind.Classic));
        var undone = Runner(system).Run(Runner(system).Plan(classic));
        var again = Runner(system).Run(Runner(system).Plan(undone));
        var modern = Runner(system).Make(first.Open(MenuKind.Modern));

        // Assert
        new[] { classic, again }.Should().AllSatisfy(change => change.RestartNeedIn(catalog).Should().Be(RestartNeed.ForAll));
        new[] { undone, modern }.Should().AllSatisfy(change => change.RestartNeedIn(catalog).Should().Be(expected));
    }

    [Theory]
    [InlineData("ShowMore", "ShowMore")]
    [InlineData("showmore", "ShowMore")]
    [InlineData(@"verbs\SendTo", @"verbs\sendto")]
    [InlineData(@"extensions\Microsoft.WindowsTerminal_8wekyb3d8bbwe", @"extensions\Microsoft.WindowsTerminal_8wekyb3d8bbwe")]
    [InlineData(@"verbs\rotate270", null)]
    [InlineData("verbs", null)]
    [InlineData("", null)]
    [InlineData(@"extensions\", null)]
    [InlineData(@"extensions\Terminal", null)]
    [InlineData(@"extensions\Terminal_short", null)]
    [InlineData(@"extensions\Terminal_8wekyb3d8bbwe\More", null)]
    [InlineData(@"extensions\..\Terminal_8wekyb3d8bbwe", null)]
    [InlineData(@"extensions\Ter minal_8wekyb3d8bbwe", null)]
    [InlineData(@"extensions\Terminal_8wekyb3d8bbwe_8wekyb3d8bbwe", null)]
    public void Name_IsThatOfASwitch_OnlyWhenWindowsHasOneByIt(string name, string? expected)
    {
        // Act & Assert
        MenuSwitch.Of(name)?.Name.Should().Be(expected);
        (MenuSwitch.Of(name) is null).Should().Be(expected is null);
    }

    [Theory]
    [MemberData(nameof(Broken))]
    public void BrokenSwitchOfTheMenuItself_TellsOfTheKeyOfTheUser(string which)
    {
        // Arrange
        var system = ArrangedScenes.Live();
        system.Registry.Add($@"{ArrangedScenes.User}\ShowMore", ("Enabled", BrokenValue(which)));

        // Act
        var problems = system.ReadCatalog().Arrangement!.Switches.Select(state => state.Problem).OfType<ReadProblem>();
        Runner(system).Make(system.PlannerOf(system.ReadCatalog()).Switch(MenuSwitch.ShowMore, isOn: false));

        // Assert
        problems.Should().Equal(new ReadProblem(ReadProblemKind.BrokenSwitch, $@"{ArrangedScenes.User}\ShowMore"));
        system.ReadCatalog().Arrangement!.Switches.Should().AllSatisfy(state => state.Problem.Should().BeNull());
    }

    [Theory]
    [InlineData(null, null, ArrangedPlace.Submenu)]
    [InlineData(1, 0, ArrangedPlace.MainMenu)]
    [InlineData(0, 0, ArrangedPlace.Nowhere)]
    public void PlaceOfTheOwnCommands_IsThatOfTheirPackage_InTheModernMenuAlone(int? chosen, int? submenu, ArrangedPlace expected)
    {
        // Arrange
        var system = ArrangedScenes.Live().WithApps();
        system.Registry.Add($@"HKCU\{RegistryLocation.ModernCommands.Path}\{OwnCommand.KeyPrefix}Mine", ("MUIVerb", "Mine"), ("Places", "*"))
            .Add($@"HKCU\Software\Classes\*\shell\{OwnCommand.KeyPrefix}Classic", ("", "Classic"));
        if (chosen is { } own)
            system.Registry.Add($@"{ArrangedScenes.User}\extensions\{ArrangedScenes.OwnFamily}", ("Enabled", own));
        if (submenu is { } isShown)
            system.Registry.Add($@"{ArrangedScenes.User}\ShowExtensions", ("Enabled", isShown));
        var without = system.ReadCatalog();

        // Act
        var catalog = system.WithOwnPackage().ReadCatalog();

        // Assert
        without.PlaceOf(Named(without, "Mine")).Should().BeNull("they are not let in");
        (catalog.PlaceOf(Named(catalog, "Mine")), catalog.PlaceOf(catalog.OwnCommands.Single(command => command.Name == "Mine"))).Should().Be((expected, expected));
        catalog.PlaceOf(Named(catalog, "Classic")).Should().BeNull();
        catalog.PlaceOf(Command(catalog, "sendto")).Should().BeNull("it is always in the main menu");
        catalog.PlaceOf(CommandOf(catalog, "One")).Should().Be(submenu is 0 ? ArrangedPlace.Nowhere : ArrangedPlace.Submenu);
        catalog.Arrangement!.OwnCommands.Should().Be(new OwnCommandsPlace(ArrangedScenes.OwnFamily, expected, IsChosen: chosen is not null));

        static MenuItem Named(MenuCatalog catalog, string name) => catalog.Items.Single(item => item.Name == name);
    }

    private static string OnPage(string name) => Environment.ExpandEnvironmentVariables(
        $@"@{{%SystemRoot%\SystemResources\Windows.UI.SettingsAppThreshold\Windows.UI.SettingsAppThreshold.pri?ms-resource://Windows.UI.SettingsAppThreshold/SystemSettings/Resources/SystemSettings_CM_{name}/DisplayName}}");

    /// <summary>What Windows has for some types: a command to print them, or its extension for pictures.</summary>
    private static FakeSystem WithTypes(FakeSystem system)
    {
        system.WithFileType(".txt", "Text", "text").WithFileType(".png", "Picture", "image").WithFileType(".webp", "Picture").WithFileType(".gif", "Picture").WithFileType(".jxr", "Picture").WithFileType(".emf", "Picture").WithFileType(".bin").WithFileType(".lnk", "lnkfile");
        system.Registry.Add(@"HKLM\Software\Classes\Text\shell\print\command", ("", @"C:\tool.exe")).Add(@"HKLM\Software\Classes\SystemFileAssociations\image\shell\print\command", ("", @"C:\tool.exe"))
            .Add(@"HKLM\Software\Classes\lnkfile", ("IsShortcut", ""));
        foreach (var type in new[] { ".png", ".jxr", ".webp", ".gif" })
            system.Registry.Add($@"HKLM\Software\Classes\SystemFileAssociations\{type}\shellex\ContextMenuHandlers\ShellImagePreview", ("", Rotation));
        return system;
    }

    private static SwitchedCommand Command(MenuCatalog catalog, string verb) => catalog.Items.OfType<SwitchedCommand>().Single(item => item.Key.Name == verb);

    private static PackagedCommand CommandOf(MenuCatalog catalog, string name) => catalog.Items.OfType<PackagedCommand>().Single(item => item.Name == name);

    private ChangeRunner Runner(FakeSystem system) => new(system.Registry, system.Files, new ChangeWriter(system.Registry, system.Files), new ChangeWriter(system.Registry), _log, TimeProvider.System);
}
