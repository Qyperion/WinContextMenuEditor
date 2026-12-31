using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Browsing;

public class CatalogPageTests
{
    private static readonly MenuCatalog Catalog = new(
        [
            TestItems.Packaged("Edit", app: "Editor", places: [MenuPlace.AllFiles, MenuPlace.Directory]),
            TestItems.Verb("Scan", app: OwnerApp.Windows),
            TestItems.Verb("lost", app: null),
            TestItems.Verb("Zip", app: "Zipper"),
            TestItems.Verb("Edit here", app: "Editor", isOff: true),
            TestItems.Verb("Open", MenuPlace.Drive, app: "Zipper"),
        ],
        Gaps: []);

    [Fact]
    public void PageOfATarget_HasBothMenus_WithTheItemsOfWindowsLast()
    {
        // Act
        var page = CatalogPage.Of(Catalog, ClickTarget.Files, ShownItems.All);

        // Assert
        page.Groups.Cast<MenuGroup>().Select(group => group.Menu).Should().Equal(MenuKind.Modern, MenuKind.Classic);
        NamesIn(page).Should().Equal("Edit", "Edit here", "Zip", "lost", "Scan");
        (page.Count, page.HiddenCount).Should().Be((5, 0));
    }

    [Fact]
    public void PageOfNews_HasWhatIsStillThere_ByApp_OnOrOff()
    {
        // Arrange
        NewsEntry[] news = [.. new[] { "Scan", "lost", "Edit here", "Zip" }.Select(EntryOf), EntryOf("Zip") with { Id = "gone" }];

        // Act
        var page = CatalogPage.OfNews(Catalog, news);

        // Assert
        page.Groups.Cast<NewsGroup>().Select(group => group.Name).Should().Equal("Editor", "Zipper", null, OwnerApp.Windows);
        NamesIn(page).Should().Equal("Edit here", "Zip", "lost", "Scan");
        page.Groups.Cast<NewsGroup>().First().News.Single().Entry.Should().Be(news[2]);
        page.HiddenCount.Should().Be(0);

        static NewsEntry EntryOf(string name) => new(MenuNews.ById(Catalog).Single(item => item.Value.Name == name).Key, NewsKind.Added, name, App: null, default, default);
    }

    [Fact]
    public void PageOfAllMenus_HasEveryItem_OnOrOff()
    {
        // Act
        var page = CatalogPage.OfAll(Catalog);

        // Assert
        NamesIn(page).Should().BeEquivalentTo(Catalog.Items.Select(item => item.Name)).And.Contain("Edit here");
        page.HiddenCount.Should().Be(0);
    }

    [Fact]
    public void MenuWithoutItems_HasNoGroup()
    {
        // Act
        var page = CatalogPage.Of(Catalog, ClickTarget.Drives, ShownItems.All);

        // Assert
        page.Groups.Should().ContainSingle().Which.Should().BeOfType<MenuGroup>().Which.Menu.Should().Be(MenuKind.Classic);
    }

    [Fact]
    public void TurnedOffItems_AreCounted_WhenTheyAreHidden()
    {
        // Act
        var page = CatalogPage.Of(Catalog, ClickTarget.Files, ShownItems.On);

        // Assert
        NamesIn(page).Should().NotContain("Edit here");
        (page.Count, page.HiddenCount).Should().Be((4, 1));
    }

    [Fact]
    public void TurnedOffItems_AreListedAlone_AndTheRestIsCounted()
    {
        // Act
        var (all, on, off) = (Of(ShownItems.All), Of(ShownItems.On), Of(ShownItems.Off));

        // Assert
        off.Groups.SelectMany(group => group.Items).Should().NotBeEmpty().And.OnlyContain(item => item.State == MenuItemState.Disabled);
        (off.Count + on.Count, off.HiddenCount, on.HiddenCount).Should().Be((all.Count, on.Count, off.Count));

        CatalogPage Of(ShownItems shown) => CatalogPage.Of(Catalog, ClickTarget.Files, shown);
    }

    [Fact]
    public void ItemOfUnknownState_IsNeverHidden()
    {
        // Arrange
        var catalog = new MenuCatalog([TestItems.Verb("Tool") with { AreMarksComplete = false }], Gaps: []);

        // Act
        var page = CatalogPage.Of(catalog, ClickTarget.Files, ShownItems.On);

        // Assert
        (page.Count, page.HiddenCount).Should().Be((1, 0));
    }

    [Fact]
    public void Apps_HaveTheirItemsOfBothMenusTogether()
    {
        // Act
        var page = CatalogPage.ByApp(Catalog, ShownItems.All);

        // Assert
        page.Groups.Cast<AppGroup>().Select(group => (group.Name, group.Publisher, group.Items.Count)).Should().Equal(
            ("Editor", "Tool Makers", 2), ("Zipper", null, 2), (null, null, 1), (OwnerApp.Windows, null, 1));
        page.Groups[0].Items.Select(item => item.Menu).Should().Equal(MenuKind.Modern, MenuKind.Classic);
    }

