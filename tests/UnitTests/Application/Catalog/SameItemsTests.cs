using AwesomeAssertions;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Catalog;

/// <summary>A player registers the same command for each type of files it plays, and nobody turns it off for each of them.</summary>
public class SameItemsTests
{
    private const string Classes = @"HKLM\Software\Classes";
    private const string Library = "{ABCDEF01-2222-3333-4444-111111111111}";
    private const string Play = @"C:\player.exe /add ""%1""";

    private static readonly string[] Types = [".avi", ".mkv", ".mp3", ".mp4", ".ogg"];

    private readonly FakeSystem _system = new FakeSystem().WithFile(@"C:\player.exe", new FileDetails("Player", null, null)).WithFile(@"C:\other.exe", new FileDetails("Other", null, null)).WithFile(@"C:\tool.dll", new FileDetails("Tool", null, null));

    public SameItemsTests()
    {
        _system.Registry.Add(@"HKCU\Software\Classes").Add($@"{Classes}\CLSID\{Library}\InprocServer32", ("", @"C:\tool.dll"));
        foreach (var type in Types)
        {
            // Two of them are opened by the same class.
            var program = type is ".mp3" or ".ogg" ? "Player.Audio" : $"Player{type}";
            _system.WithFileType(type, program).Registry.Add($@"{Classes}\{type}", ("", program));
            Command($@"{program}", "open", "Open", @"C:\player.exe ""%1""");
        }
    }

    [Fact]
    public void Command_IsFoundForEachType_ByWhatItIsAndDoes()
    {
        // Arrange
        Command("Player.avi", "Add1", "Add to list", Play);
        Command("Player.mkv", "Add2", "Add to list", Play);
        Command("Player.Audio", "Add3", "Add to list", Play.ToUpperInvariant());
        Command(@"SystemFileAssociations\.mp4", "Add", "Add to list", Play);
        Command("Player.mp4", "Add4", "Add to list", @"C:\other.exe ""%1""");

        // Act
        var ofOne = SameAs(".avi", "Add to list")!;
        var ofTwo = SameAs(".ogg", "Add to list")!;

        // Assert
        Told(ofOne.Types).Should().Equal(".avi");
        Told(ofOne.OtherTypes).Should().BeEquivalentTo(".mkv", ".mp3", ".mp4", ".ogg");
        (ofOne.TypeCount, ofOne.Others.Count, ofOne.AreForAllFiles, ofOne.Kept.Count).Should().Be((5, 3, false, 0));
        Told(ofTwo.Types).Should().BeEquivalentTo([".mp3", ".ogg"], "both have it from one key");
        Told(ofTwo.OtherTypes).Should().BeEquivalentTo(".avi", ".mkv", ".mp4");
    }

    [Fact]
    public void AllOfThem_AreOneChange_AndOneUndo_AndNoNews()
    {
        // Arrange
        foreach (var program in new[] { "Player.avi", "Player.mkv", "Player.Audio" })
            Command(program, "Add", "Add to list", Play);
        var clock = new FakeClock();
        var (log, seen) = (new FakeChangeLog { Clock = clock }, new FakeSeenMenus());
        Look();
        var runner = new ChangeRunner(_system.Registry, _system.Files, new ChangeWriter(_system.Registry, _system.Files), new ChangeWriter(_system.Registry), log, clock);
        var before = _system.Registry.Snapshot;

        // Act
        var change = runner.Make(_system.PlannerOf(Catalog(".avi")).ForSeveral(ChangeKind.TurnOff, SameAs(".avi", "Add to list")!.All));
        var off = Types.Select(type => ItemOf(type, "Add to list")?.State).ToList();
        var toTurnOn = SameAs(".avi", "Add to list")!;
        var news = Look();
        var undone = runner.Run(runner.Plan(change));

        // Assert
        (change.ItemCount, change.Subject).Should().Be((3, ""));
        change.ItemNames.Should().Equal("Add to list");
        change.Writes.NeedAdministrator.Should().BeFalse();
        off.Should().Equal(MenuItemState.Disabled, MenuItemState.Disabled, MenuItemState.Disabled, null, MenuItemState.Disabled);
        toTurnOn.Others.Should().HaveCount(2, "they can be turned on together as well");
        undone.State.Should().Be(ChangeState.Undone);
        _system.Registry.Snapshot.Should().Be(before);
        news.Should().BeEmpty("the app itself has done that");
        Look().Should().BeEmpty();

        IReadOnlyList<NewsEntry> Look()
        {
            clock.Pass(TimeSpan.FromSeconds(5));
            return new MenuNews(_system.Reader, _system.Registry, _system.Files, log, seen, clock).Look(waitsForPrograms: false).Untold;
        }
    }

