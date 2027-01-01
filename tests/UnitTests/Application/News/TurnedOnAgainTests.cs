using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Application.Settings;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.Application.Copies;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.News;

/// <summary>Items that something else turns on after they were turned off: whose doing each of it was, and what becomes of the item.</summary>
public class TurnedOnAgainTests
{
    private const string Classes = @"Software\Classes";
    private const string Program = @"C:\Users\Test\Zip\zip.exe";
    private const string Library = @"C:\Users\Test\Zip\zip.dll";
    private const string LibraryClass = "{23170F69-40C1-278A-1000-000100020000}";
    private const string Verb = @"HKCU\Software\Classes\*\shell\Zip";
    private const string Handler = @"HKCU\Software\Classes\Directory\shellex\ContextMenuHandlers\Zip";
    private const string ShellNew = @"HKCU\Software\Classes\.zipped\ShellNew";

    private static readonly UserSettings Again = new() { TurnsOffAgain = true };

    /// <summary>An item that is turned off for the user alone, by the menu it is in.</summary>
    private static readonly Dictionary<string, Action<FakeSystem>> OfUser = new(StringComparer.Ordinal)
    {
        ["command of all users"] = system => system.Registry.Add(OfAll(Verb), ("", "Zip")).Add(OfAll($@"{Verb}\command"), ("", $"\"{Program}\" \"%1\"")),
        ["extension of all users"] = system => system.Registry.Add(OfAll(Handler), ("", LibraryClass)),
        ["command"] = system => system.Registry.Add(Verb, ("", "Zip")).Add($@"{Verb}\command", ("", $"\"{Program}\" \"%1\"")),
        ["extension"] = system => system.Registry.Add(Handler, ("", LibraryClass)),
        ["new file"] = system => system.Registry.Add($@"HKCU\{Classes}\.zipped", ("", "Zip.zipped")).Add($@"HKCU\{Classes}\Zip.zipped", ("", "Zip")).Add(ShellNew, ("NullFile", "")),
    };

    /// <summary>What Windows heeds only once Explorer was started again, or may be the user's own.</summary>
    private static readonly Dictionary<string, (Action<FakeSystem> Install, Action<FakeSystem> TurnOn)> ForTheWindow = new(StringComparer.Ordinal)
    {
        ["package"] = (
            system => system.WithPackage(
                new InstalledPackage { FullName = "Zip_1", FamilyName = "Zip_abc", DisplayName = "Zip" },
                $"""<Package><FileExplorerContextMenus><ItemType Type="*"><Verb Id="Zip" Clsid="{LibraryClass}" /></ItemType></FileExplorerContextMenus><ComServer><SurrogateServer DisplayName="Zip"><Class Id="{LibraryClass}" Path="zip.dll" /></SurrogateServer></ComServer></Package>"""),
            system => system.Registry.DeleteValue(new RegistryLocation(Hive.CurrentUser, RegistryLocation.BlockedClasses), LibraryClass)),
        ["send to"] = (
            system => system.Files.Add(@"SendTo\Zip.lnk", FakeShortcuts.Text(Program)),
            system => system.Files.Remove(@"SendTo\Zip.lnk").Add(@"SendTo\Zip.lnk", FakeShortcuts.Text(Program))),
        ["win+x"] = (
            system => system.Files.Add(@"WinX\Group2\9 - Zip.lnk", FakeShortcuts.Text(Program, isForWinX: true)),
            system => system.Files.Remove(@"WinX\Group2\9 - Zip.lnk.off").Add(@"WinX\Group2\9 - Zip.lnk", FakeShortcuts.Text(Program, isForWinX: true))),
        ["open with"] = (
            system => system.Registry.Add($@"HKCU\{Classes}\Applications\zip.exe\shell\open\command", ("", $"\"{Program}\" \"%1\"")).Add($@"HKCU\{Classes}\Applications\zip.exe", ("FriendlyAppName", "Zip")),
            system => system.Registry.DeleteValue(new RegistryLocation(Hive.CurrentUser, $@"{Classes}\Applications\zip.exe"), "NoOpenWith")),
    };

    private readonly FakeClock _clock = new();
    private readonly FakeSeenMenus _seen = new();
    private readonly FakeSystem _system = CopyScenes.Full();
    private readonly FakeChangeLog _log;

    public TurnedOnAgainTests()
    {
        _log = new FakeChangeLog { Clock = _clock };
        _system.Registry.Clock = _clock;
        _system.WithFile(Program, new FileDetails("Zip", "Somebody", "Zip")).WithFile(Library, new FileDetails("Zip", "Somebody", "Zip"))
            .Registry.Add($@"HKCU\{Classes}\CLSID\{LibraryClass}\InprocServer32", ("", Library)).Add($@"HKCU\{Classes}\CLSID\{LibraryClass}", ("", "Zip"));
    }

    public static TheoryData<string> Items => [.. OfUser.Keys];

    public static TheoryData<string> ItemsForTheWindow => [.. ForTheWindow.Keys];

    /// <summary>An item, what has become of it since the copy was made, and whether the app has looked at the menus after it was restored.</summary>
    public static TheoryData<string, string, bool> ItemsOfCopies
    {
        get
        {
            var data = new TheoryData<string, string, bool>();
            foreach (var isLookedAt in new[] { true, false })
            {
                foreach (var item in new[] { "command", "extension", "new file", "open with", "send to", "win+x" })
                {
                    foreach (var before in new[] { "gone, as on a new computer", "on" })
                        data.Add(item, before, isLookedAt);
                }

                // The key that was put aside is still there, so only the new one is deleted.
                data.Add("extension", "registered again by an update", isLookedAt);
                data.Add("new file", "registered again by an update", isLookedAt);
                data.Add("command", "off by another program", isLookedAt);
            }

            return data;
        }
    }

    /// <summary>Another one each time, as when the app or the icon was started again.</summary>
    private MenuNews News => new(_system.Reader, _system.Registry, _system.Files, _log, _seen, _clock);

    private ChangeRunner Runner => new(_system.Registry, _system.Files, new ChangeWriter(_system.Registry, _system.Files), new ChangeWriter(_system.Registry), _log, _clock);

    [Theory]
    [MemberData(nameof(Items))]
    public void ItemThatAnUpdateRegistersAgain_IsTurnedOffAgain_OnlyWhenTheUserWishesThat(string item)
    {
        // Arrange
        OfUser[item](_system);
        Look();
        TurnOff();
        Look();
        _clock.Pass(TimeSpan.FromDays(40));

        // Act
        Update(item);
        var look = Look();

        // Assert
        var entry = look.Untold.Should().ContainSingle().Subject;
        (entry.Kind, entry.WasOffByUser, entry.IsRegisteredAnew, entry.TimesInADay).Should().Be((NewsKind.TurnedOn, true, true, 1));
        Decide(look, new UserSettings()).Should().Be((0, 0, 0), "nothing of it happens by itself");
        Decide(look, new UserSettings { TurnsOffNewItems = true }).Should().Be((0, 0, 0), "it is not new");
        Decide(look, Again).Should().Be((0, 1, 0));
        TurnOffAgain(look).Writes.NeedAdministrator.Should().BeFalse();
        _system.ReadCatalog().Items.Where(IsZip).Should().NotBeEmpty().And.OnlyContain(found => found.State == MenuItemState.Disabled);
        Look().Untold.Should().BeEmpty("the app itself has done that");
    }

