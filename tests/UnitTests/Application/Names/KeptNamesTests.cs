using AwesomeAssertions;

using WinContextMenuEditor.Application.Advice;
using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Names;

/// <summary>The names of this app are texts that may be in another language tomorrow: none of them is to be found in what is kept of an item.</summary>
public class KeptNamesTests
{
    private const string Classes = $@"HKCU\{RegistryLocation.Classes}";
    private const string Defender = "{09A47860-11B0-4DA5-AFA5-26D86198A780}";
    private const string Notepad = "{CA6CC9F1-867A-481E-951E-A28C5E4F01EA}";

    private readonly FakeClock _clock = new();
    private readonly FakeSystem _system = new() { TextOf = id => $"<{id}>" };
    private readonly FakeSeenMenus _seen = new();
    private readonly FakeChangeLog _log;

    public KeptNamesTests()
    {
        _log = new FakeChangeLog { Clock = _clock };
        _system.Registry.Add(@"HKLM\Software").Add($@"{Classes}\*\shellex\ContextMenuHandlers\EPP", ("", Defender)).Add($@"{Classes}\*\shell\Play\command", ("", @"C:\play.exe"));
        _system.WithFile(@"C:\play.exe", new FileDetails("Player", null, null)).WithPackage(
            new InstalledPackage { FullName = "Microsoft.WindowsNotepad_1.0.0.0_x64__8wekyb3d8bbwe", FamilyName = "Microsoft.WindowsNotepad_8wekyb3d8bbwe", DisplayName = "Notepad" },
            $"""<Package><FileExplorerContextMenus><ItemType Type="*"><Verb Id="OpenInNotepad" Clsid="{Notepad}" /></ItemType></FileExplorerContextMenus></Package>""");
    }

    private ChangeRunner Runner => new(_system.Registry, _system.Files, new ChangeWriter(_system.Registry, _system.Files), new ChangeWriter(_system.Registry), _log, _clock);

    private MenuNews News => new(_system.Reader, _system.Registry, _system.Files, _log, _seen, _clock);

    [Fact]
    public void ChangeOfOneItem_IsAskedAboutByTheNewName_AndKeptByTheRegisteredOne()
    {
        // Arrange
        var catalog = _system.ReadCatalog();
        var item = catalog.Items.OfType<ShellExtension>().Single();

        // Act
        var plan = _system.PlannerOf(catalog).TurnOff([item], item.Name);
        Runner.Make(plan);

        // Assert
        plan.Subject.Should().Be("<Defender>");
        (_log.Only.Subject, _log.Only.ItemNames).Should().Be(("EPP", null));
        _log.Only.KnownNames.Should().Equal("Defender");
    }

    [Fact]
    public void ChangeOfSeveralItems_KeepsForEachName_WhichItWas()
    {
        // Arrange
        _system.Registry.Add($@"{Classes}\Directory\shellex\ContextMenuHandlers\EPP", ("", Defender));
        var catalog = _system.ReadCatalog();

        // Act
        Runner.Make(_system.PlannerOf(catalog).ForSeveral(ChangeKind.TurnOff, catalog.Items));

        // Assert
        _log.Only.ItemNames!.Zip(_log.Only.KnownNames!).Should().BeEquivalentTo(new[] { ("EPP", "Defender"), ("OpenInNotepad", "EditInNotepad"), ("Play", null) });
    }

    /// <summary>In its key there is no text at all, so the form has only the name of that.</summary>
    [Theory]
    [InlineData("removeproperties", "<RemoveProperties>", "removeproperties", "RemoveProperties")]
    [InlineData("My own", "My own", "My own", null)]
    public void EditedCommand_IsAskedAboutByTheNameTheUserHasRead_UntilTheyGiveItAnother(string name, string subject, string kept, string? knownAs)
    {
        // Arrange
        _system.Registry.Add($@"{Classes}\*\shell\removeproperties\DropTarget", ("CLSID", "{09A28848-0E97-4CEF-B950-CEA037161155}"));
        var item = _system.ReadCatalog().Items.OfType<ShellVerb>().Single(verb => verb.Key.Name == "removeproperties");
        var (keys, before) = (CommandKey.Of([item]), new CommandReader(_system.Registry, _system, _system).Read(CommandKey.Of([item]))!.Settings);

        // Act
        var plan = new CommandPlanner(_system.Registry).Edit(keys, before, before with { Name = name, Icon = "play.ico" }, item: item);
        Runner.Make(plan);

        // Assert
        (before.Name, item.Name).Should().Be(("removeproperties", "<RemoveProperties>"));
        (plan.Subject, _log.Only.Subject, _log.Only.KnownNames?.Single()).Should().Be((subject, kept, knownAs));
    }

