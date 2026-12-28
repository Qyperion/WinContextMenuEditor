using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Changes;

/// <summary>Items of all users that are off for this one alone. What Windows makes of a key of the user over one of all users was measured on its real menu, with an
/// account without administrator rights: a mark hides a command, and a default value without a class hides an extension unless its key is named by the class.</summary>
public class ForUserAloneTests
{
    private const string Classes = @"Software\Classes";
    private const string Verb = $@"{Classes}\*\shell\Tool";
    private const string Handler = $@"{Classes}\Directory\shellex\ContextMenuHandlers\Tool";
    private const string HandlerAside = $@"{Classes}\Directory\shellex\-ContextMenuHandlers\Tool";
    private const string ClassId = "{ABCDEF01-2222-3333-4444-555555555555}";
    private const string OtherClassId = "{ABCDEF01-2222-3333-4444-666666666666}";

    private readonly FakeSystem _system = new();
    private readonly FakeChangeLog _log = new();

    public ForUserAloneTests() => _system.WithFile(@"C:\tool.exe", new FileDetails("Tool", "Tool Makers", "Tool")).WithFile(@"C:\tool.dll", new FileDetails("Tool", "Tool Makers", "Tool")).WithFileType(".exe", "exefile").WithFileType(".made", "Made")
        .Registry.Add(@"HKCU\Software\Classes").Add($@"HKLM\{Classes}\CLSID\{ClassId}\InprocServer32", ("", @"C:\tool.dll")).Add($@"HKLM\{Classes}\CLSID\{ClassId}", ("", "Tool of all"))
        .Add($@"HKLM\{Classes}\.exe", ("", "exefile")).Add($@"HKLM\{Classes}\.made", ("", "Made"))
        .Add($@"HKLM\{Classes}\Directory\shell", ("", "none")).Add($@"HKLM\{Classes}\Folder\shell\open\command", ("", @"C:\tool.exe"));

    private FakeRegistry Registry => _system.Registry;

    private ChangeRunner Runner => new(Registry, _system.Files, new ChangeWriter(Registry, _system.Files), new ChangeWriter(Registry), _log, TimeProvider.System);

    [Theory]
    [InlineData("LegacyDisable", "")]
    [InlineData("ProgrammaticAccessOnly", "")]
    [InlineData("hidebasedonvelocityid", 0x639bc8)]
    [InlineData("CommandFlags", 8)]
    public void CommandWithAMarkOfTheUser_IsTheOneOfAllUsers_TurnedOff(string mark, object value)
    {
        // Arrange
        AddVerb("HKLM");
        var before = Tool();
        Registry.Add($@"HKCU\{Verb}", (mark, value));

        // Act
        var item = Tool();

        // Assert
        item.Should().BeEquivalentTo(before, options => options.Excluding(verb => verb.DisableMarks).Excluding(verb => verb.State));
        (item.State, item.OtherKey, item.CanBeSwitched, item.IsOffForAll, item.NeedsAdministrator).Should().Be((MenuItemState.Disabled, null, true, false, false));
        item.DisableMarks.Should().ContainSingle().Which.Key.Should().Be(new RegistryLocation(Hive.CurrentUser, Verb));
        item.AllKeys.Should().Equal([new RegistryLocation(Hive.LocalMachine, Verb)], "nothing is registered by the mark");
    }

    [Theory]
    [InlineData($"-{ClassId}")]
    [InlineData("")]
    [InlineData("-")]
    [InlineData("off")]
    public void ExtensionWithoutAClassForTheUser_IsTheOneOfAllUsers_TurnedOff(string value)
    {
        // Arrange
        AddHandler("HKLM");
        var before = Tool();
        Registry.Add($@"HKCU\{Handler}", ("", value));

        // Act
        var item = Tool();

        // Assert
        before.Name.Should().Be("Tool of all");
        item.Should().BeEquivalentTo(before, options => options.Excluding(extension => extension.DisableMarks).Excluding(extension => extension.State));
        (item.State, item.OtherKey, item.CanBeSwitched, item.IsOffForAll, item.NeedsAdministrator).Should().Be((MenuItemState.Disabled, null, true, false, false));
        item.DisableMarks.Should().Equal(new DisableMark(DisableMarkKind.ClassHidden, new RegistryLocation(Hive.CurrentUser, Handler), ""));
    }