    [Theory]
    [MemberData(nameof(Items))]
    [MemberData(nameof(ItemsForTheWindow))]
    public void ItemThatIsOff_IsToldOfWithTheChange_ForAsLongAsThatHolds(string item)
    {
        // Arrange
        Action<FakeSystem> install = OfUser.TryGetValue(item, out var ofUser) ? ofUser : ForTheWindow[item].Install;
        install(_system);
        var before = Off();

        // Act
        var change = TurnOff();
        var off = Off();
        var undone = Runner.Run(Runner.Plan(change));
        var on = Off();
        var again = Runner.Run(Runner.Plan(undone));
        var offAgain = Off();
        _log.Clear();
        var forgotten = Off();

        // Assert
        before.Should().NotBeEmpty().And.OnlyContain(told => told == null, "it is on");
        off.Should().OnlyContain(told => told!.Change!.Id == change.Id);
        on.Should().OnlyContain(told => told == null);
        offAgain.Should().OnlyContain(told => told!.Change!.Id == again.Id);
        forgotten.Should().OnlyContain(told => told!.Change == null, "nobody knows who did it");

        List<SwitchedOff?> Off() => Zips().ConvertAll(SwitchHistory.Read(_log, _system.Registry, _system.Files).Of);
    }

    [Theory]
    [InlineData("command")]
    [InlineData("extension")]
    [InlineData("command of all users")]
    public void ItemThatSomethingElseHasTurnedOff_IsNotToldOfAsOurs(string item)
    {
        // Arrange
        OfUser[item](_system);
        TurnOff();
        _clock.Pass(TimeSpan.FromHours(1));
        var turnedOn = Make(planner => planner.TurnOn(Zips(), "Zip"));
        _clock.Pass(TimeSpan.FromHours(1));

        // Act
        Runner.Run(Runner.Plan(turnedOn));
        var afterUndo = Zips().ConvertAll(History().Of);
        _clock.Pass(TimeSpan.FromHours(1));
        Make(planner => planner.TurnOn(Zips(), "Zip"));
        TurnOffElsewhere(item);
        var ofOther = Zips().ConvertAll(History().Of);

        // Assert
        afterUndo.Should().NotBeEmpty().And.OnlyContain(told => told == null, "it is off since the undo, and the date of the change is another one");
        ofOther.Should().NotBeEmpty().And.OnlyContain(told => told!.Change == null);

        SwitchHistory History() => SwitchHistory.Read(_log, _system.Registry, _system.Files);
    }

    [Theory]
    [MemberData(nameof(Items))]
    public void ItemThatAnInstallerTakesAwayFirst_AndRegistersMuchLater_IsTheSame(string item)
    {
        // Arrange
        OfUser[item](_system);
        Look();
        TurnOff();

        // Act
        Remove(Verb, Handler, ShellNew, OfAll(Verb), OfAll(Handler));
        var gone = Look();
        _clock.Pass(TimeSpan.FromMinutes(20));
        OfUser[item](_system);

        // Assert
        gone.News.Should().BeEmpty();
        Decide(Look(), Again).Should().Be((0, 1, 0));
    }

    /// <summary>What turns off an item of a package is a mark on its class. With another class the new version of the package is on, and the old item is gone for good.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ItemOfAPackageThatComesWithAnotherClass_IsToldOf_AlsoWhenNobodyHadSeenItOff(bool isLookedAt)
    {
        // Arrange
        ForTheWindow["package"].Install(_system);
        Look();
        TurnOff();
        if (isLookedAt)
            Look();
        _clock.Pass(TimeSpan.FromDays(1));

        // Act
        _system.WithoutPackage("Zip_1").WithPackage(
            new InstalledPackage { FullName = "Zip_2", FamilyName = "Zip_abc", DisplayName = "Zip" },
            """<Package><FileExplorerContextMenus><ItemType Type="*"><Verb Id="Zip" Clsid="{ABCDEF99-2222-3333-4444-555555555555}" /></ItemType></FileExplorerContextMenus><ComServer><SurrogateServer DisplayName="Zip"><Class Id="{ABCDEF99-2222-3333-4444-555555555555}" Path="zip.dll" /></SurrogateServer></ComServer></Package>""");
        var look = Look();

        // Assert
        var entry = look.Untold.Should().ContainSingle().Subject;
        (entry.Kind, entry.WasOffByUser).Should().Be((NewsKind.TurnedOn, true));
        Decide(look, Again).Should().Be((0, 0, 0), "others may go from the classic menu with it");
        MenuNews.OnAgain(look.Catalog, look.News).Should().ContainSingle("the window offers to turn it off again");
    }

    [Fact]
    public void ItemThatAnotherProgramHadTurnedOff_IsNotTheUsers()
    {
        // Arrange
        OfUser["command"](_system);
        Look();
        _system.Registry.Add(Verb, ("LegacyDisable", ""));
        Look();

        // Act
        Update("command");
        var look = Look();

        // Assert
        look.Untold.Should().ContainSingle().Which.WasOffByUser.Should().BeFalse();
        Decide(look, Again).Should().Be((0, 0, 0));
        MenuNews.OnAgain(look.Catalog, look.News).Should().BeEmpty();
    }

    [Fact]
    public void ItemThatWasTurnedOnSince_AndOffByAnotherProgram_IsNotTheUsersAnyMore()
    {
        // Arrange
        OfUser["command"](_system);
        Look();
        TurnOff();
        Look();
        OnlyTurnOn("command");
        Look();
        _system.Registry.Add(Verb, ("LegacyDisable", ""));
        Look();

        // Act
        Update("command");

        // Assert
        Look().Untold.Should().ContainSingle().Which.WasOffByUser.Should().BeFalse();
    }

    [Theory]
    [InlineData("in this app")]
    [InlineData("by undoing")]
    public void ItemTheUserHasTurnedOnSince_IsNotTheirsToKeepOff(string how)
    {
        // Arrange
        OfUser["command"](_system);
        Look();
        var change = TurnOff();
        Look();

        // Act
        if (how is "by undoing")
            Runner.Run(Runner.Plan(change));
        else
            Make(planner => planner.TurnOn(Zips(), "Zip"));
        var on = Look();
        Update("command");
        var updated = Look();
        _system.Registry.Add(Verb, ("LegacyDisable", ""));
        Look();
        Update("command");
        var later = Look();

        // Assert
        on.News.Should().BeEmpty();
        updated.News.Should().BeEmpty();
        later.Untold.Should().ContainSingle().Which.WasOffByUser.Should().BeFalse("another program had turned it off by then");
    }