    [Fact]
    public void WhatOpensFiles_Stays_AndIsToldOf()
    {
        // Arrange
        Command("Player.avi", "open2", "Play", @"C:\player.exe ""%1""");
        _system.Registry.Add($@"{Classes}\Player.mkv\shell", ("", "open3")); // what a double-click does
        Command("Player.mkv", "open3", "Play", @"C:\player.exe ""%1""");
        Command("Player.Audio", "open", "Play", @"C:\player.exe ""%1""");

        // Act
        var same = SameAs(".avi", "Play")!;

        // Assert
        Told(same.Kept).Should().Contain(".mkv");
        same.Others.Should().BeEmpty();
        SameAs(".mkv", "Play").Should().BeNull("it cannot be switched");
    }

    [Theory]
    [InlineData("*", true, false)]
    [InlineData("AllFilesystemObjects", true, true)]
    public void ItemOfAllFiles_IsAmongThem(string place, bool isForAllFiles, bool isForFolders)
    {
        // Arrange
        Command("Player.avi", "Add", "Add to list", Play);
        Command(place, "Add", "Add to list", Play);

        // Act
        var same = SameAs(".avi", "Add to list")!;

        // Assert
        (same.AreForAllFiles, same.AreForFolders, same.Others.Count).Should().Be((isForAllFiles, isForFolders, 1));
    }

    /// <summary>Where one is off for the user, their key has a mark in the place of the class.</summary>
    [Fact]
    public void ExtensionsThatAreOffEverywhere_CanBeTurnedOnTogether_AlsoAfterTheAppWasStartedAnew()
    {
        // Arrange
        foreach (var program in new[] { "Player.avi", "Player.mkv", "Player.Audio" })
            Extension(program, "Menu of player", Library);
        var writer = new ChangeWriter(_system.Registry, _system.Files);
        writer.Write(_system.PlannerOf(Catalog(".avi")).ForSeveral(ChangeKind.TurnOff, SameAs(".avi", "Menu of player")!.All).Writes);

        // Act
        var same = SameAs(".avi", "Menu of player")!;
        writer.Write(_system.PlannerOf(Catalog(".avi")).ForSeveral(ChangeKind.TurnOn, same.All).Writes);

        // Assert
        same.Item.State.Should().Be(MenuItemState.Disabled);
        Told(same.OtherTypes).Should().BeEquivalentTo(".mkv", ".mp3", ".ogg");
        _system.ReadCatalog(new CatalogScope(HasAllTypes: true)).ItemsOfTypes.OfType<ShellExtension>().Should().HaveCount(3).And.OnlyContain(item => item.State == MenuItemState.Enabled);
    }

    /// <summary>Windows itself has commands for types that no program has registered.</summary>
    [Fact]
    public void TypeThatNoProgramHasRegistered_IsAmongThem()
    {
        // Arrange
        Command("Player.avi", "Add", "Add to list", Play);
        Command(@"SystemFileAssociations\.mk3d", "Add", "Add to list", Play);
        Command(@"SystemFileAssociations\.mk3d", "open", "Open", @"C:\other.exe ""%1"""); // so that it is not the one a double-click runs

        // Act
        var same = SameAs(".avi", "Add to list")!;

        // Assert
        Told(same.OtherTypes).Should().Equal(".mk3d");
        same.IsThereTwice.Should().BeFalse();
    }

    [Theory]
    [InlineData(@"SystemFileAssociations\video")]
    [InlineData("*")]
    public void ItemThatATypeHasFromTwoPlaces_WouldStay_WereItTurnedOffInOne(string other)
    {
        // Arrange
        _system.WithFileType(".mp4", "Player.mp4", "video");
        Command(@"SystemFileAssociations\.mp4", "Add", "Add to list", Play);
        Command(other, "Add", "Add to list", Play);

        // Act & Assert
        SameAs(".mp4", "Add to list")!.IsThereTwice.Should().BeTrue();
    }

