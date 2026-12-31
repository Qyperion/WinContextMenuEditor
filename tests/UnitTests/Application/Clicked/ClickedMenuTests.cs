using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Clicked;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Clicked;

public class ClickedMenuTests
{
    private const string Classes = @"HKLM\Software\Classes";

    private readonly FakeSystem _system = new();

    public ClickedMenuTests()
    {
        foreach (var place in new[] { "*", "AllFilesystemObjects", "Directory", "Folder", "Drive", "Unknown", "Text", @"SystemFileAssociations\.txt", @"SystemFileAssociations\text", @"SystemFileAssociations\Directory.Image", "lnkfile", @"SystemFileAssociations\.lnk", "LibraryFolder", "UserLibraryFolder", @"Directory\Background" })
            Command(place, $"of {place}");
        _system.Registry.Add($@"{Classes}\lnkfile", ("IsShortcut", ""));
        _system.WithFileType(".txt", "Text", "text").WithFileType(".lnk", "lnkfile");
    }

    [Theory]
    [InlineData(@"C:\a.txt", ClickedKind.File, ".txt", @"Text, SystemFileAssociations\.txt, SystemFileAssociations\text, *, AllFilesystemObjects")]
    [InlineData(@"C:\a", ClickedKind.File, "Unknown", "Unknown, *, AllFilesystemObjects")]
    [InlineData(@"C:\a.lnk", ClickedKind.File, ".lnk", "lnkfile, AllFilesystemObjects")]
    [InlineData(@"C:\folder", ClickedKind.Folder, null, "Directory, Folder, AllFilesystemObjects")]
    [InlineData(@"C:\folder", ClickedKind.Folder, "Directory.Image", @"SystemFileAssociations\Directory.Image, Directory, Folder, AllFilesystemObjects")]
    [InlineData(@"C:\", ClickedKind.Drive, null, "Drive, Folder")]
    [InlineData(@"C:\a.library-ms", ClickedKind.Library, null, "LibraryFolder, UserLibraryFolder, Folder")]
    public void Menu_HasTheItemsOfEveryPlaceTheThingHas_InTheOrderOfWindows(string path, ClickedKind kind, string? type, string expected)
    {
        // Act
        var menu = MenuOf(new ClickedThing(path, kind, type is null ? null : new FileType(type)));

        // Assert
        string.Join(", ", menu.Places.Select(place => place.Place.ClassKey)).Should().Be(expected);
        menu.Items.Select(entry => entry.Item.Name).Should().Equal(expected.Split(", ").Select(place => $"of {place}"));
        menu.Items.Should().AllSatisfy(entry => entry.Item.Name.Should().Be($"of {entry.From.Place.ClassKey}"));
    }

    [Fact]
    public void MenuOfAShortcut_HasWhatWindowsAddsForItsTarget_EachItemOnce()
    {
        // Act
        var menu = MenuOf(new ClickedThing(@"C:\a.lnk", ClickedKind.File, new FileType(".lnk"), new ClickedThing(@"C:\a.txt", ClickedKind.File, new FileType(".txt"))));
        var page = CatalogPage.OfClicked(Catalog(menu.Thing), ShownItems.All);

        // Assert
        menu.OfTarget.Select(entry => entry.Item.Name).Should().Equal("of Text", @"of SystemFileAssociations\.txt", @"of SystemFileAssociations\text", "of *");
        page.Groups.Cast<ClickedGroup>().Select(group => (group.Menu, group.Items.Count)).Should().Equal((MenuKind.Classic, 2), (null, 4));
    }

    [Fact]
    public void CommandsWithOneName_AreOneItem_AndTheFirstThatNothingHidesIsShown()
    {
        // Arrange
        Command("Text", "off", "open").Add($@"{Classes}\Text\shell\open", ("LegacyDisable", ""));
        Command(@"SystemFileAssociations\.txt", "with shift", "open").Add($@"{Classes}\SystemFileAssociations\.txt\shell\open", ("Extended", ""));
        Command(@"SystemFileAssociations\text", "shown", "open");
        Command("*", "covered", "Open");

        // Act
        var menu = MenuOf(new ClickedThing(@"C:\a.txt", ClickedKind.File, new FileType(".txt")));

        // Assert
        menu.Items.Where(entry => entry.CoveredBy is not null).Select(entry => (entry.Item.Name, entry.CoveredBy!.Name)).Should().Equal(("covered", "shown"));
    }

    [Theory]
    [InlineData(@"C:\a.txt", true)]
    [InlineData(@"C:\a.md", false)]
    public void ConditionAboutTheExtension_IsChecked_AndAnyOtherLeftToWindows(string path, bool isShown)
    {
        // Arrange
        Command("*", "mine", "WinContextMenuEditor.Mine").Add($@"{Classes}\*\shell\WinContextMenuEditor.Mine", ("AppliesTo", "System.FileExtension:=\".txt\""));
        Command("*", "of others", "Other").Add($@"{Classes}\*\shell\Other", ("AppliesTo", "System.Size:>1MB"));
        Command("*", "of others for text", "OtherText").Add($@"{Classes}\*\shell\OtherText", ("AppliesTo", "System.FileName:\"*.txt\""));
        Command("*", "to a printer", "printto");
        _system.Registry.Add(@"HKCU\Software\WinContextMenuEditor\ModernMenu\shell\WinContextMenuEditor.Mine", ("MUIVerb", "modern"), ("Places", "*|Directory"), ("Extensions", ".txt"))
            .Add(@"HKCU\Software\WinContextMenuEditor\ModernMenu\shell\WinContextMenuEditor.Folders", ("MUIVerb", "folders"), ("Places", "Directory"));

        // Act
        var names = MenuOf(new ClickedThing(path, ClickedKind.File, new FileType(Path.GetExtension(path)))).AllItems.Select(item => item.Name).ToList();

        // Assert
        names.Should().Contain("of others").And.NotContain("to a printer").And.NotContain("folders");
        (names.Contains("mine"), names.Contains("modern"), names.Contains("of others for text")).Should().Be((isShown, isShown, isShown));
    }

    [Theory]
    [InlineData(@"C:\a.txt", ClickedKind.File, ".txt", true)]
    [InlineData(@"C:\a.lnk", ClickedKind.File, ".lnk", true)]
    [InlineData(@"C:\folder", ClickedKind.Folder, null, false)]
    [InlineData(@"C:\", ClickedKind.Drive, null, false)]
    [InlineData(@"C:\a.library-ms", ClickedKind.Library, null, false)]
    public void Share_IsInTheMenuOfEveryFile_AndOfNothingElse(string path, ClickedKind kind, string? type, bool isShown)
    {
        // Arrange
        _system.WithShare();

        // Act
        var page = CatalogPage.OfClicked(Catalog(new ClickedThing(path, kind, type is null ? null : new FileType(type))), ShownItems.All);

        // Assert
        page.Groups.Cast<ClickedGroup>().Where(group => group.Menu is MenuKind.Modern).SelectMany(group => group.Items).Select(item => item.Name).Should().Equal(isShown ? ["Share"] : []);
    }

    [Theory]
    [InlineData(@"C:\a.PNG", ClickedKind.File, ".PNG", true)]
    [InlineData(@"C:\a.jpeg", ClickedKind.File, ".jpeg", true)]
    [InlineData(@"C:\a.gif", ClickedKind.File, ".gif", false)]
    [InlineData(@"C:\a.png", ClickedKind.Folder, "Directory.Image", false)]
    public void ActionsOfApps_AreInTheMenuOfTheirPictures(string path, ClickedKind kind, string type, bool isShown)
    {
        // Arrange
        _system.WithActions();

        // Act
        var menu = Catalog(new ClickedThing(path, kind, new FileType(type))).Clicked!;

        // Assert
        menu.Items.Where(entry => entry.Item is ActionsMenu).Select(entry => entry.From.Place).Should().Equal(isShown ? [new FileType(type).OwnPlace] : []);
    }

    [Fact]
    public void ActionsOfApps_AreNotToldOfForAShortcut_SinceNobodyHasSeenThemThere()
    {
        // Arrange
        _system.WithActions();

        // Act
        var menu = Catalog(new ClickedThing(@"C:\a.lnk", ClickedKind.File, new FileType(".lnk"), new ClickedThing(@"C:\a.png", ClickedKind.File, new FileType(".png")))).Clicked!;

        // Assert
        menu.AllItems.Should().NotContain(item => item is ActionsMenu);
    }

    [Theory]
    [InlineData(@"C:\folder", ClickedKind.Folder, null, "for folders, for both")]
    [InlineData(@"C:\folder.txt", ClickedKind.Folder, "Directory.Image", "for folders, for both")]
    [InlineData(@"C:\", ClickedKind.Drive, null, "for drives, for both")]
    [InlineData(@"C:\a.txt", ClickedKind.File, ".txt", "for text files")]
    public void OwnCommandsOfTheModernMenu_AreThoseForTheThing(string path, ClickedKind kind, string? type, string expected)
    {
        // Arrange
        foreach (var (name, places) in new[] { ("for folders", "Directory"), ("for drives", "Drive"), ("for both", "Directory|Drive"), ("for the space", @"Directory\Background"), ("for text files", "*") })
            _system.Registry.Add($@"HKCU\Software\WinContextMenuEditor\ModernMenu\shell\WinContextMenuEditor.{name}", ("MUIVerb", name), ("Places", places), ("Extensions", ".txt"));

        // Act
        var page = CatalogPage.OfClicked(Catalog(new ClickedThing(path, kind, type is null ? null : new FileType(type))), ShownItems.All);

        // Assert
        page.Groups.Cast<ClickedGroup>().Where(group => group.Menu is MenuKind.Modern).SelectMany(group => group.Items).Select(item => item.Name)
            .Should().BeEquivalentTo(expected.Split(", "));
    }

    [Theory]
    [InlineData(@"C:\a.txt", ClickedKind.File, ".txt", "text files, all files")]
    [InlineData(@"C:\a.md", ClickedKind.File, ".md", "all files")]
    [InlineData(@"C:\a.lnk", ClickedKind.File, ".lnk", "")]
    [InlineData(@"C:\folder", ClickedKind.Folder, null, "folders")]
    [InlineData(@"C:\", ClickedKind.Drive, null, "")]
    public void PackagedItems_AreThoseForTheThing(string path, ClickedKind kind, string? type, string expected)
    {
        // Arrange
        const string manifest = """
            <Package><FileExplorerContextMenus>
                <ItemType Type="*"><Verb Id="A" Clsid="{ABCDEF01-0000-0000-0000-000000000001}" /></ItemType>
                <ItemType Type=".txt"><Verb Id="B" Clsid="{ABCDEF01-0000-0000-0000-000000000002}" /></ItemType>
                <ItemType Type="Directory"><Verb Id="C" Clsid="{ABCDEF01-0000-0000-0000-000000000003}" /></ItemType>
                <ItemType Type="Directory\Background"><Verb Id="D" Clsid="{ABCDEF01-0000-0000-0000-000000000004}" /></ItemType>
            </FileExplorerContextMenus>
            <ComServer><SurrogateServer>
                <Class Id="ABCDEF01-0000-0000-0000-000000000001" DisplayName="all files" /><Class Id="ABCDEF01-0000-0000-0000-000000000002" DisplayName="text files" />
                <Class Id="ABCDEF01-0000-0000-0000-000000000003" DisplayName="folders" /><Class Id="ABCDEF01-0000-0000-0000-000000000004" DisplayName="background" />
            </SurrogateServer></ComServer></Package>
            """;
        _system.WithPackage(new InstalledPackage { FullName = "Tool_1", FamilyName = "Tool_abc", DisplayName = "Tool" }, manifest);

        // Act
        var page = CatalogPage.OfClicked(Catalog(new ClickedThing(path, kind, type is null ? null : new FileType(type))), ShownItems.All);

        // Assert
        var modern = page.Groups.Cast<ClickedGroup>().Where(group => group.Menu is MenuKind.Modern).SelectMany(group => group.Items).Select(item => item.Name);
        string.Join(", ", modern).Should().Be(expected);
    }

    [Fact]
    public void TurnedOffItems_AreCounted_WhenTheyAreHidden()
    {
        // Arrange
        Command("*", "off", "off").Add($@"{Classes}\*\shell\off", ("LegacyDisable", ""));
        var catalog = Catalog(new ClickedThing(@"C:\a", ClickedKind.File, FileType.Unknown));

        // Act
        var (all, some) = (CatalogPage.OfClicked(catalog, ShownItems.All), CatalogPage.OfClicked(catalog, ShownItems.On));
        var off = CatalogPage.OfClicked(catalog, ShownItems.Off);

        // Assert
        (all.Count, all.HiddenCount).Should().Be((4, 0));
        (some.Count, some.HiddenCount).Should().Be((3, 1));
        (off.Count, off.HiddenCount).Should().Be((1, 3));
    }

    private FakeRegistry Command(string place, string text, string? name = null) =>
        // Keys of the same name would be one item.
        _system.Registry.Add($@"{Classes}\{place}\shell\{name ?? $"act {place.Replace('\\', ' ')}"}", ("", text)).Add($@"{Classes}\{place}\shell\{name ?? $"act {place.Replace('\\', ' ')}"}\command", ("", "tool.exe"));

    private MenuCatalog Catalog(ClickedThing thing) => _system.ReadCatalog(new CatalogScope(Clicked: thing));

    private ClickedMenu MenuOf(ClickedThing thing) => Catalog(thing).Clicked!;
}