    [Theory]
    [MemberData(nameof(Items))]
    public void ItemTheUserTurnsOn_AfterItWasTurnedOffAgain_IsNotOfferedToBeTurnedOffOnceMore(string item)
    {
        // Arrange
        OfUser[item](_system);
        ForTheWindow["send to"].Install(_system);
        Look();
        TurnOff();
        Look();
        Update(item);
        ForTheWindow["send to"].TurnOn(_system);
        var look = Look();
        TurnOffAgain(look);

        // Act: what "Leave it on" in the notification does, and the switch in the window
        Make(planner => planner.TurnOn([.. Zips().Where(found => found is not SendToItem)], "Zip"));
        ForTheWindow["send to"].TurnOn(_system);
        var catalog = _system.ReadCatalog();
        var inWindow = MenuNews.OnAgain(catalog, News.AsLeft(catalog, look.News));
        var next = Look();

        // Assert
        MenuNews.OnAgain(catalog, look.News).Should().HaveCount(2, "that is what the window knew before");
        inWindow.Should().ContainSingle().Which.Should().BeOfType<SendToItem>("the user has done nothing to this one");
        MenuNews.OnAgain(next.Catalog, next.News).Should().ContainSingle().Which.Should().BeOfType<SendToItem>();
        MenuNews.OnAgain(next.Catalog, News.Read()).Should().ContainSingle("the app knows it when it is opened the next time as well");
    }

    [Fact]
    public void ItemOfWhichTheUserUndoesTheOldChange_IsNotOfferedToBeTurnedOff_UntilItIsOnAgain()
    {
        // Arrange
        OfUser["command"](_system);
        Look();
        var old = TurnOff();
        Look();
        Update("command");
        var look = Look();

        // Act
        Runner.Run(Runner.Plan(old));
        var undone = Look();
        TurnOff();
        Look();
        Update("command");
        var again = Look();

        // Assert
        MenuNews.OnAgain(look.Catalog, look.News).Should().ContainSingle();
        MenuNews.OnAgain(undone.Catalog, undone.News).Should().BeEmpty();
        MenuNews.OnAgain(again.Catalog, again.News).Should().ContainSingle();
    }

    [Fact]
    public void ItemThatCannotBeReadWhole_IsNotSaidToBeOff_WithTheOthers()
    {
        // Arrange
        const string other = $@"HKCU\{Classes}\Drive\shellex\ContextMenuHandlers\Zip";
        OfUser["extension"](_system);
        _system.Registry.Add(other, ("", LibraryClass)).Add($@"{other}\Inner", ("", "x"));
        Look();
        TurnOff();
        Look();
        Update("extension");
        _system.Registry.Add(other, ("", LibraryClass)).Add($@"{other}\Inner", ("", "x")).Deny($@"{other}\Inner");
        var look = Look();
        var again = News.Decide(look, Again).Again;

        // Act
        var plan = _system.PlannerOf(look.Catalog).TurnOffAgain([.. again.Select(entry => MenuNews.ById(look.Catalog)[entry.Id])]);
        Runner.Make(plan);
        var off = MenuNews.Without(plan.LeftAlone, look.Catalog, again);

        // Assert
        again.Should().HaveCount(2);
        off.Select(entry => entry.Id).Should().Equal(@"Classic\Directory\shellex\ContextMenuHandlers\Zip");
        _system.ReadCatalog().Items.OfType<ShellExtension>().Where(item => item is { Key.Name: "Zip", State: MenuItemState.Enabled }).Should().ContainSingle().Which.Place.Should().Be(MenuPlace.Drive);
    }

    [Fact]
    public void ItemThatOpensFilesByNow_IsNotOfferedToBeTurnedOff()
    {
        // Arrange
        const string verb = $@"HKCU\{Classes}\Zip.zipped\shell\Zip";
        _system.WithFileType(".zipped", "Zip.zipped");
        _system.Registry.Add($@"HKCU\{Classes}\.zipped", ("", "Zip.zipped")).Add($@"HKCU\{Classes}\Zip.zipped\shell", ("", "open")).Add($@"HKCU\{Classes}\Zip.zipped\shell\open\command", ("", Program));
        RegisterAnew(_system, verb);
        Look();
        Make(planner => planner.TurnOff([_system.ReadCatalog(new CatalogScope(HasAllTypes: true)).ItemsOfTypes.Single(IsZip)], "Zip"));
        Look();
        RegisterAnew(_system, verb);
        var before = Look();

        // Act
        _system.Registry.Add($@"HKCU\{Classes}\Zip.zipped\shell", ("", "Zip"));
        var after = Look();

        // Assert
        MenuNews.OnAgain(before.Catalog, before.News).Should().ContainSingle();
        after.News.Should().ContainSingle().Which.WasOffByUser.Should().BeTrue();
        MenuNews.ById(after.Catalog)[after.News[0].Id].Lock.Should().Be(ItemLock.OpensFiles);
        MenuNews.OnAgain(after.Catalog, after.News).Should().BeEmpty();
    }