    /// <summary>A suggestion is one thing for the user, and may be many items.</summary>
    [Fact]
    public void ItemThatWasTurnedOffWithOthers_IsToldOfAsOneOfSeveral()
    {
        // Arrange
        foreach (var program in new[] { "Player.avi", "Player.mkv" })
            Command(program, "Add", "Add to list", Play);
        Command("Player.Audio", "Other", "Something else", Play);
        var log = new FakeChangeLog { Clock = new FakeClock() };
        var runner = new ChangeRunner(_system.Registry, _system.Files, new ChangeWriter(_system.Registry, _system.Files), new ChangeWriter(_system.Registry), log, log.Clock);

        // Act
        runner.Make(_system.PlannerOf(Catalog(".avi")).ForSeveral(ChangeKind.TurnOff, SameAs(".avi", "Add to list")!.All) with { ItemCount = 1, Subject = "Add to list" });
        runner.Make(_system.PlannerOf(Catalog(".ogg")).TurnOff([ItemOf(".ogg", "Something else")!], "Something else"));
        var history = SwitchHistory.Read(log, _system.Registry, _system.Files);

        // Assert
        (history.Of(ItemOf(".avi", "Add to list")!)!.IsOfSeveral, history.Of(ItemOf(".ogg", "Something else")!)!.IsOfSeveral).Should().Be((true, false));
    }

    [Fact]
    public void Extension_IsFoundByItsClass_WhateverItsKeyIsCalled()
    {
        // Arrange
        Extension("Player.avi", "Menu of player", Library);
        Extension("Player.mkv", "Another name", Library);
        Extension("Player.Audio", Library, "Player");

        // Act
        var same = SameAs(".avi", "Menu of player")!;

        // Assert
        Told(same.OtherTypes).Should().Equal([".mkv"], "one that is named by its class can only be turned off for all users");
        SameAs(".ogg", null, item => item is ShellExtension).Should().BeNull();
        _system.Registry.Add(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked", (Library, ""));
        SameAs(".avi", "Menu of player").Should().BeNull("to let the class go turns it on everywhere");
    }

    [Fact]
    public void Submenus_AreTheSame_WhenTheSameIsInThem()
    {
        // Arrange
        foreach (var (program, entry) in new[] { ("Player.avi", "Add"), ("Player.mkv", "Add"), ("Player.Audio", "Remove") })
        {
            _system.Registry.Add($@"{Classes}\{program}\shell\Lists", ("MUIVerb", "Lists"), ("SubCommands", ""));
            Command($@"{program}\shell\Lists", entry, entry, Play);
        }

        // Act & Assert
        Told(SameAs(".avi", "Lists")!.OtherTypes).Should().Equal(".mkv");
    }

    [Fact]
    public void ItemOfOnePlaceOnly_AndOneOfAllFiles_HaveNothingToAsk()
    {
        // Arrange
        Command("Player.avi", "Add", "Add to list", Play);
        Command("*", "Scan", "Scan", @"C:\other.exe ""%1""");

        // Act & Assert
        SameAs(".avi", "Add to list")!.Others.Should().BeEmpty();
        var catalog = Catalog(".avi");
        _system.Reader.SameAs(catalog, _system.Reader.ReadTypePlaces(catalog), catalog.Items.Single(item => item.Name == "Scan")).Should().BeNull();
    }

    private static IEnumerable<string> Told(IEnumerable<FileType> types) => types.Select(type => type.Key);

    private void Command(string place, string key, string name, string command) =>
        _system.Registry.Add($@"{Classes}\{place}\shell\{key}", ("", name)).Add($@"{Classes}\{place}\shell\{key}\command", ("", command));

    private void Extension(string place, string key, string value) => _system.Registry.Add($@"{Classes}\{place}\shellex\ContextMenuHandlers\{key}", ("", value));

    private MenuCatalog Catalog(string type) => _system.ReadCatalog(new CatalogScope(new FileType(type)));

    private MenuItem? ItemOf(string type, string name) => Catalog(type).Type!.Items.FirstOrDefault(item => item.Name == name);

    private SameItems? SameAs(string type, string? name, Func<MenuItem, bool>? isIt = null)
    {
        var catalog = Catalog(type);
        var item = catalog.Type!.Items.First(item => name is null ? isIt!(item) : item.Name == name || (item as ClassicMenuItem)?.Key.Name == name);
        return _system.Reader.SameAs(catalog, _system.Reader.ReadTypePlaces(catalog), item);
    }
}