    [Fact]
    public void ChangeOfAnApp_KeepsTheNameOfTheApp_ThoughAnItemIsCalledTheSame()
    {
        // Arrange
        _system.TextOf = _ => "Tool";
        var catalog = _system.ReadCatalog();

        // Act
        Runner.Make(_system.PlannerOf(catalog).TurnOff([.. catalog.Items], "Tool"));

        // Assert
        _log.Only.Subject.Should().Be("Tool");
        _log.Only.ItemNames.Should().BeEquivalentTo("EPP", "OpenInNotepad", "Play");
    }

    [Fact]
    public void ChangeWithoutSuchAName_SaysNothingOfIt()
    {
        // Arrange
        var catalog = _system.ReadCatalog();
        var item = catalog.Items.OfType<ShellVerb>().Single();

        // Act
        Runner.Make(_system.PlannerOf(catalog).TurnOff([item], item.Name));

        // Assert
        (_log.Only.Subject, _log.Only.KnownNames).Should().Be(("Play", null));
    }

    [Fact]
    public void ChangeOfASuggestion_IsKeptAsOne()
    {
        // Arrange
        var catalog = _system.ReadCatalog();
        var suggestion = Adviser.In(catalog, isAtWork: false).Single(found => found.Known.Id == "Defender");

        // Act
        Runner.Make(Adviser.Switch(_system.PlannerOf(catalog), [suggestion], isOn: false, known => $"<{known.Id}>"));

        // Assert
        _log.Only.KnownItems.Should().Equal("Defender");
        (_log.Only.Subject, _log.Only.KnownNames).Should().Be(("<Defender>", null));
    }

    [Fact]
    public void News_AreKeptByTheRegisteredName_AndSayWhichOtherThereIs()
    {
        // Arrange
        News.Look(waitsForPrograms: false);
        _clock.Pass(TimeSpan.FromHours(1));
        _system.Registry.Add($@"{Classes}\*\shellex\ContextMenuHandlers\Sharing", ("", "{F81E9010-6EA4-11CE-A7FF-00AA003CA9F6}"));

        // Act
        var look = News.Look(waitsForPrograms: false);

        // Assert
        look.Untold.Should().ContainSingle();
        (look.Untold[0].Name, look.Untold[0].KnownAs).Should().Be(("Sharing", "GiveAccess"));
        _seen.Kept!.Items.Select(item => item.Name).Should().BeEquivalentTo("EPP", "OpenInNotepad", "Play", "Sharing");
    }

    /// <summary>What was seen before this app had names for the items is no other item now.</summary>
    [Fact]
    public void ItemUnderAnotherKey_IsKnownAgain_ByTheNameThatWasKept()
    {
        // Arrange
        const string drive = "{ABCDEF01-2222-3333-4444-555555555555}";
        _system.TextOf = _ => null;
        _system.Registry.Add($@"{Classes}\*\shellex\ContextMenuHandlers\DriveFS 27", ("", drive)).Add($@"{Classes}\CLSID\{drive}", ("", "Drive")).Add($@"{Classes}\CLSID\{drive}\InprocServer32", ("", @"C:\play.exe"));
        News.Look(waitsForPrograms: false);
        _clock.Pass(TimeSpan.FromHours(1));

        // Act
        _system.TextOf = id => $"<{id}>";
        _system.Registry.DeleteKey(new RegistryLocation(Hive.CurrentUser, $@"{RegistryLocation.Classes}\*\shellex\ContextMenuHandlers\DriveFS 27"));
        _system.Registry.Add($@"{Classes}\*\shellex\ContextMenuHandlers\DriveFS 28", ("", drive));
        var look = News.Look(waitsForPrograms: false);

        // Assert
        look.Catalog.Items.Should().Contain(item => item.Name == "<GoogleDrive>");
        look.News.Should().BeEmpty();
    }

    [Fact]
    public void Copy_HasTheRegisteredNames()
    {
        // Act
        var copy = new CopyMaker(_system.Registry, _system.Files, _system.Shortcuts, new AppMenuSettings(_system.Registry, _system), @"C:\Users\Test")
            .Make(_system.ReadCatalog(), new CopyOrigin(default, "PC", "Windows", "1.0"));

        // Assert
        copy.Copy.Items.OfType<CopiedPackaged>().Select(item => item.Name).Should().Equal("OpenInNotepad");
        copy.LeftOut.Should().BeEmpty();
    }

    [Theory]
    [InlineData("epp")]
    [InlineData("<defender>")]
    [InlineData("defender epp")]
    public void Item_IsFoundByEitherName(string text) =>
        SearchQuery.Parse(text)!.Matches(_system.ReadCatalog().Items.OfType<ShellExtension>().Single()).Should().BeTrue();

    [Fact]
    public void WebIsSearched_ForTheNameThatOthersKnowItBy() =>
        Uri.UnescapeDataString(ItemLinks.SearchFor(_system.ReadCatalog().Items.OfType<ShellExtension>().Single()).Query).Should().Be("?q=EPP <Defender> context menu");
}