    [Fact]
    public void ItemTheUserTurnsOn_WhileItsProgramRegistersIt_IsLeftToThem()
    {
        // Arrange
        OfUser["extension"](_system);
        Look();
        TurnOff();
        Look();

        // Act
        Make(planner => planner.TurnOn(Zips(), "Zip"));
        Update("extension");

        // Assert
        Look().News.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(Items))]
    public void ItemThatIsOnlyTurnedOn_MayBeTheUsersDoing_AndIsLeftOn(string item)
    {
        // Arrange
        OfUser[item](_system);
        Look();
        TurnOff();
        Look();

        // Act: what other editors of the menus do
        OnlyTurnOn(item);
        var look = Look();

        // Assert
        var entry = look.Untold.Should().ContainSingle().Subject;
        (entry.WasOffByUser, entry.IsRegisteredAnew).Should().Be((true, false));
        Decide(look, Again).Should().Be((0, 0, 1));
        MenuNews.OnAgain(look.Catalog, look.News).Should().ContainSingle("the user may still turn it off with one press");
    }

    [Theory]
    [InlineData("extension")]
    [InlineData("new file")]
    public void ItemOfBothHives_OfWhichOnlyTheHalfOfTheUserIsMovedBack_IsLeftOn(string item)
    {
        // Arrange
        OfUser[item](_system);
        if (item is "extension")
            _system.Registry.Add(Handler.Replace("HKCU", "HKLM", StringComparison.Ordinal), ("", LibraryClass));
        else
            _system.Registry.Add(ShellNew.Replace("HKCU", "HKLM", StringComparison.Ordinal), ("NullFile", ""));
        Look();
        TurnOff();
        Look();

        // Act
        OnlyTurnOn(item);
        var look = Look();

        // Assert
        look.Untold.Should().ContainSingle().Which.WasOffByUser.Should().BeTrue();
        Decide(look, Again).Should().Be((0, 0, 1), "the half of all users that is still put aside says nothing of that of the user");
    }

    /// <summary>Windows leads what is written to the merged keys to that of the user, once they have one.</summary>
    [Theory]
    [InlineData("command of all users", false)]
    [InlineData("extension of all users", true)]
    public void InstallerThatWritesOverTheMarkOfTheUser_HasRegisteredTheItemAgain(string item, bool isOn)
    {
        // Arrange
        OfUser[item](_system);
        Look();
        TurnOff();
        Look();

        // Act
        _system.Registry.Add(item is "command of all users" ? Verb : Handler, ("", item is "command of all users" ? "Zip" : LibraryClass));
        var look = Look();
        var decision = Decide(look, Again);
        if (isOn)
            TurnOffAgain(look);
        _system.Registry.Add(item is "command of all users" ? Verb : Handler, ("", item is "command of all users" ? "Zip" : LibraryClass));

        // Assert
        decision.Should().Be((0, isOn ? 1 : 0, 0), "a command keeps its mark whatever else is written there");
        Decide(Look(), Again).Should().Be(decision, "and so it is the next time");
    }

    /// <summary>What was off for everybody is on for everybody again. The icon asks for no rights, and so does it for the user alone.</summary>
    [Theory]
    [InlineData("command of all users", true)]
    [InlineData("command of all users", false)]
    [InlineData("extension of all users", true)]
    [InlineData("extension of all users", false)]
    public void ItemThatWasOffForAllUsers_IsOffForThemAgain_ByTheWindow(string item, bool wasForAll)
    {
        // Arrange
        OfUser[item](_system);
        OfUser["new file"](_system);
        Look();
        Make(planner => planner.ForSeveral(wasForAll ? ChangeKind.TurnOffForAllUsers : ChangeKind.TurnOff, Zips()));
        Look();
        Update(item);
        _system.Registry.Add(ShellNew, ("NullFile", ""));
        var look = Look();
        var (planner, items, forAll) = (_system.PlannerOf(look.Catalog), MenuNews.OnAgain(look.Catalog, look.News), MenuNews.OnAgainForAll(look.Catalog, look.News));

        // Act
        var byIcon = planner.TurnOffAgain(items);
        var byWindow = planner.TurnOffAgain(items, forAll);
        Runner.Make(byWindow);

        // Assert
        items.Should().HaveCount(2);
        forAll.Should().HaveCount(wasForAll ? 1 : 0);
        byIcon.NeedsAdministrator.Should().BeFalse();
        (byWindow.NeedsAdministrator, byWindow.Kind, byWindow.ItemCount).Should().Be((wasForAll, ChangeKind.TurnOffAgain, 2));
        Zips().Should().OnlyContain(found => found.State == MenuItemState.Disabled);
        Zips().Single(found => found is not NewFileItem).IsOffForAll.Should().Be(wasForAll);
    }

    /// <summary>A program that was installed for one user and is for all now, or the other way round. The key that turned its item off is in the hive it has left.</summary>
    [Theory]
    [InlineData("extension", false)]
    [InlineData("extension", true)]
    [InlineData("new file", false)]
    [InlineData("new file", true)]
    [InlineData("extension of all users", false)]
    [InlineData("extension of all users", true)]
    public void ItemOfAProgramThatIsInstalledForOthersNow_IsTurnedOffAgain(string item, bool isLookedAt)
    {
        // Arrange
        OfUser[item](_system);
        Look();
        TurnOff();
        if (isLookedAt)
            Look();

        // Act
        _clock.Pass(TimeSpan.FromSeconds(5));
        Remove(OfAll(Handler));
        _system.Registry.Add(item switch { "extension" => OfAll(Handler), "new file" => OfAll(ShellNew), _ => Handler }, item is "new file" ? ("NullFile", "") : ("", LibraryClass));
        var look = Look();
        var decision = Decide(look, Again);
        TurnOffAgain(look);

        // Assert
        var entry = look.Untold.Should().ContainSingle().Subject;
        (entry.Kind, entry.WasOffByUser, entry.IsRegisteredAnew).Should().Be((NewsKind.TurnedOn, true, true));
        decision.Should().Be((0, item is "new file" ? 0 : 1, 0), "an item of New for all users takes administrator rights");
        MenuNews.OnAgain(_system.ReadCatalog(), look.News).Should().BeEmpty();
    }

    /// <summary>The key of all users was there before, and neither the user nor a program has done anything to it.</summary>
    [Fact]
    public void ExtensionThatIsShownByAKeyNobodyHasWritten_WhileThatOfTheUserIsAside_IsLeftOn()
    {
        // Arrange
        OfUser["extension"](_system);
        _system.Registry.Add(OfAll(Handler), ("", LibraryClass));
        Look();
        TurnOff();
        Look();

        // Act: an editor takes away the mark and knows nothing of the key that is aside
        Remove(Handler);

        // Assert
        Decide(Look(), Again).Should().Be((0, 0, 1));
    }

    [Fact]
    public void ExtensionThatIsLetGoElsewhere_AfterItWasBlocked_IsNotRegisteredAgain_InBothHives()
    {
        // Arrange
        OfUser["extension"](_system);
        _system.Registry.Add(OfAll(Handler), ("", LibraryClass));
        Look();
        Make(planner => planner.Block(Zips().OfType<ShellExtension>().First(), Hive.CurrentUser));
        Look();

        // Act
        LetGoElsewhere();

        // Assert
        Decide(Look(), Again).Should().Be((0, 0, 1));
    }

    [Fact]
    public void ItemThatWasUpdatedBeforeTheUserTurnedItOff_IsNotRegisteredAgain()
    {
        // Arrange
        OfUser["command"](_system);
        Look();

        // Act: all of it between two looks, as when only the window looks
        Update("command");
        TurnOff();
        OnlyTurnOn("command");

        // Assert
        Decide(Look(), Again).Should().Be((0, 0, 1));
    }

    [Fact]
    public void ItemThatKeepsComingBack_IsLeftOnTheThirdTimeWithinADay_AndTurnedOffAgainLater()
    {
        // Arrange
        OfUser["extension"](_system);
        Look();
        TurnOff();

        // Act
        List<(int, int, int)> decisions = [];
        foreach (var hours in new[] { 1, 5, 17, 25 })
        {
            _clock.Pass(TimeSpan.FromHours(hours));
            Update("extension");
            var look = Look();
            decisions.Add(Decide(look, Again));
            TurnOffAgain(look); // the third time it is the user who does it
        }

        // Assert
        decisions.Should().Equal((0, 1, 0), (0, 1, 0), (0, 0, 1), (0, 1, 0));
    }

    [Fact]
    public void ItemThatIsLeftOn_IsToldOnce()
    {
        // Arrange
        OfUser["extension"](_system);
        Look();
        TurnOff();
        foreach (var _ in Enumerable.Range(0, 2))
        {
            Update("extension");
            TurnOffAgain(Look());
        }

        // Act
        Update("extension");
        var third = Look();
        Update("extension");

        // Assert
        third.Untold.Should().ContainSingle().Which.TimesInADay.Should().Be(3);
        MenuNews.KeepsComingBack(third.Untold[0]).Should().BeTrue();
        Look().Untold.Should().BeEmpty("it is on, and stays so");
    }

    [Fact]
    public void ItemTurnedOffBeforeAnybodyKeptWhoDidIt_IsFoundInTheHistory()
    {
        // Arrange
        OfUser["command"](_system);
        OfUser["extension"](_system);
        _system.Registry.Add(Verb, ("LegacyDisable", ""));
        Look();
        Make(planner => planner.TurnOff([Zips().OfType<ShellExtension>().Single()], "Zip"));
        Look();
        _seen.Kept = _seen.Kept! with { Items = [.. _seen.Kept.Items.Select(item => item with { IsOffByUser = null })] };

        // Act
        Update("command");
        OfUser["extension"](_system);

        // Assert
        Look().Untold.Select(entry => (entry.Id.Contains("shellex", StringComparison.Ordinal), entry.WasOffByUser)).Should().BeEquivalentTo([(true, true), (false, false)]);
    }

    [Fact]
    public void ItemTurnedOffBeforeTheFirstLook_IsFoundInTheHistory()
    {
        // Arrange
        OfUser["command"](_system);
        TurnOff();
        _clock.Pass(TimeSpan.FromDays(10));
        Look();

        // Act
        Update("command");

        // Assert
        Decide(Look(), Again).Should().Be((0, 1, 0));
    }

    [Theory]
    [MemberData(nameof(Items))]
    public void ItemThatACopyHasTurnedOff_IsTheUsersAsWell(string item)
    {
        // Arrange
        OfUser[item](_system);
        TurnOff();
        var copy = CopyScenes.CopyOf(_system);
        Make(planner => planner.TurnOn(Zips(), "Zip"));
        Look();
        Restore(copy).Kind.Should().Be(ChangeKind.Restore);
        Look();

        // Act
        Update(item);

        // Assert
        Look().Untold.Should().ContainSingle().Which.WasOffByUser.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(ItemsOfCopies))]
    public void ItemThatIsOffInARestoredCopy_IsTheUsersAsWell(string item, string before, bool isLookedAt)
    {
        // Arrange
        Install();
        TurnOff();
        var copy = CopyScenes.CopyOf(_system);
        switch (before)
        {
            case "gone, as on a new computer":
                Uninstall();
                break;
            case "on":
                Make(planner => planner.TurnOn(Zips(), "Zip"));
                break;
            case "registered again by an update":
                Install();
                break;
            case "off by another program":
                Make(planner => planner.TurnOn(Zips(), "Zip"));
                _system.Registry.Add(Verb, ("LegacyDisable", ""));
                break;
        }

        _log.Clear();
        Look();
        var restored = Restore(copy);
        if (isLookedAt)
            Look();

        // Act
        _clock.Pass(TimeSpan.FromSeconds(1));
        Uninstall();
        Install();
        var look = Look();

        // Assert
        restored.Writes.Should().NotBeEmpty();
        var entry = look.Untold.Should().ContainSingle().Subject;
        (entry.Kind, entry.WasOffByUser).Should().Be((NewsKind.TurnedOn, true));

        void Install() => (OfUser.GetValueOrDefault(item) ?? ForTheWindow[item].Install)(_system);

        void Uninstall()
        {
            Remove(Verb, Handler, Handler.Replace("ContextMenuHandlers", "-ContextMenuHandlers", StringComparison.Ordinal), ShellNew, ShellNew.Replace("ShellNew", "-ShellNew", StringComparison.Ordinal), $@"HKCU\{Classes}\Applications\zip.exe");
            _system.Files.Remove(@"SendTo\Zip.lnk").Remove(@"WinX\Group2\9 - Zip.lnk").Remove(@"WinX\Group2\9 - Zip.lnk.off");
        }
    }

    [Fact]
    public void ExtensionThatIsBlockedInARestoredCopy_IsTheUsersAsWell_ThoughItsKeyComesBackAsItWas()
    {
        // Arrange
        OfUser["extension"](_system);
        Make(planner => planner.Block(Zips().OfType<ShellExtension>().Single(), Hive.CurrentUser));
        var copy = CopyScenes.CopyOf(_system);
        Make(planner => planner.TurnOn(Zips(), "Zip"));
        Remove(Handler);
        _log.Clear();
        Look();

        // Act
        Restore(copy);
        Look();
        _system.Registry.DeleteValue(new RegistryLocation(Hive.CurrentUser, RegistryLocation.BlockedClasses), LibraryClass);

        // Assert
        Look().Untold.Should().ContainSingle().Which.WasOffByUser.Should().BeTrue();
    }

    [Theory]
    [InlineData("command")]
    [InlineData("extension")]
    [InlineData("new file")]
    [InlineData("open with")]
    [InlineData("send to")]
    public void ItemThatIsOnInARestoredCopy_IsNotTheUsersToKeepOff(string item)
    {
        // Arrange
        (OfUser.GetValueOrDefault(item) ?? ForTheWindow[item].Install)(_system);
        var copy = CopyScenes.CopyOf(_system);
        TurnOff();
        Look();

        // Act
        Restore(copy);
        TurnOffElsewhere(item);
        Look();

        // Assert
        _seen.Kept!.Items.Single(seen => seen.Name is "Zip" or "Zip.zipped").IsOffByUser.Should().BeFalse("another program had turned it off by then");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ItemOfWhichACopyBringsBackOnlyOtherValues_StaysWhoseItWas(bool isOfUser)
    {
        // Arrange
        OfUser["command"](_system);
        if (isOfUser)
            TurnOff();
        else
            _system.Registry.Add(Verb, ("LegacyDisable", ""));
        var copy = CopyScenes.CopyOf(_system);
        _system.Registry.Add(Verb, ("Icon", "other.ico"), ("CommandFlags", 0x20)); // flags of which none turns it off
        Look();

        // Act
        Restore(copy).Writes.Should().HaveCount(2);
        Look();

        // Assert
        _seen.Kept!.Items.Single(seen => seen.Name is "Zip").IsOffByUser.Should().Be(isOfUser);
    }

    [Fact]
    public void CommandOfTheUser_ThatIsOffInARestoredCopy_IsOffInBothMenusByTheUser()
    {
        // Arrange
        Make(planner => planner.TurnOff([Both()], "Both"));
        var copy = CopyScenes.CopyOf(_system);
        Make(planner => planner.ForSeveral(ChangeKind.Delete, [Both()]));
        _log.Clear();
        Look();

        // Act
        Restore(copy);
        Look();
        _system.Registry.DeleteValue(RegistryLocation.ModernCommands.Child("WinContextMenuEditor.Both"), "TurnedOff");
        _system.Registry.DeleteValue(_system.ReadCatalog().Items.OfType<ShellVerb>().Single(verb => verb.Name == "Both").Key, "ProgrammaticAccessOnly");

        // Assert
        Look().Untold.Select(entry => (entry.Name, entry.WasOffByUser)).Should().Equal(("Both", true), ("Both", true));

        OwnCommand Both() => _system.ReadCatalog().OwnCommands.Single(own => own.Name == "Both");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ItemThatIsStillOff_WhenItsClassIsLetGo_StaysTheUsers(bool isUndone)
    {
        // Arrange
        const string other = $@"HKCU\{Classes}\Drive\shellex\ContextMenuHandlers\Other";
        OfUser["extension"](_system);
        _system.Registry.Add(other, ("", LibraryClass));
        Look();
        Make(planner => planner.TurnOff([OfFolders()], "Zip"));
        Look();
        _log.Clear(); // what is kept of the menus still tells it
        var block = Make(planner => planner.Block(OfFolders(), Hive.CurrentUser));
        Look();

        // Act
        if (isUndone)
            Runner.Run(Runner.Plan(block));
        else
            Make(planner => planner.TurnOn([_system.ReadCatalog().Items.OfType<ShellExtension>().Single(found => found.Key == Location(other))], "Zip"));
        Look();
        OfFolders().State.Should().Be(MenuItemState.Disabled);
        Update("extension");
        var look = Look();

        // Assert
        look.Untold.Should().ContainSingle().Which.WasOffByUser.Should().BeTrue();
        Decide(look, Again).Should().Be((0, 1, 0));
        MenuNews.OnAgain(look.Catalog, look.News).Should().ContainSingle();

        ShellExtension OfFolders() => _system.ReadCatalog().Items.OfType<ShellExtension>().Single(found => found.Key.Name == "Zip");
    }

    [Theory]
    [InlineData("*, Directory", "*, Directory, Drive")]
    [InlineData("Directory, *", "*, Directory, Drive")]
    [InlineData("*, Directory", "Drive, *, Directory")]
    [InlineData("*, Directory, Drive", "*, Directory")]
    [InlineData("Directory, *, Drive", "*, Directory")]
    public void ItemUnderAnotherKey_IsTheOneThatWasInTheSamePlace(string before, string after)
    {
        // Arrange: the first of them is the one the user turns off
        var (olds, news) = (before.Split(", "), after.Split(", "));
        foreach (var place in olds)
            Register(place, "Zip1");
        Look();
        Make(planner => planner.TurnOff([Zips().OfType<ShellVerb>().Single(verb => verb.Place.ClassKey == olds[0])], "Zip"));
        Look();

        // Act
        foreach (var place in olds)
            Remove(KeyIn(place, "Zip1"));
        foreach (var place in news)
            Register(place, "Zip2");
        var look = Look();
        var decision = News.Decide(look, Again);

        // Assert
        decision.Again.Select(entry => entry.Id).Should().Equal($@"Classic\{olds[0]}\shell\Zip2");
        look.Untold.Where(entry => entry.Kind is NewsKind.TurnedOn).Should().ContainSingle();
        look.Untold.Where(entry => entry.Kind is NewsKind.Added).Select(entry => entry.Id).Should().Equal(news.Except(olds).Select(place => $@"Classic\{place}\shell\Zip2"));
    }

    [Theory]
    [InlineData("in another place")]
    [InlineData("one of two it may have been")]
    [InlineData("one of two that may be it")]
    public void ItemUnderAnotherKey_ThatMayBeAnother_IsToldButLeftOn(string which)
    {
        // Arrange
        if (which is "one of two it may have been")
            Register("Directory", "Zip0");
        Register("Directory", "Zip1");
        Look();
        Make(planner => planner.TurnOff([Zips().OfType<ShellVerb>().Single(verb => verb.Key.Name is "Zip1")], "Zip"));
        Look();

        // Act
        Remove(KeyIn("Directory", "Zip1"), KeyIn("Directory", "Zip0"));
        Register(which is "in another place" ? "Drive" : "Directory", "Zip2");
        if (which is "one of two that may be it")
            Register("Directory", "Zip3");
        var look = Look();

        // Assert
        var entry = look.Untold.Where(found => found.Kind is NewsKind.TurnedOn).Should().ContainSingle().Subject;
        (entry.WasOffByUser, entry.IsRegisteredAnew).Should().Be((true, false));
        Decide(look, Again).Should().Be((0, 0, 1));
        MenuNews.OnAgain(look.Catalog, look.News).Should().ContainSingle("the user may turn it off with one press");
    }

    [Fact]
    public void ItemThatPartOfTheMenusStillHas_IsNotLookedForElsewhere_WhenItsPlaceIsGone()
    {
        // Arrange
        Register("*", "Zip1");
        Register("Directory", "Zip1");
        Look();
        Make(planner => planner.TurnOff([Zips().OfType<ShellVerb>().Single(verb => verb.Place.ClassKey is "*")], "Zip"));
        Look();

        // Act
        Remove(KeyIn("*", "Zip1"), KeyIn("Directory", "Zip1"));
        Register("Directory", "Zip2");

        // Assert
        Look().News.Should().BeEmpty("it was on there before");
    }

    [Fact]
    public void ItemTheAppTurnedOffWhenItWasNew_IsKeptOffAsWell()
    {
        // Arrange
        Look();
        OfUser["command"](_system);
        var added = Look();
        Decide(added, new UserSettings { TurnsOffNewItems = true, TurnsOffAgain = true }).Should().Be((1, 0, 0));
        TurnOff();
        Look();

        // Act
        Update("command");

        // Assert
        Decide(Look(), Again).Should().Be((0, 1, 0));
    }

    [Fact]
    public void ItemTheUserSwitchesWhileTheMenusAreRead_IsLeftToThem()
    {
        // Arrange
        OfUser["command"](_system);
        Look();
        TurnOff();
        Look();
        Update("command");
        var look = Look();

        // Act
        Make(planner => planner.TurnOff(Zips(), "Zip"));
        Make(planner => planner.TurnOn(Zips(), "Zip"));

        // Assert
        Decide(look, Again).Should().Be((0, 0, 0));
    }

    [Fact]
    public void ItemTurnedOffWhileTheMenusAreRead_AndRegisteredAgainAtOnce_IsTurnedOffAgain()
    {
        // Arrange
        OfUser["command"](_system);
        Look();
        TurnOff();
        Look();
        Update("command");
        var look = Look();

        // Act
        Make(planner => planner.TurnOff(Zips(), "Zip"));
        Update("command");

        // Assert
        Decide(look, Again).Should().Be((0, 1, 0), "the user has said once more that they want it off");
    }

    [Fact]
    public void ItemWhoseProgramComesLast_IsStillKnownAsRegisteredAgain()
    {
        // Arrange
        OfUser["command"](_system);
        Look();
        TurnOff();

        // Act
        _system.WithoutFile(Program);
        Update("command");
        var early = News.Look(waitsForPrograms: true);
        _clock.Pass(TimeSpan.FromSeconds(20));
        News.Look(waitsForPrograms: true).HasUnfinished.Should().BeTrue();
        _clock.Pass(TimeSpan.FromSeconds(20));
        _system.WithFile(Program, new FileDetails("Zip", "Somebody", "Zip"));
        var late = Look();

        // Assert
        (early.HasUnfinished, early.Untold.Count).Should().Be((true, 0));
        Decide(late, Again).Should().Be((0, 1, 0));
        late.Untold[0].TimesInADay.Should().Be(1);
    }

    [Fact]
    public void ItemTheUserDeleted_IsNew_AlsoWhenItsProgramComesLast()
    {
        // Arrange
        OfUser["command"](_system);
        Look();
        Make(planner => planner.ForSeveral(ChangeKind.Delete, [Zips().Single()]));

        // Act
        _system.WithoutFile(Program);
        OfUser["command"](_system);
        _clock.Pass(TimeSpan.FromSeconds(5));
        News.Look(waitsForPrograms: true).HasUnfinished.Should().BeTrue();
        _clock.Pass(TimeSpan.FromSeconds(20));

        // Assert
        Look().Untold.Should().ContainSingle().Which.Kind.Should().Be(NewsKind.Added);
    }

    [Theory]
    [MemberData(nameof(ItemsForTheWindow))]
    public void ItemThatIsNotForTheUserAlone_IsOnlyTold_AndTurnedOffAgainWithTheRest_AsOneChange(string item)
    {
        // Arrange
        ForTheWindow[item].Install(_system);
        OfUser["new file"](_system);
        Look();
        TurnOff();
        Look();

        // Act
        ForTheWindow[item].TurnOn(_system);
        Update("new file");
        var look = Look();
        var decision = Decide(look, Again);
        var before = _system.Registry.Snapshot;
        var items = MenuNews.OnAgain(look.Catalog, look.News);
        var change = TurnOffAgain(look);
        var off = News.Look(waitsForPrograms: false);
        Runner.Run(Runner.Plan(change));

        // Assert
        decision.Should().Be((0, 1, 0), "that is the one of the user alone");
        items.Should().HaveCount(2);
        (change.Kind, change.Subject, change.ItemCount).Should().Be((ChangeKind.TurnOffAgain, "", 2));
        MenuNews.OnAgain(off.Catalog, look.News).Should().BeEmpty();
        off.Untold.Should().BeEmpty();
        _system.Registry.Snapshot.Should().Be(before);
        Look().Untold.Should().BeEmpty("the user has undone it");
    }

    [Fact]
    public void SubmenuOfWhichOneEntryWasTurnedOff_WasNotTurnedOffItself()
    {
        // Arrange
        Install();
        Look();
        Runner.Make(new CommandPlanner(_system.Registry).SwitchEntry([new CommandKey(MenuPlace.AllFiles, Location(Verb))], index: 0, "1", "Pack", isOn: false)).Writes.Should().ContainSingle();

        // Act
        Remove(Verb);
        Install();

        // Assert
        Look().News.Should().BeEmpty("the whole submenu would be turned off for it");

        void Install() => _system.Registry.Add(Verb, ("MUIVerb", "Zip"), ("SubCommands", "")).Add($@"{Verb}\shell\1", ("MUIVerb", "Pack")).Add($@"{Verb}\shell\1\command", ("", Program));
    }

    /// <summary>What the user does to an item later may have nothing to do with whether it is on.</summary>
    [Theory]
    [InlineData("an entry is switched", false)]
    [InlineData("an entry is switched", true)]
    [InlineData("the icon is another one", false)]
    [InlineData("the icon is another one", true)]
    public void SubmenuThatIsChangedAfterItWasTurnedOff_IsToldWhenItIsOnAgain(string later, bool isLookedAt)
    {
        // Arrange
        _system.Registry.Add(Verb, ("MUIVerb", "Zip"), ("SubCommands", "")).Add($@"{Verb}\shell\1", ("MUIVerb", "Pack")).Add($@"{Verb}\shell\1\command", ("", Program));
        Look();
        TurnOff();
        if (isLookedAt)
            Look();
        _clock.Pass(TimeSpan.FromSeconds(1));
        CommandKey[] keys = [new CommandKey(MenuPlace.AllFiles, Location(Verb))];
        var commands = new CommandPlanner(_system.Registry);
        var settings = new CommandReader(_system.Registry, _system, _system).Read(keys)!.Settings;
        Runner.Make(later is "an entry is switched" ? commands.SwitchEntry(keys, index: 0, "1", "Pack", isOn: false) : commands.Edit(keys, settings, settings with { Icon = "other.ico" })).Writes.Should().ContainSingle();

        // Act
        OnlyTurnOn("command");
        var look = Look();

        // Assert
        var entry = look.Untold.Should().ContainSingle().Subject;
        (entry.Kind, entry.WasOffByUser).Should().Be((NewsKind.TurnedOn, true));
        MenuNews.OnAgain(look.Catalog, look.News).Should().ContainSingle();
    }

    /// <summary>One class may stand behind an extension and a command of the modern menu, and be let go for the sake of either.</summary>
    [Theory]
    [InlineData("turned on")]
    [InlineData("undone")]
    [InlineData("turned on long ago")]
    public void ExtensionThatIsTurnedOff_AfterItsClassWasLetGo_IsToldWhenItIsOnAgain(string how)
    {
        // Arrange
        OfUser["extension"](_system);
        Look();
        var block = Make(planner => planner.Block(Zips().OfType<ShellExtension>().Single(), Hive.CurrentUser));
        if (how is "undone")
            Runner.Run(Runner.Plan(block));
        else
            Make(planner => planner.TurnOn(Zips(), "Zip"));
        if (how is "turned on long ago")
            Look();
        TurnOff();

        // Act
        Update("extension");
        var look = Look();

        // Assert
        look.Untold.Should().ContainSingle().Which.WasOffByUser.Should().BeTrue();
        Decide(look, Again).Should().Be((0, 1, 0));
    }

    [Fact]
    public void ExtensionThatIsBlocked_AfterItWasTurnedOffAndOn_IsToldWhenItsClassIsLetGo()
    {
        // Arrange
        OfUser["extension"](_system);
        Look();
        TurnOff();
        Make(planner => planner.TurnOn(Zips(), "Zip"));
        Make(planner => planner.Block(Zips().OfType<ShellExtension>().Single(), Hive.CurrentUser));

        // Act
        LetGoElsewhere();

        // Assert
        Look().Untold.Should().ContainSingle().Which.WasOffByUser.Should().BeTrue();
    }

    [Fact]
    public void ExtensionTheUserTurnsOn_AfterSomethingElseHasLetGoOfItsClass_IsNoNews()
    {
        // Arrange
        OfUser["extension"](_system);
        Look();
        Make(planner => planner.Block(Zips().OfType<ShellExtension>().Single(), Hive.CurrentUser));
        LetGoElsewhere();

        // Act
        TurnOff();
        Make(planner => planner.TurnOn(Zips(), "Zip"));

        // Assert
        Look().News.Should().BeEmpty("the user has turned it on last");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ShortcutOfWindowsThatWasTurnedOff_IsNoNews_WhenTheUserBringsBackWhatWindowsHas(bool isLookedAt)
    {
        // Arrange
        Look();
        Make(planner => planner.TurnOff([_system.ReadCatalog().Items.OfType<WinXItem>().Single(item => item.Name == "Search")], "Search"));
        if (isLookedAt)
            Look();

        // Act
        Make(planner => planner.WinX.BringBackDefaults());

        // Assert
        _system.ReadCatalog().Items.OfType<WinXItem>().Single(item => item.Name == "Search").State.Should().Be(MenuItemState.Enabled);
        Look().News.Should().BeEmpty();
    }

    [Theory]
    [InlineData("command", true)]
    [InlineData("command", false)]
    [InlineData("extension", true)]
    [InlineData("extension", false)]
    [InlineData("new file", true)]
    [InlineData("new file", false)]
    public void ItemThatIsOnInARestoredCopy_WasNotTurnedOff_WhateverBecomesOfItLater(string item, bool isGone)
    {
        // Arrange
        OfUser[item](_system);
        var copy = CopyScenes.CopyOf(_system);
        Look();
        TurnOff();
        if (isGone)
            Remove(Verb, Handler, Handler.Replace("ContextMenuHandlers", "-ContextMenuHandlers", StringComparison.Ordinal), ShellNew, ShellNew.Replace("ShellNew", "-ShellNew", StringComparison.Ordinal));

        // Act: the program changes something of it that has nothing to do with whether it is on
        Restore(copy);
        _system.Registry.Add(item switch { "command" => Verb, "extension" => Handler, _ => ShellNew }, ("Icon", "other.ico"));
        var changed = Look();
        TurnOffElsewhere(item);
        Look();
        Update(item);
        var look = Look();

        // Assert
        changed.News.Should().BeEmpty();
        look.Untold.Should().ContainSingle().Which.WasOffByUser.Should().BeFalse("the user has it on in the copy");
        Decide(look, Again).Should().Be((0, 0, 0));
    }

    [Fact]
    public void ItemOfTheSameName_IsNew_WhenTheOneBeforeItWasFoundUnderAnotherKey()
    {
        // Arrange
        Register("*", "Zip1");
        Look();
        Remove(KeyIn("*", "Zip1"));
        Register("*", "Zip2");
        Look().News.Should().BeEmpty("it is the same item");

        // Act
        Register("*", "Zip3");
        var look = Look();

        // Assert
        look.Untold.Select(entry => (entry.Kind, entry.Id)).Should().Equal((NewsKind.Added, @"Classic\*\shell\Zip3"));
    }

    [Fact]
    public void CommandOfTheUser_IsTurnedOffAsAWhole()
    {
        // Arrange
        Look();
        Make(planner => planner.TurnOff([_system.ReadCatalog().OwnCommands.Single(own => own.Name == "Both")], "Both"));
        Look();

        // Act
        _system.Registry.DeleteValue(RegistryLocation.ModernCommands.Child("WinContextMenuEditor.Both"), "TurnedOff");
        _system.Registry.DeleteValue(_system.ReadCatalog().Items.OfType<ShellVerb>().Single(verb => verb.Name == "Both").Key, "ProgrammaticAccessOnly");
        var look = Look();
        var decision = Decide(look, Again);
        var change = TurnOffAgain(look);

        // Assert
        decision.Should().Be((0, 0, 0), "a command of the user is no program's");
        (change.Subject, change.ItemCount).Should().Be(("Both", 1));
        _system.ReadCatalog().OwnCommands.Single(own => own.Name == "Both").State.Should().Be(MenuItemState.Disabled);
    }

    private static string OfAll(string key) => key.Replace("HKCU", "HKLM", StringComparison.Ordinal);

    private void LetGoElsewhere() => _system.Registry.DeleteValue(new RegistryLocation(Hive.CurrentUser, RegistryLocation.BlockedClasses), LibraryClass);

    private static bool IsZip(MenuItem item) => item.Name is "Zip" or "Zip.zipped";

    private static RegistryLocation Location(string path) => new(path.StartsWith("HKLM", StringComparison.Ordinal) ? Hive.LocalMachine : Hive.CurrentUser, path[5..]);

    /// <summary>What an installer does that takes away the old version first. It knows nothing of the keys and values that turn an item off.</summary>
    private static void RegisterAnew(FakeSystem system, string verb)
    {
        Remove(system, Location(verb));
        system.Registry.Add(verb, ("", "Zip")).Add($@"{verb}\command", ("", $"\"{Program}\" \"%1\""));
    }

    private static void Remove(FakeSystem system, RegistryLocation key)
    {
        if (system.Registry.Read(key) is not { } content)
            return;

        foreach (var name in content.SubKeys)
            Remove(system, key.Child(name));
        system.Registry.DeleteKey(key);
    }

    private static string KeyIn(string place, string name) => $@"HKCU\{Classes}\{place}\shell\{name}";

    private void Register(string place, string name) => _system.Registry.Add(KeyIn(place, name), ("", "Zip")).Add($@"{KeyIn(place, name)}\command", ("", $"\"{Program}\" \"%1\""));

    private void TurnOffElsewhere(string item)
    {
        switch (item)
        {
            case "command":
                _system.Registry.Add(Verb, ("LegacyDisable", ""));
                break;
            case "command of all users":
                _system.Registry.Add(OfAll(Verb), ("LegacyDisable", ""));
                break;
            case "extension of all users":
                Remove(OfAll(Handler));
                _system.Registry.Add(OfAll(Handler.Replace("ContextMenuHandlers", "-ContextMenuHandlers", StringComparison.Ordinal)), ("", LibraryClass));
                break;
            case "extension":
                Remove(Handler);
                _system.Registry.Add(Handler.Replace("ContextMenuHandlers", "-ContextMenuHandlers", StringComparison.Ordinal), ("", LibraryClass));
                break;
            case "new file":
                Remove(ShellNew);
                _system.Registry.Add(ShellNew.Replace("ShellNew", "-ShellNew", StringComparison.Ordinal), ("NullFile", ""));
                break;
            case "open with":
                _system.Registry.Add($@"HKCU\{Classes}\Applications\zip.exe", ("NoOpenWith", ""));
                break;
            default:
                _system.Files.Remove(@"SendTo\Zip.lnk").Add(@"SendTo\Zip.lnk", FakeShortcuts.Text(Program), FileAttributes.Hidden);
                break;
        }
    }

    private Change Restore(MenuCopy copy)
    {
        _clock.Pass(TimeSpan.FromSeconds(1));
        var comparer = CopyScenes.ComparerOf(_system);
        var comparison = comparer.Compare(copy, isOwn: true);
        return Runner.Make(comparer.Plan(comparison, comparison.Differences, "copy"));
    }

    private void Remove(params string[] keys) => Array.ForEach(keys, key => Remove(_system, Location(key)));

    private void Update(string item)
    {
        Remove(Verb, Handler, ShellNew, OfAll(Verb), OfAll(Handler));
        OfUser[item](_system);
    }

    private void OnlyTurnOn(string item)
    {
        switch (item)
        {
            case "command" or "command of all users":
                _system.Registry.DeleteValue(Location(Verb), "ProgrammaticAccessOnly");
                break;
            case "extension of all users":
                Remove(Handler);
                break;
            case "extension":
                Remove(Handler.Replace("ContextMenuHandlers", "-ContextMenuHandlers", StringComparison.Ordinal));
                OfUser[item](_system);
                break;
            default:
                Remove(ShellNew.Replace("ShellNew", "-ShellNew", StringComparison.Ordinal));
                OfUser[item](_system);
                break;
        }
    }

    private NewsLook Look()
    {
        _clock.Pass(TimeSpan.FromSeconds(5));
        return News.Look(waitsForPrograms: false);
    }

    /// <summary>How many are turned off as new ones, how many again, and how many are left on.</summary>
    private (int New, int Again, int LeftOn) Decide(NewsLook look, UserSettings settings)
    {
        var decision = News.Decide(look, settings);
        return (decision.New.Count, decision.Again.Count, decision.LeftOn.Count);
    }

    private List<MenuItem> Zips() => [.. _system.ReadCatalog().Items.Where(IsZip)];

    private Change TurnOff() => Make(planner => planner.TurnOff(Zips(), "Zip"));

    private Change TurnOffAgain(NewsLook look) => Make(planner => planner.TurnOffAgain(MenuNews.OnAgain(look.Catalog, look.News)));

    private Change Make(Func<ChangePlanner, ChangePlan> plan)
    {
        _clock.Pass(TimeSpan.FromSeconds(1));
        return Runner.Make(plan(_system.PlannerOf(_system.ReadCatalog(new CatalogScope(HasAllTypes: true)))));
    }
}