    [Fact]
    public void App_IsTurnedOffAsAWhole_OnlyWhenItIsOneAndHasSeveralItems()
    {
        // Arrange
        var catalog = Catalog with { Items = [.. Catalog.Items, TestItems.Verb("Print", app: OwnerApp.Windows), TestItems.Verb("lost too", app: null), TestItems.Verb("Pack", app: "Packer"), TestItems.Verb("Open", app: "Packer") with { Lock = ItemLock.OpensFiles }] };

        // Act
        var (all, shown) = (CatalogPage.ByApp(catalog, ShownItems.All), CatalogPage.ByApp(catalog, ShownItems.On));

        // Assert
        all.Groups.Cast<AppGroup>().Select(group => (group.Name, group.Items.Count, group.IsSeparateApp)).Should().Equal(
            ("Editor", 2, true), ("Packer", 2, false), ("Zipper", 2, true), (null, 2, false), (OwnerApp.Windows, 2, false));
        shown.Groups.Cast<AppGroup>().Single(group => group.Name is "Editor").IsSeparateApp.Should().BeFalse("the item that is left has a switch of its own");
    }

    [Theory]
    [InlineData("*", ClickTarget.Files)]
    [InlineData("AllFilesystemObjects", ClickTarget.Files, ClickTarget.Folders)]
    [InlineData("Directory", ClickTarget.Folders)]
    [InlineData("Folder", ClickTarget.Folders, ClickTarget.Drives, ClickTarget.ThisPC, ClickTarget.RecycleBin, ClickTarget.Libraries)]
    [InlineData(@"Directory\Background", ClickTarget.FolderBackground, ClickTarget.Desktop)]
    [InlineData("DesktopBackground", ClickTarget.Desktop)]
    [InlineData("Drive", ClickTarget.Drives)]
    [InlineData(@"CLSID\{20D04FE0-3AEA-1069-A2D8-08002B30309D}", ClickTarget.ThisPC)]
    [InlineData(@"CLSID\{645FF040-5081-101B-9F08-00AA002F954E}", ClickTarget.RecycleBin)]
    [InlineData("LibraryFolder", ClickTarget.Libraries)]
    [InlineData(@"LibraryFolder\Background", ClickTarget.Libraries)]
    [InlineData("UserLibraryFolder", ClickTarget.Libraries)]
    public void KeyWindowsLooksInto_IsReadForThePagesOfWhatWasClicked(string place, params ClickTarget[] expected)
    {
        // Arrange
        var system = new FakeSystem();
        system.Registry.Add($@"HKLM\Software\Classes\{place}\shell\Command").Add($@"HKCU\Software\Classes\{place}\shellex\ContextMenuHandlers\Extension");

        // Act
        var catalog = system.ReadCatalog();
        var pages = Enum.GetValues<ClickTarget>().ToDictionary(target => target, target => CatalogPage.Of(catalog, target, ShownItems.All));

        // Assert
        pages.Where(page => page.Value.Count > 0).Select(page => page.Key).Should().Equal(expected);
        expected.Should().AllSatisfy(target => NamesIn(pages[target]).Should().BeEquivalentTo("Command", "Extension"));
    }

    [Fact]
    public void Apps_HaveTheirItemsOfSingleTypes_OnceTheyAreAskedFor_WithTheLockedOnesLast()
    {
        // Arrange
        var film = new MenuPlace("Zip.mp4");
        var catalog = Catalog with
        {
            ItemsOfTypes = [TestItems.Verb("open", film, app: "Zipper") with { Lock = ItemLock.OpensFiles }, TestItems.Verb("Unpack", film, app: "Zipper"), TestItems.Verb("Zip", app: "Zipper"), TestItems.Verb("View", film, app: "Viewer")],
        };

        // Act
        var without = CatalogPage.ByApp(catalog, ShownItems.All);
        var with = CatalogPage.ByApp(catalog, ShownItems.All, hasTypes: true);

        // Assert
        without.Count.Should().Be(6);
        with.Groups.Cast<AppGroup>().Select(group => group.Name).Should().Equal("Editor", "Viewer", "Zipper", null, OwnerApp.Windows);
        with.Groups[2].Items.Select(item => item.Name).Should().Equal(["Open", "Zip", "Unpack", "open"], "one that is in both lists is still one item");
    }

    [Fact]
    public void ItemsOfTheSameApp_AreNone_ForWindowsAndForAnUnknownApp()
    {
        // Act
        var found = Catalog.Items.ToDictionary(item => item.Name, item => CatalogPage.OfSameApp(Catalog, item, hasTypes: false).Count, StringComparer.Ordinal);

        // Assert
        found.Should().Equal(new Dictionary<string, int>(StringComparer.Ordinal) { ["Edit"] = 2, ["Scan"] = 0, ["lost"] = 0, ["Zip"] = 2, ["Edit here"] = 2, ["Open"] = 2 });
    }

    [Fact]
    public void PageOfASearch_LooksAtAllTargets()
    {
        // Act
        var page = CatalogPage.Of(Catalog, SearchQuery.Parse("zipper")!, ShownItems.All);

        // Assert
        NamesIn(page).Should().Equal("Open", "Zip");
    }

    private static IEnumerable<string> NamesIn(CatalogPage page) => page.Groups.SelectMany(group => group.Items).Select(item => item.Name);
}
