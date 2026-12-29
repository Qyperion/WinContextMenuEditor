using AwesomeAssertions;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.Application.Copies;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.News;

public class MenuNewsTests
{
    private const string Classes = @"Software\Classes";
    private const string Program = @"C:\Program Files\7-Zip\7zFM.exe";
    private const string Library = @"C:\Program Files\7-Zip\7-zip.dll";
    private const string LibraryClass = "{23170F69-40C1-278A-1000-000100020000}";

    /// <summary>What another program does to a menu, by the menu.</summary>
    private static readonly Dictionary<string, Action<FakeSystem>> Installers = new(StringComparer.Ordinal)
    {
        ["command"] = system => Command(system, $@"HKLM\{Classes}\*\shell\7-Zip"),
        ["command of the user"] = system => Command(system, $@"HKCU\{Classes}\Directory\shell\7-Zip"),
        ["extension"] = system => system.Registry.Add($@"HKLM\{Classes}\Folder\shellex\ContextMenuHandlers\7-Zip", ("", LibraryClass)),
        ["extension for dragging"] = system => system.Registry.Add($@"HKLM\{Classes}\Drive\shellex\DragDropHandlers\7-Zip", ("", LibraryClass)),
        ["command of a type"] = system => Command(system, $@"HKLM\{Classes}\txtfile\shell\7-Zip"),
        ["command of programs"] = system => Command(system, $@"HKLM\{Classes}\exefile\shell\7-Zip"),
        ["command of a kind"] = system => Command(system, $@"HKLM\{Classes}\SystemFileAssociations\image\shell\7-Zip"),
        ["new file"] = system => system.Registry.Add($@"HKLM\{Classes}\.7z", ("", "7-Zip.7z")).Add($@"HKLM\{Classes}\.7z\ShellNew", ("NullFile", "")).Add($@"HKLM\{Classes}\7-Zip.7z", ("", "7-Zip"))
            .Add($@"HKLM\{Classes}\7-Zip.7z\shell\open\command", ("", $"\"{Program}\" \"%1\"")).Add($@"HKLM\{Classes}\7-Zip.7z\DefaultIcon", ("", Program)),
        ["send to"] = system => system.Files.Add(@"SendTo\7-Zip.lnk", FakeShortcuts.Text(Program)),
        ["win+x"] = system => system.Files.Add(@"WinX\Group2\9 - 7-Zip.lnk", FakeShortcuts.Text(Program, isForWinX: true)),
        ["open with"] = system => system.Registry.Add($@"HKLM\{Classes}\Applications\7zFM.exe\shell\open\command", ("", $"\"{Program}\" \"%1\"")).Add($@"HKLM\{Classes}\Applications\7zFM.exe", ("FriendlyAppName", "7-Zip")),
        ["package"] = Package,
    };

    private readonly FakeClock _clock = new();
    private readonly FakeSeenMenus _seen = new();
    private readonly FakeSystem _system = CopyScenes.Full();
    private readonly FakeChangeLog _log;

    public MenuNewsTests()
    {
        _log = new FakeChangeLog { Clock = _clock };
        _system.WithFile(Program, new FileDetails("7-Zip", "Igor Pavlov", "7-Zip File Manager")).WithFile(Library, new FileDetails("7-Zip", "Igor Pavlov", "7-Zip Shell Extension"))
            .Registry.Add($@"HKLM\{Classes}\CLSID\{LibraryClass}\InprocServer32", ("", Library)).Add($@"HKLM\{Classes}\CLSID\{LibraryClass}", ("", "7-Zip"));
    }

    public static TheoryData<string> Menus => [.. Installers.Keys];

    private MenuNews News => new(_system.Reader, _system.Registry, _system.Files, _log, _seen, _clock);

    private ChangeRunner Runner => new(_system.Registry, _system.Files, new ChangeWriter(_system.Registry, _system.Files), new ChangeWriter(_system.Registry), _log, _clock);