    [Fact]
    public void ExtensionNamedByItsClass_IsHiddenByNoValueOfTheUser()
    {
        // Arrange
        const string named = $@"{Classes}\Directory\shellex\ContextMenuHandlers\{ClassId}";
        Registry.Add($@"HKLM\{named}", ("", "Tool")).Add($@"HKCU\{named}", ("", "-"));

        // Act
        var items = _system.ReadCatalog().Items.OfType<ShellExtension>().ToList();
        var plan = Planner().ForSeveral(ChangeKind.TurnOff, items);

        // Assert
        items.Should().HaveCount(2).And.AllSatisfy(item => (item.State, item.NeedsAdministrator, item.CanBeTurnedOffForAll).Should().Be((MenuItemState.Enabled, true, false)));
        plan.NeedsAdministrator.Should().BeTrue("the key itself has to go from where Windows looks");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void KeyOfTheUserWithMoreThanAMark_IsAnItemOfItsOwn(bool isExtension)
    {
        // Arrange
        if (isExtension)
        {
            AddHandler("HKLM");
            Registry.Add($@"HKCU\{Handler}", ("", OtherClassId));
        }
        else
        {
            AddVerb("HKLM");
            Registry.Add($@"HKCU\{Verb}", ("ProgrammaticAccessOnly", ""), ("Icon", "tool.exe"));
        }

        // Act
        var items = _system.ReadCatalog().Items.OfType<ClassicMenuItem>().Where(item => item.Key.Name == "Tool").ToList();

        // Assert
        items.Select(item => (item.Key.Hive, item.OtherKey?.Hive)).Should().Equal((Hive.CurrentUser, Hive.LocalMachine), (Hive.LocalMachine, Hive.CurrentUser));
        items.Should().OnlyContain(item => item.State == (isExtension ? MenuItemState.Enabled : MenuItemState.Disabled));
    }

    [Fact]
    public void MarkOfAnItemThatIsGone_IsNoItem_NoLeftover_AndNoNews()
    {
        // Arrange
        AddVerb("HKLM", $@"{Classes}\Made\shell\open");
        AddVerb("HKLM");
        AddHandler("HKLM");
        AddVerb("HKLM", $@"{Classes}\Made\shell\Tool");
        var news = new MenuNews(_system.Reader, Registry, _system.Files, _log, new FakeSeenMenus(), TimeProvider.System);
        news.Look(waitsForPrograms: false);
        Make(Planner().ForSeveral(ChangeKind.TurnOff, Tools()));
        Tools().Should().HaveCount(3).And.OnlyContain(item => item.State == MenuItemState.Disabled);

        // Act
        Remove(new RegistryLocation(Hive.LocalMachine, Verb), new RegistryLocation(Hive.LocalMachine, Handler), new RegistryLocation(Hive.LocalMachine, $@"{Classes}\Made\shell\Tool"));
        var gone = news.Look(waitsForPrograms: false);
        var leftovers = CatalogPage.OfLeftovers(gone.Catalog, hasTypes: true);
        AddVerb("HKLM");
        AddHandler("HKLM");
        AddVerb("HKLM", $@"{Classes}\Made\shell\Tool");
        var back = news.Look(waitsForPrograms: false);

        // Assert
        gone.Catalog.AllItems.Select(item => item.RegisteredIn!.Name).Should().NotContain("Tool");
        leftovers.Count.Should().Be(0);
        Tools().Should().HaveCount(3).And.OnlyContain(item => item.State == MenuItemState.Disabled, "an update turns nothing on again");
        gone.News.Concat(back.News).Should().BeEmpty("it was never on");
    }

    [Theory]
    [InlineData("command")]
    [InlineData("command of programs")]
    [InlineData("command of a program that opens files")]
    [InlineData("command of folders")]
    [InlineData("extension")]
    [InlineData("extension of programs")]
    [InlineData("extension for dragging")]
    [InlineData("command in both hives")]
    [InlineData("extension in both hives")]
    [InlineData("extension in both hives with other classes")]
    public void Item_IsTurnedOffForTheUserAlone_AndOnAgainExactlyAsItWas(string which)
    {
        // Arrange
        Prepare(which);
        var (before, items) = (Registry.Snapshot, Tools());

        // Act
        var off = Planner().TurnOff([items[^1]], "Tool");
        Make(off);
        var hidden = Tools();
        var on = Planner().TurnOn([hidden[^1]], "Tool");
        Make(on);

        // Assert
        (off.NeedsAdministrator, on.NeedsAdministrator).Should().Be((false, false));
        hidden.Should().HaveCount(items.Count).And.AllSatisfy(item => (item.State, item.NeedsAdministrator).Should().Be((MenuItemState.Disabled, false)));
        Registry.Snapshot.Should().Be(before);
    }

    /// <summary>Whichever of the two the user switches.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ExtensionOfBothHives_IsGoneFromTheNextMenu_AndComesBackWhole(int which)
    {
        // Arrange
        Prepare("extension in both hives with other classes");
        var before = Registry.Snapshot;

        // Act
        Make(Planner().TurnOff([Tools()[which]], "Tool"));
        var seen = MergedKey.Read(Registry, Handler).Text("");
        var restored = Planner().TurnOn([Tools()[which]], "Tool");
        Make(restored);

        // Assert
        ClassIds.Parse(seen).Should().BeNull("Windows takes this value, and finds no class in it");
        Registry.Snapshot.Should().Be(before);
    }

    [Theory]
    [InlineData("command", ChangeKind.TurnOff, ChangeReach.ForUser)]
    [InlineData("command", ChangeKind.TurnOffForAllUsers, ChangeReach.ForAllUsers)]
    [InlineData("command of programs", ChangeKind.TurnOff, ChangeReach.ForUser)]
    [InlineData("extension", ChangeKind.TurnOff, ChangeReach.ForUser)]
    [InlineData("extension", ChangeKind.TurnOffForAllUsers, ChangeReach.ForAllUsers)]
    [InlineData("extension in both hives", ChangeKind.TurnOff, ChangeReach.ForUser)]
    [InlineData("command of the user", ChangeKind.TurnOff, ChangeReach.NotTold)]
    [InlineData("extension of the user", ChangeKind.TurnOff, ChangeReach.NotTold)]
    [InlineData("one of each", ChangeKind.TurnOff, ChangeReach.ForUser)] // which is so for the one of the user as well
    [InlineData("one of each, one of them for all", ChangeKind.TurnOff, ChangeReach.NotTold)]
    public void ChangeThatTurnsOff_TellsForWhom(string which, ChangeKind kind, ChangeReach expected)
    {
        // Arrange
        switch (which)
        {
            case "command of the user":
                AddVerb("HKCU");
                break;
            case "extension of the user":
                AddHandler("HKCU");
                break;
            case "one of each":
                AddVerb("HKLM");
                AddHandler("HKCU");
                break;
            case "one of each, one of them for all":
                AddVerb("HKCU");
                Registry.Add($@"HKLM\{Classes}\Applications\Tool\shell\open\command", ("", @"C:\tool.exe ""%1"""));
                break;
            default:
                Prepare(which);
                break;
        }

        // Act
        var change = Runner.Make(Planner().ForSeveral(kind, Tools()));

        // Assert
        change.Reach.Should().Be(expected);
    }

    [Fact]
    public void ExtensionTheUserHadPutAside_StaysThere_WhenAnotherOfThatNameIsTurnedOffAndOn()
    {
        // Arrange
        AddHandler("HKLM");
        Registry.Add($@"HKCU\{HandlerAside}", ("", OtherClassId));
        var before = Registry.Snapshot;
        var item = Tools().OfType<ShellExtension>().Single(extension => extension.Key.Hive is Hive.LocalMachine);

        // Act
        Make(Planner().TurnOff([item], "Tool"));
        Make(Planner().TurnOn([_system.ReadCatalog().Find(item)!], "Tool"));

        // Assert
        Registry.Snapshot.Should().Be(before);
    }

    [Theory]
    [InlineData("command")]
    [InlineData("extension")]
    [InlineData("extension in both hives")]
    public void ItemThatIsOffForAllUsersToo_TakesBothMarks_AndTheRightsForIt(string which)
    {
        // Arrange
        Prepare(which);
        var before = Registry.Snapshot;
        Make(Planner().TurnOff(Tools(), "Tool"));
        var ofUser = Tools().Single(item => item.RegisteredIn!.Hive is Hive.LocalMachine);
        Make(Planner().ForSeveral(ChangeKind.TurnOffForAllUsers, Tools()));

        // Act
        var (ofBoth, ofAll) = (Tools(), Tools().Single(item => item.RegisteredIn!.Hive is Hive.LocalMachine));
        var plan = Planner().TurnOn(ofBoth, "Tool");
        Make(plan);

        // Assert
        (ofUser.NeedsAdministrator, ofUser.CanBeTurnedOffForAll).Should().Be((false, true));
        ofAll.DisableMarks.Select(mark => mark.Key.Hive).Should().BeEquivalentTo([Hive.CurrentUser, Hive.LocalMachine]);
        (ofAll.NeedsAdministrator, ofAll.CanBeTurnedOffForAll, ofAll.IsOffForAll).Should().Be((true, false, true));
        plan.IsForAllInPart.Should().BeTrue();
        Tools().Should().OnlyContain(item => item.State == MenuItemState.Enabled);
        Without(Registry.Snapshot, "-ContextMenuHandlers").Should().Be(Without(before, "-ContextMenuHandlers"));
    }

    [Theory]
    [InlineData("exefile", @"exefile\shell\Tool", ItemLock.RunsPrograms)]
    [InlineData("exefile", @"exefile\shellex\ContextMenuHandlers\Tool", ItemLock.RunsPrograms)]
    [InlineData("lnkfile", @"lnkfile\shellex\ContextMenuHandlers\Tool", ItemLock.RunsPrograms)]
    [InlineData("text", @"SystemFileAssociations\text\shell\open", ItemLock.OfAllUsers)]
    public void ItemThatIsLockedForAllUsers_IsSwitchedForThisOne_AndNothingElse(string type, string key, ItemLock expected)
    {
        // Arrange
        Registry.Add($@"HKLM\{Classes}\exefile\shell\open\command", ("", @"""%1"" %*"));
        Registry.Add($@"HKLM\{Classes}\{key}", ("", ClassId)).Add($@"HKLM\{Classes}\{key}\command", ("", @"C:\tool.exe"));
        var item = ItemOf(type, key);

        // Act
        var off = Planner(type).ForSeveral(ChangeKind.TurnOff, [item]);
        Make(off);
        var hidden = ItemOf(type, key);
        var forAll = Planner(type).ForSeveral(ChangeKind.TurnOffForAllUsers, [item]);
        var deleted = Planner(type).ForSeveral(ChangeKind.Delete, [item]);
        Registry.Add($@"HKLM\{Classes}\{key}", ("LegacyDisable", ""));

        // Assert
        (item.Lock, item.IsLockedForAll, item.CanBeSwitched, item.CanBeTurnedOffForAll, item.CanBeEdited, item.CanBeDeleted).Should().Be((expected, true, true, false, false, false));
        off.NeedsAdministrator.Should().BeFalse();
        (hidden.State, hidden.CanBeSwitched, hidden.Lock).Should().Be((MenuItemState.Disabled, true, expected));
        (forAll.Writes.Count, forAll.LeftAlone.Count, deleted.Writes.Count, deleted.LeftAlone.Count).Should().Be((0, 1, 0, 1));
        if (item is ShellVerb)
            ItemOf(type, key).CanBeSwitched.Should().BeFalse("it is off for all users, and this app does not change that");
    }

    /// <summary>What a double-click does depends on both hives, and so on what is hidden from the user.</summary>
    [Fact]
    public void CommandWithoutWhichADoubleClickWouldDoSomethingElse_IsNotHiddenFromTheUser()
    {
        // Arrange
        AddVerb("HKLM", $@"{Classes}\Made\shell\add");
        Registry.Add($@"HKLM\{Classes}\Made\shell\add", ("NeverDefault", ""));
        AddVerb("HKLM", $@"{Classes}\Made\shell\view");
        AddVerb("HKLM", $@"{Classes}\SystemFileAssociations\.made\shell\zoom"); // what a double-click does now
        AddVerb("HKLM", $@"{Classes}\Directory\shell\Tool");
        Registry.DeleteValue(new RegistryLocation(Hive.LocalMachine, $@"{Classes}\Directory\shell"), ""); // somebody has taken away what keeps its commands from that
        var catalog = Read();
        List<MenuItem> items = [.. catalog.AllItems.Where(item => item.RegisteredIn is { Name: "add" or "Tool" })];

        // Act
        var plan = Planner().ForSeveral(ChangeKind.TurnOff, items);

        // Assert
        items.Should().HaveCount(2).And.AllSatisfy(item => item.CanBeSwitched.Should().BeTrue());
        plan.Writes.Should().BeEmpty();
        (plan.LeftAlone.Count, plan.KeepsDoubleClick).Should().Be((2, true));
        foreach (var item in items)
            ((Action)(() => Runner.Make(Planner().TurnOff([item], item.Name)))).Should().Throw<DoubleClickException>();
    }

    [Fact]
    public void CommandThatOpensFolders_ThatAnotherProgramHasHiddenFromTheUser_MayComeBack()
    {
        // Arrange
        var before = Registry.Snapshot;
        Registry.Add($@"HKCU\{Classes}\Folder\shell\open", ("LegacyDisable", ""));
        var hidden = Open();

        // Act
        Make(Planner().TurnOn([hidden], "open"));

        // Assert
        (hidden.CanBeSwitched, hidden.CanBeEdited, hidden.CanBeTurnedOffForAll).Should().Be((true, false, false));
        Registry.Snapshot.Should().Be(before);
        (Open().Lock, Open().CanBeSwitched).Should().Be((ItemLock.OpensFiles, false));

        MenuItem Open() => Read().Items.Single(item => item.RegisteredIn is { Name: "open" });
    }

    [Fact]
    public void DeletedItem_TakesTheMarkOfTheUserWithIt_ButNotThatOfOneThatIsStillThere()
    {
        // Arrange
        Prepare("extension");
        AddVerb("HKLM");
        Registry.Add($@"HKLM\{HandlerAside}", ("", ClassId)); // registered again after it was put aside
        Make(Planner().ForSeveral(ChangeKind.TurnOff, Tools()));

        // Act
        Make(Planner().ForSeveral(ChangeKind.Delete, [.. Tools().Where(item => item is ShellVerb || item.IsOffForAll)]));

        // Assert
        Registry.Read(new RegistryLocation(Hive.CurrentUser, Verb)).Should().BeNull("should its program bring it back, it is a new item");
        Registry.Read(new RegistryLocation(Hive.CurrentUser, Handler)).Should().NotBeNull();
        Tools().Should().ContainSingle().Which.State.Should().Be(MenuItemState.Disabled);
    }

    /// <summary>What an installer writes to the merged keys goes to that of the user, once there is one for the mark.</summary>
    [Fact]
    public void DeletedHalfOfTheUser_LeavesTheCommandOfAllUsersOff()
    {
        // Arrange
        AddVerb("HKLM");
        Make(Planner().TurnOff(Tools(), "Tool"));
        AddVerb("HKCU");
        var before = Registry.Snapshot;
        var ofUser = Tools().Single(item => item.RegisteredIn!.Hive is Hive.CurrentUser);

        // Act
        Make(Planner().ForSeveral(ChangeKind.Delete, [ofUser]));
        var left = Tools();
        Runner.Run(Runner.Plan(_log.Read().Changes[0]));
        var undone = Registry.Snapshot;
        Make(Planner().ForSeveral(ChangeKind.Delete, Tools()));

        // Assert
        left.Should().ContainSingle().Which.State.Should().Be(MenuItemState.Disabled, "the user had turned it off, and has deleted something else");
        undone.Should().Be(before);
        Registry.Read(new RegistryLocation(Hive.CurrentUser, Verb)).Should().BeNull("with both halves gone there is nothing to keep off");
    }

    [Fact]
    public void DeletedHalfOfAllUsers_LeavesTheCommandOfTheUserOff_WhenThatHeldTheMark()
    {
        // Arrange
        Prepare("command in both hives");
        Make(Planner().ForSeveral(ChangeKind.TurnOffForAllUsers, Tools()));

        // Act
        Make(Planner().ForSeveral(ChangeKind.Delete, [Tools().Single(item => item.RegisteredIn!.Hive is Hive.LocalMachine)]));

        // Assert
        var left = Tools().Should().ContainSingle().Subject;
        (left.RegisteredIn!.Hive, left.State).Should().Be((Hive.CurrentUser, MenuItemState.Disabled));
    }

    /// <summary>The shield says what the switch would write, whatever has turned the item off.</summary>
    [Theory]
    [InlineData("extension named by its class", "", true)]
    [InlineData("extension named by its class", "blocked for the user", false)]
    [InlineData("extension named by its class", "blocked for all", true)]
    [InlineData("extension named by its class", "off for all", true)]
    [InlineData("extension in both hives", "", false)]
    [InlineData("extension in both hives", "off for the user", false)]
    [InlineData("extension in both hives", "off for all", true)]
    [InlineData("extension in both hives", "blocked for the user", false)]
    [InlineData("extension of programs in both hives", "off for all by another program", false)]
    [InlineData("command", "off for all", true)]
    public void Shield_IsThere_WhenTheSwitchWritesForAllUsers(string which, string state, bool isThere)
    {
        // Arrange
        Registry.Add($@"HKLM\{RegistryLocation.BlockedClasses}");
        var name = which is "extension named by its class" ? ClassId : "Tool";
        switch (which)
        {
            case "extension named by its class":
                AddHandler("HKLM", $@"{Classes}\Directory\shellex\ContextMenuHandlers\{ClassId}");
                break;
            case "extension of programs in both hives":
                AddHandler("HKLM", $@"{Classes}\exefile\shellex\-ContextMenuHandlers\Tool");
                AddHandler("HKCU", $@"{Classes}\exefile\shellex\-ContextMenuHandlers\Tool");
                break;
            default:
                Prepare(which);
                break;
        }

        switch (state)
        {
            case "blocked for the user" or "blocked for all":
                Make(Planner().Block(Items()[0], state is "blocked for all" ? Hive.LocalMachine : Hive.CurrentUser));
                break;
            case "off for the user":
                Make(Planner().ForSeveral(ChangeKind.TurnOff, Items()));
                break;
            case "off for all":
                Make(Planner().ForSeveral(name == ClassId ? ChangeKind.TurnOff : ChangeKind.TurnOffForAllUsers, Items()));
                break;
        }

        // Act
        var items = Items().Where(item => item.CanBeSwitched).ToList();
        var plans = items.ConvertAll(item => Planner().ForSeveral(state.Length > 0 ? ChangeKind.TurnOn : ChangeKind.TurnOff, [item]));

        // Assert
        items.Should().NotBeEmpty();
        items.Should().AllSatisfy(item => item.NeedsAdministrator.Should().Be(isThere));
        plans.Should().AllSatisfy(plan => (plan.Writes.Count > 0, plan.NeedsAdministrator).Should().Be((true, isThere)));
        plans.Should().AllSatisfy(plan => MenuKeys.Allow(Registry, [.. plan.Writes.Where(write => write.IsOfMachine).Cast<RegistryWrite>()]).Should().BeTrue("the helper is not asked for what it refuses"));

        List<MenuItem> Items() => [.. Read().AllItems.Where(item => item.RegisteredIn?.Name == name)];
    }

    /// <summary>The half of the user is theirs, but what programs have for all users the helper does not touch.</summary>
    [Theory]
    [InlineData("shell")]
    [InlineData(@"shellex\ContextMenuHandlers")]
    public void ItemOfProgramsInBothHives_IsNotTurnedOffForAll_NorOnWhereItIsOffForAll(string folder)
    {
        // Arrange
        var key = $@"{Classes}\exefile\{folder}\Tool";
        AddVerb("HKLM", $@"{Classes}\exefile\shell\open");
        foreach (var hive in new[] { "HKLM", "HKCU" })
            Registry.Add($@"{hive}\{key}", ("", ClassId)).Add($@"{hive}\{key}\command", ("", @"C:\tool.exe"));
        var ofUser = Tools()[0];

        // Act
        var forAll = Planner().ForSeveral(ChangeKind.TurnOffForAllUsers, [ofUser]);
        Registry.Add($@"HKLM\{key}", ("LegacyDisable", ""));
        var marked = Tools()[0];

        // Assert
        (ofUser.RegisteredIn!.Hive, ofUser.CanBeSwitched, ofUser.CanBeTurnedOffForAll).Should().Be((Hive.CurrentUser, true, false));
        (forAll.Writes.Count, forAll.LeftAlone.Count).Should().Be((0, 1));
        if (folder is "shell")
            (marked.State, marked.CanBeSwitched, marked.Lock).Should().Be((MenuItemState.Disabled, false, ItemLock.RunsPrograms));
    }

    /// <summary>Nobody but the list of blocked classes keeps an extension of programs away that has its class for a name.</summary>
    [Theory]
    [InlineData("Tool", Hive.CurrentUser)]
    [InlineData("Tool", Hive.LocalMachine)]
    [InlineData(ClassId, Hive.CurrentUser)]
    [InlineData(ClassId, Hive.LocalMachine)]
    public void ExtensionOfPrograms_IsBlockedForTheUserAlone_AndLetGoBySwitch(string name, Hive hive)
    {
        // Arrange
        var key = $@"{Classes}\exefile\shellex\ContextMenuHandlers\{name}";
        AddHandler("HKLM", key);
        Registry.Add($@"HKLM\{RegistryLocation.BlockedClasses}").Add($@"HKCU\{RegistryLocation.BlockedClasses}");
        var before = Registry.Snapshot;
        var item = Item();

        // Act
        var ofAll = Planner().Block(item, Hive.LocalMachine);
        Registry.Add($@"{(hive is Hive.LocalMachine ? "HKLM" : "HKCU")}\{RegistryLocation.BlockedClasses}", (ClassId, "")); // as an older version of this app or another program does it
        var blocked = Item();
        Make(Planner().TurnOn([blocked], "Tool"));

        // Assert
        (item.MayBeBlocked, item.MayBeBlockedForAll, item.CanBeSwitched).Should().Be((true, false, name is "Tool"));
        ofAll.Writes.Should().BeEmpty("what programs have for all users is not for this app to change");
        (blocked.State, blocked.CanBeSwitched, blocked.NeedsAdministrator).Should().Be((MenuItemState.Disabled, true, hive is Hive.LocalMachine));
        Registry.Snapshot.Should().Be(before);

        MenuItem Item() => Read().AllItems.Single(found => found.RegisteredIn?.Path == key);
    }

    /// <summary>A shortcut is opened by the class it names, and never by a command: that was tried with one that was the only command there.</summary>
    [Fact]
    public void OnlyCommandOfShortcuts_IsNoDoubleClick()
    {
        // Arrange
        Registry.Add($@"HKLM\{Classes}\lnkfile", ("IsShortcut", "")).Add($@"HKLM\{Classes}\lnkfile\CLSID", ("", "{00021401-0000-0000-C000-000000000046}"));
        AddVerb("HKLM", $@"{Classes}\lnkfile\shell\Tool");
        var item = ItemOf("lnkfile", @"lnkfile\shell\Tool");
        var before = Registry.Snapshot;

        // Act
        Make(Planner("lnkfile").TurnOff([item], "Tool"));
        var hidden = ItemOf("lnkfile", @"lnkfile\shell\Tool");
        Make(Planner("lnkfile").TurnOn([hidden], "Tool"));

        // Assert
        (item.Lock, item.CanBeSwitched, item.IsLockedForAll).Should().Be((ItemLock.RunsPrograms, true, true));
        hidden.State.Should().Be(MenuItemState.Disabled);
        Registry.Snapshot.Should().Be(before);
    }

    /// <summary>Its "Open" comes from an extension of the class, and the command of that name is one of old Windows: seen on the menu of Windows 11 24H2.</summary>
    [Fact]
    public void PrintOfInternetShortcuts_IsNoDoubleClick()
    {
        // Arrange
        const string links = "InternetShortcut";
        Registry.Add($@"HKLM\{Classes}\{links}", ("IsShortcut", "")).Add($@"HKLM\{Classes}\{links}\CLSID", ("", "{FBF23B40-E3F0-101B-8488-00AA003E56F8}"));
        AddVerb("HKLM", $@"{Classes}\{links}\shell\Open");
        AddVerb("HKLM", $@"{Classes}\{links}\shell\print");
        Registry.Add($@"HKLM\{Classes}\{links}\shell\Open", ("LegacyDisable", ""));
        var item = ItemOf(links, $@"{links}\shell\print");
        var before = Registry.Snapshot;

        // Act
        Make(Planner(links).TurnOff([item], "Print"));
        var hidden = ItemOf(links, $@"{links}\shell\print");
        Make(Planner(links).TurnOn([hidden], "Print"));

        // Assert
        (item.Lock, item.CanBeSwitched, item.IsLockedForAll).Should().Be((ItemLock.RunsPrograms, true, true));
        hidden.State.Should().Be(MenuItemState.Disabled);
        Registry.Snapshot.Should().Be(before);
    }

    [Fact]
    public void OnlyOwnCommandOfShortcuts_CanBeEditedAndDeleted()
    {
        // Arrange
        const string name = $"{OwnCommand.KeyPrefix}Mine";
        Registry.Add($@"HKLM\{Classes}\lnkfile", ("IsShortcut", "")).Add($@"HKLM\{Classes}\lnkfile\CLSID", ("", "{00021401-0000-0000-C000-000000000046}"));
        Make(new CommandPlanner(Registry).Add(new CommandDraft(new CommandSettings { Name = "Mine", Line = new CommandLine(@"C:\tool.exe", "") }), [new MenuPlace("lnkfile")], Hive.CurrentUser, name));

        // Act
        var item = ItemOf("lnkfile", $@"lnkfile\shell\{name}");
        Make(Planner("lnkfile").ForSeveral(ChangeKind.Delete, [item]));

        // Assert
        (item.Lock, item.CanBeSwitched, item.CanBeEdited, item.CanBeDeleted).Should().Be((null, true, true, true));
        Read("lnkfile").Type!.Items.Should().BeEmpty();
    }

    [Fact]
    public void OwnCommandOfAllUsers_StaysOffForTheUser_WhereverItIsPutAndDuplicated()
    {
        // Arrange
        const string name = $"{OwnCommand.KeyPrefix}Mine";
        var settings = new CommandSettings { Name = "Mine", Line = new CommandLine(@"C:\tool.exe", "\"%V\"") };
        var commands = new CommandPlanner(Registry);
        Make(commands.Add(new CommandDraft(settings), [MenuPlace.AllFiles], Hive.LocalMachine, name));
        Make(Planner().TurnOff([Read().OwnCommands.Single()], "Mine"));
        var keys = CommandKey.Of(Read().OwnCommands.Single().Parts);

        // Act
        Make(commands.Edit(keys, settings, settings, [MenuPlace.Directory, MenuPlace.Drive], CommandMenus.Both));
        var own = Read().OwnCommands.Single();
        Make(commands.Duplicate(keys = CommandKey.Of(own.Parts), "Second", $"{OwnCommand.KeyPrefix}Second"));

        // Assert
        own.Parts.Should().HaveCount(3).And.OnlyContain(part => part.State == MenuItemState.Disabled);
        own.Parts.OfType<ShellVerb>().Should().AllSatisfy(part => part.IsOffForAll.Should().BeFalse("the others have it as before"));
        Registry.Read(new RegistryLocation(Hive.CurrentUser, $@"{Classes}\*\shell\{name}")).Should().BeNull("it is not shown there any more");
        Read().OwnCommands.Should().HaveCount(2).And.OnlyContain(command => command.State == MenuItemState.Disabled);
    }

    [Fact]
    public void SubmenuWithEntriesInAClassOfFiles_KeepsThem_WhenOneOfThatClassIsHiddenFromTheUser()
    {
        // Arrange
        Registry.Add($@"HKLM\{Verb}", ("MUIVerb", "Tool"), ("ExtendedSubCommandsKey", "Made"));
        AddVerb("HKLM", $@"{Classes}\Made\shell\open");
        AddVerb("HKLM", $@"{Classes}\Made\shell\play");
        Make(Planner().ForSeveral(ChangeKind.TurnOff, [ItemOf(".made", @"Made\shell\play")]));

        // Act
        var submenu = new CommandReader(Registry, _system, _system).ReadSubmenu(new CommandKey(MenuPlace.AllFiles, new RegistryLocation(Hive.LocalMachine, Verb)));

        // Assert
        submenu!.Entries.Select(entry => (entry.KeyName, entry.IsOn)).Should().Equal(("open", true), ("play", true));
    }

    private void Prepare(string which)
    {
        switch (which)
        {
            case "command":
                AddVerb("HKLM");
                break;
            case "command of programs":
                AddVerb("HKLM", $@"{Classes}\exefile\shell\Tool");
                AddVerb("HKLM", $@"{Classes}\exefile\shell\open");
                break;
            case "command of a program that opens files":
                AddVerb("HKLM", $@"{Classes}\Made\shell\Tool");
                AddVerb("HKLM", $@"{Classes}\Made\shell\open");
                break;
            case "command of folders":
                AddVerb("HKLM", $@"{Classes}\Directory\shell\Tool");
                break;
            case "extension":
                AddHandler("HKLM");
                break;
            case "extension of programs":
                AddHandler("HKLM", $@"{Classes}\exefile\shellex\ContextMenuHandlers\Tool");
                break;
            case "extension for dragging":
                AddHandler("HKLM", $@"{Classes}\Folder\shellex\DragDropHandlers\Tool");
                break;
            case "command in both hives":
                AddVerb("HKLM");
                AddVerb("HKCU");
                break;
            case "extension in both hives":
                AddHandler("HKLM");
                AddHandler("HKCU");
                break;
            default:
                AddHandler("HKLM");
                Registry.Add($@"HKCU\{Handler}", ("", RegistryValue.OfText(OtherClassId, RegistryValueType.ExpandableText)), ("Mine", 1)).WithRights($@"HKCU\{Handler}", "D:(A;;KA;;;WD)");
                break;
        }
    }

    private void AddVerb(string hive, string key = Verb) => Registry.Add($@"{hive}\{key}", ("", "Tool")).Add($@"{hive}\{key}\command", ("", @"C:\tool.exe ""%1"""));

    private void AddHandler(string hive, string key = Handler) => Registry.Add($@"{hive}\{key}", ("", ClassId));

    private MenuCatalog Read(string? type = null) => _system.ReadCatalog(type is null ? new CatalogScope(HasAllTypes: true) : new CatalogScope(new FileType(type)));

    private ClassicMenuItem Tool() => Read().Items.OfType<ClassicMenuItem>().Single(item => item.Key.Name == "Tool");

    private List<MenuItem> Tools() => [.. Read().AllItems.Where(item => item.RegisteredIn?.Name == "Tool")];

    private MenuItem ItemOf(string type, string key) => Read(type).Type!.Items.Single(item => item.RegisteredIn!.Path == $@"{Classes}\{key}");

    private ChangePlanner Planner(string? type = null) => _system.PlannerOf(Read(type));

    private void Make(ChangePlan plan)
    {
        plan.Writes.Should().NotBeEmpty();
        Runner.Make(plan);
    }

    private void Remove(params IEnumerable<RegistryLocation> keys)
    {
        foreach (var key in keys)
        {
            Remove(Registry.Read(key)!.SubKeys.Select(key.Child));
            Registry.DeleteKey(key);
        }
    }

    private static string Without(string snapshot, string key) => string.Join('\n', snapshot.Split('\n').Where(line => !line.TrimEnd().EndsWith(key, StringComparison.Ordinal)));
}