    [Fact]
    public void FirstLook_TellsNothing_AndNeitherDoesTheNext()
    {
        // Act
        var (first, next) = (Look(), Look());

        // Assert
        first.News.Should().BeEmpty();
        next.News.Should().BeEmpty();
        _seen.Kept!.Items.Should().HaveCountGreaterThan(10);
    }

    [Theory]
    [MemberData(nameof(Menus))]
    public void ItemOfAnotherProgram_IsToldOnce_ByItsName(string menu)
    {
        // Arrange
        Look();
        var last = _seen.Kept!.Time;
        _clock.Pass(TimeSpan.FromDays(3));

        // Act
        Installers[menu](_system);
        var look = Look();

        // Assert
        var entry = look.Untold.Should().ContainSingle().Subject;
        (entry.Kind, entry.Name, entry.App, entry.Since).Should().Be((NewsKind.Added, "7-Zip", "7-Zip", last));
        MenuNews.ById(look.Catalog)[entry.Id].Name.Should().Be("7-Zip");
        var next = Look();
        next.Untold.Should().BeEmpty("it is told once");
        next.News.Should().Equal(new[] { entry with { IsTold = true } }, "nobody has looked at it yet");
        News.Forget(next.News);
        Look().News.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(Menus))]
    public void ItemThatIsGoneForAWhile_IsNoNews_ButOneThatIsInstalledAnew(string menu)
    {
        // Arrange
        Installers[menu](_system);
        Look();

        // Act
        Uninstall();
        var gone = Look();
        _clock.Pass(TimeSpan.FromDays(1));
        Installers[menu](_system);
        var updated = Look();
        Uninstall();
        Look();
        _clock.Pass(TimeSpan.FromDays(30));
        Look();
        Installers[menu](_system);
        var installed = Look();

        // Assert
        gone.News.Should().BeEmpty();
        updated.News.Should().BeEmpty();
        installed.Untold.Should().ContainSingle().Which.Name.Should().Be("7-Zip");
    }

    [Fact]
    public void ItemNobodyHasLookedAt_IsNotListedWhileItIsGone_AndIsListedAgain_WithoutBeingToldTwice()
    {
        // Arrange
        Look();
        Installers["command"](_system);
        Look();

        // Act
        Uninstall();
        var gone = (Look().News, News.Read());
        Installers["command"](_system);
        var back = Look();

        // Assert
        gone.News.Should().BeEmpty();
        gone.Item2.Should().BeEmpty();
        back.News.Should().ContainSingle();
        back.Untold.Should().BeEmpty();
    }

    [Fact]
    public void KeyThatMayNotBeRead_KeepsNoOtherItemFromBeingTold()
    {
        // Arrange
        Look();
        _system.Registry.Deny($@"HKLM\{Classes}\txtfile\shell");

        // Act
        Installers["command"](_system);

        // Assert
        Look().Untold.Should().ContainSingle().Which.Name.Should().Be("7-Zip");
    }

    [Fact]
    public void NothingIsKept_WhenTheUserHasRemovedIt()
    {
        // Arrange
        Look();
        Installers["command"](_system);
        var news = Look().News;
        _seen.Clear();
        _seen.IsClosed = true;

        // Act and assert
        News.Forget(news);
        _seen.Kept.Should().BeNull();
    }

    [Fact]
    public void UpdatedProgram_WithAnotherCommandFileAndKey_IsNoNews()
    {
        // Arrange
        const string versioned = $@"HKLM\{Classes}\Tool.txt.1\shell\convert";
        Installers["command"](_system);
        _system.WithFileType(".tool", "Tool.txt.1");
        _system.Registry.Add($@"HKLM\{Classes}\.tool", ("", "Tool.txt.1"));
        Command(_system, versioned, "Convert");
        Package(_system);
        Look();

        // Act
        _system.WithFile(@"C:\Program Files\7-Zip\25\7zFM.exe", new FileDetails("7-Zip", "Igor Pavlov", "7-Zip 25"));
        _system.Registry.Add($@"HKLM\{Classes}\*\shell\7-Zip\command", ("", @"""C:\Program Files\7-Zip\25\7zFM.exe"" /new ""%1""")).Add($@"HKLM\{Classes}\*\shell\7-Zip", ("Icon", "new.ico"));
        Remove(_system, versioned);
        Command(_system, versioned.Replace("Tool.txt.1", "Tool.txt.2", StringComparison.Ordinal), "Convert");
        _system.WithFileType(".tool", "Tool.txt.2");
        var look = Look();

        // Assert
        look.News.Should().BeEmpty();
        _system.ReadCatalog(new WinContextMenuEditor.Application.Catalog.CatalogScope(HasAllTypes: true)).ItemsOfTypes.Should().Contain(item => item.Name == "Convert");
        Look().News.Should().BeEmpty();
    }

    [Fact]
    public void ItemThatWasTurnedOff_IsTold_WhenItsProgramTurnsItOn()
    {
        // Arrange
        foreach (var menu in new[] { "command", "extension", "send to" })
            Installers[menu](_system);
        Look();
        var turnedOff = Make(planner => planner.TurnOff([.. Items("7-Zip")], "7-Zip"));

        // Act
        _system.Registry.DeleteValue(Key(@"*\shell\7-Zip").In(Hive.CurrentUser), "ProgrammaticAccessOnly");
        _system.Registry.Add($@"HKCU\{Classes}\Folder\shellex\ContextMenuHandlers\7-Zip", ("", LibraryClass)); // over the mark, as installers do that write to the merged keys
        var look = Look();

        // Assert
        turnedOff.State.Should().Be(ChangeState.Done);
        look.Untold.Select(entry => (entry.Kind, entry.Name, entry.App)).Should().Equal((NewsKind.TurnedOn, "7-Zip", "7-Zip"), (NewsKind.TurnedOn, "7-Zip", "7-Zip"));
        MenuNews.ById(look.Catalog)[look.Untold[1].Id].State.Should().Be(MenuItemState.Enabled, "it is about the one that is in the menu");
        Look().Untold.Should().BeEmpty();
    }

    [Fact]
    public void ItemThatWasTurnedOffLongAgo_IsTold_WhenItIsOn()
    {
        // Arrange
        Installers["package"](_system);
        Make(planner => planner.TurnOff([.. Items("7-Zip")], "7-Zip"));
        Look();
        _clock.Pass(TimeSpan.FromDays(100));

        // Act
        _system.Registry.DeleteValue(new RegistryLocation(Hive.CurrentUser, RegistryLocation.BlockedClasses), LibraryClass);

        // Assert
        Look().Untold.Should().ContainSingle().Which.Kind.Should().Be(NewsKind.TurnedOn);
    }

    [Fact]
    public void ItemTheUserDeleted_IsTold_WhenItsProgramPutsItBack()
    {
        // Arrange
        Installers["command"](_system);
        Look();
        Make(planner => planner.ForSeveral(ChangeKind.Delete, [Items("7-Zip").Single()]));
        Look();

        // Act
        Installers["command"](_system);

        // Assert
        Look().Untold.Should().ContainSingle().Which.Kind.Should().Be(NewsKind.Added);
    }

    [Fact]
    public void ShortcutTheUserGivesTheNameOfAnother_IsNoNews()
    {
        // Arrange
        Installers["win+x"](_system);
        Look();

        // Act
        Make(planner => planner.WinX.Add(new ShortcutSettings("7-Zip", Program, "-new", ""), "Group2"));
        var added = Look();
        Make(planner => planner.TurnOff([_system.ReadCatalog().Items.OfType<WinXItem>().Single(item => item.Label == "7-Zip #2")], "7-Zip"));
        Look();
        Make(planner => planner.TurnOn([_system.ReadCatalog().Items.OfType<WinXItem>().Single(item => item.Label == "7-Zip #2")], "7-Zip"));

        // Assert
        added.News.Should().BeEmpty();
        Look().News.Should().BeEmpty();
    }

    [Fact]
    public void ItemOfAClassTheUserHasJustUnblocked_IsTold()
    {
        // Arrange
        Installers["extension"](_system);
        _system.Registry.Add($@"HKCU\{RegistryLocation.BlockedClasses}", (LibraryClass, ""));
        Look();

        // Act
        Make(planner => planner.TurnOn([.. Items("7-Zip")], "7-Zip"));
        Installers["extension for dragging"](_system);

        // Assert
        Look().Untold.Should().ContainSingle().Which.Id.Should().Contain("DragDropHandlers");
    }

    [Fact]
    public void ItemThatIsAddedWhileTheUserChangesOthers_IsTold()
    {
        // Arrange
        Look();

        // Act
        Installers["command"](_system);
        Make(planner => planner.TurnOff([.. Items("Tool")], "Tool"));
        Installers["send to"](_system);

        // Assert
        Look().Untold.Select(entry => entry.Name).Should().Equal("7-Zip", "7-Zip");
    }

    [Theory]
    [InlineData("7-Zip")]
    [InlineData(null)]
    public void ItemWhoseProgramIsNotThereYet_IsToldLater(string? app)
    {
        // Arrange
        Look();
        _system.WithoutFile(Program);
        Installers["command"](_system);

        // Act
        var early = News.Look(waitsForPrograms: true);
        if (app is not null)
            _system.WithFile(Program, new FileDetails(app, null, null));
        var late = Look();

        // Assert
        (early.HasUnfinished, early.News.Count).Should().Be((true, 0));
        late.HasUnfinished.Should().BeFalse();
        late.Untold.Should().ContainSingle().Which.App.Should().Be(app);
    }

    [Fact]
    public void ExtensionThatExplorerCannotLoad_IsNewsOnceItCan()
    {
        // Arrange
        const string library = @"C:\7-Zip\7-zip.dll", classId = "{ABCDEF01-2222-3333-4444-999999999999}";
        Look();
        _system.WithFile(library, new FileDetails("7-Zip", null, null)).Fits[library] = LibraryFit.Foreign;
        _system.Registry.Add(@"HKLM\Software\Classes\*\shellex\ContextMenuHandlers\7-Zip", ("", classId)).Add($@"HKLM\Software\Classes\CLSID\{classId}\InprocServer32", ("", library));

        // Act
        var early = News.Look(waitsForPrograms: true);
        _system.Fits.Clear();
        var late = Look();

        // Assert
        (early.HasUnfinished, early.News.Count).Should().Be((false, 0), "no menu has it, and nothing more is to come");
        late.Untold.Should().ContainSingle().Which.App.Should().Be("7-Zip");
    }

    [Fact]
    public void ItemThatWasTurnedOff_IsNotForgotten_WhileItsProgramIsMissing()
    {
        // Arrange
        Installers["command"](_system);
        Look();
        Make(planner => planner.TurnOff([.. Items("7-Zip")], "7-Zip"));
        Look();
        var known = _seen.Kept!.Items.Count;

        // Act
        _system.WithoutFile(Program);
        _system.Registry.DeleteValue(Key(@"*\shell\7-Zip").In(Hive.CurrentUser), "ProgrammaticAccessOnly");
        var early = News.Look(waitsForPrograms: true);
        var kept = _seen.Kept.Items;
        _system.WithFile(Program, new FileDetails("7-Zip", "Igor Pavlov", "7-Zip File Manager"));
        var late = Look();

        // Assert
        (early.HasUnfinished, early.News.Count).Should().Be((true, 0));
        kept.Should().HaveCount(known).And.ContainSingle(item => item.Name == "7-Zip").Which.IsOff.Should().BeTrue();
        late.Untold.Select(entry => (entry.Kind, entry.Name)).Should().Equal((NewsKind.TurnedOn, "7-Zip"));
    }

    [Fact]
    public void WhatIsNoDoingOfAProgram_IsNoNews()
    {
        // Arrange
        Look();

        // Act
        _system.WithFileType(".new", "New.file");
        _system.Registry.Add($@"HKLM\{Classes}\.new", ("", "New.file"));
        Command(_system, $@"HKLM\{Classes}\New.file\shell\open"); // what a double-click does
        _system.Registry.Add($@"HKCU\{Classes}\Applications\7zFM.exe\shell\open\command", ("", $"\"{Program}\" \"%1\"")); // Windows, after the user has picked the program for a file
        _system.Registry.Add($@"HKLM\{Classes}\*\shell\Hidden", ("", "Hidden"), ("LegacyDisable", "")); // not in the menu

        // Assert
        Look().News.Should().BeEmpty();
    }

    [Fact]
    public void ManyNewItems_AreOneNotice_OfTheirApps()
    {
        // Arrange
        Look();

        // Act
        foreach (var install in Installers.Values)
            install(_system);
        var look = Look();

        // Assert
        look.Untold.Should().HaveCount(Installers.Count).And.OnlyHaveUniqueItems(entry => entry.Id);
        look.Untold.Select(entry => entry.App).Distinct().Should().Equal("7-Zip");
    }

    [Fact]
    public void OnlyWhatIsTurnedOffForTheUserAlone_MayBeSoBeforeTheyAreAsked()
    {
        // Arrange
        Look();
        foreach (var install in Installers.Values)
            install(_system);
        _system.Registry.Add($@"HKCU\{Classes}\Drive\shellex\ContextMenuHandlers\Mine", ("", LibraryClass)).Add($@"HKCU\{Classes}\.7z\ShellNew", ("NullFile", "")); // the one for all users stays under it

        // Act
        var look = Look();
        var items = MenuNews.ById(look.Catalog);
        var waiting = look.Untold.Where(entry => MenuNews.CanWait(entry, items[entry.Id])).ToList();
        var change = Make(planner => planner.TurnOff([.. waiting.Select(entry => items[entry.Id])], "7-Zip"));

        // Assert
        waiting.Select(entry => entry.Id).Should().BeEquivalentTo(
            [
                @"Classic\Directory\shell\7-Zip", @"Classic\Drive\shellex\ContextMenuHandlers\Mine", @"Classic\*\shell\7-Zip", @"Classic\Folder\shellex\ContextMenuHandlers\7-Zip",
                @"Classic\Drive\shellex\DragDropHandlers\7-Zip", @"Classic\txtfile\shell\7-Zip", @"Classic\exefile\shell\7-Zip", @"Classic\SystemFileAssociations\image\shell\7-Zip",
            ], "what is for all users is turned off for this one alone");
        waiting.Exists(entry => MenuNews.CanWait(entry with { Kind = NewsKind.TurnedOn }, items[entry.Id])).Should().BeFalse("for one that is on again there are other rules");
        change.Writes.NeedAdministrator.Should().BeFalse();
        Look().Untold.Should().BeEmpty();
    }

    [Fact]
    public void AnotherCopyOfTheApp_ThatLookedLater_KnowsBetter()
    {
        // Arrange
        Look();
        Installers["command"](_system);
        NewsLook? inner = null;
        var slow = new MenuNews(_system.Reader, _system.Registry, _system.Files, _log, new SeenAfter(_seen, () => inner = Look()), _clock);

        // Act
        var outer = slow.Look(waitsForPrograms: false);

        // Assert
        inner!.Untold.Should().ContainSingle();
        outer.Untold.Should().BeEmpty("the other has told it");
        outer.News.Should().ContainSingle();
    }

    [Fact]
    public void PackagesNobodyCouldList_AreNeitherGoneNorNew()
    {
        // Arrange
        Installers["package"](_system);
        _system.HasNoPackageList = true;

        // Act and assert
        Look();
        _seen.Kept.Should().BeNull("half of the menus would be new later");
        _system.HasNoPackageList = false;
        Look();
        _system.HasNoPackageList = true;
        Look().News.Should().BeEmpty();
        _clock.Pass(TimeSpan.FromDays(30));
        Look();
        _system.HasNoPackageList = false;
        Look().News.Should().BeEmpty();
    }

    [Fact]
    public void ClockThatWasAhead_KeepsNothingFromBeingTold()
    {
        // Arrange
        Look();
        _seen.Kept = _seen.Kept! with { Time = _seen.Kept.Time + TimeSpan.FromDays(3650) };

        // Act
        Installers["command"](_system);

        // Assert
        Look().Untold.Should().ContainSingle();
    }

    private NewsLook Look()
    {
        _clock.Pass(TimeSpan.FromSeconds(5));
        return News.Look(waitsForPrograms: false);
    }

    private List<MenuItem> Items(string name) => [.. _system.ReadCatalog().Items.Where(item => item.Name == name)];

    private Change Make(Func<ChangePlanner, ChangePlan> plan) => Runner.Make(plan(_system.PlannerOf(_system.ReadCatalog())));

    private static RegistryLocation Key(string path) => new(Hive.LocalMachine, $@"{Classes}\{path}");

    private static void Command(FakeSystem system, string key, string name = "7-Zip") => system.Registry.Add(key, ("", name)).Add($@"{key}\command", ("", $"\"{Program}\" \"%1\""));

    private static void Package(FakeSystem system) => system.WithPackage(
        new InstalledPackage { FullName = "7-Zip_1", FamilyName = "7-Zip_abc", DisplayName = "7-Zip" },
        $"""<Package><FileExplorerContextMenus><ItemType Type="*"><Verb Id="Zip" Clsid="{LibraryClass}" /></ItemType></FileExplorerContextMenus><ComServer><SurrogateServer DisplayName="7-Zip"><Class Id="{LibraryClass}" Path="7-zip.dll" /></SurrogateServer></ComServer></Package>""");

    /// <summary>Takes away what any of the installers may have put there.</summary>
    private void Uninstall()
    {
        foreach (var key in new[]
        {
            $@"HKLM\{Classes}\*\shell\7-Zip", $@"HKCU\{Classes}\Directory\shell\7-Zip", $@"HKLM\{Classes}\Folder\shellex\ContextMenuHandlers\7-Zip", $@"HKLM\{Classes}\Drive\shellex\DragDropHandlers\7-Zip",
            $@"HKLM\{Classes}\txtfile\shell\7-Zip", $@"HKLM\{Classes}\exefile\shell\7-Zip", $@"HKLM\{Classes}\SystemFileAssociations\image\shell\7-Zip", $@"HKLM\{Classes}\.7z", $@"HKLM\{Classes}\7-Zip.7z", $@"HKLM\{Classes}\Applications\7zFM.exe",
        })
        {
            Remove(_system, key);
        }

        _system.Files.Remove(@"SendTo\7-Zip.lnk").Remove(@"WinX\Group2\9 - 7-Zip.lnk");
        _system.WithoutPackage("7-Zip_1");
    }

    private static void Remove(FakeSystem system, string path)
    {
        var key = new RegistryLocation(path.StartsWith("HKLM", StringComparison.Ordinal) ? Hive.LocalMachine : Hive.CurrentUser, path[5..]);
        if (system.Registry.Read(key) is not { } content)
            return;

        foreach (var name in content.SubKeys)
            Remove(system, $@"{path}\{name}");
        system.Registry.DeleteKey(key);
    }

    /// <summary>Lets something happen between the reading of the menus and the comparison.</summary>
    private sealed class SeenAfter(ISeenMenus seen, Action first) : ISeenMenus
    {
        public SeenMenus? Read() => seen.Read();

        public void Change(Func<SeenMenus?, SeenMenus?> change)
        {
            first();
            seen.Change(change);
        }

        public void Clear() => seen.Clear();
    }
}
