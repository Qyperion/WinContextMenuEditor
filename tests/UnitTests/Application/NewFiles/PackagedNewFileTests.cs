using AwesomeAssertions;

using WinContextMenuEditor.Application.Advice;
using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.Export;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.Application.Copies;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.NewFiles;

public class PackagedNewFileTests
{
    private const string Classes = $@"HKLM\{RegistryLocation.Classes}";

    private static readonly InstalledPackage Notepad = PackageOf("Microsoft.WindowsNotepad", "Notepad");
    private static readonly InstalledPackage Paint = PackageOf("Microsoft.Paint", "Paint");

    private readonly FakeSystem _system = new();

    public PackagedNewFileTests() => SpecialMenuActions.NewFiles(_system);

    [Fact]
    public void ItemsOfPackages_StandAtTheEndOfTheirPart_On_AndLocked()
    {
        // Arrange
        AddBoth();

        // Act
        var page = CatalogPage.OfNewFiles(_system.ReadCatalog(), hidesTurnedOff: false);

        // Assert
        page.Groups.Select(part => string.Join(", ", part.Items.Select(item => item.Name))).Should().Equal("Folder, Archive", "Off file, RAR archive, Text, Bitmap image, Notes");
        var item = page.Groups[1].Items.OfType<PackagedNewFile>().First();
        (item.State, item.Lock, item.Menu, item.Owner.Name, item.Extension).Should().Be((MenuItemState.Enabled, ItemLock.OnlyWithItsApp, MenuKind.New, "Paint", ".bmp"));
        item.Template.Should().Be(new NewFileTemplate(NewFileContent.Copy, @"C:\Program Files\WindowsApps\Paint\Assets\NewBitmapImage.bmp"));
        ListedItem.Of(item).Should().Be(new ListedItem(item.Template.Detail, Paint.FullName, ""));
    }

    [Theory]
    [InlineData("ms-resource:Resources/Name_Txt", "ms-resource://Microsoft.WindowsNotepad/Resources/Name_Txt")]
    [InlineData("ms-resource:Name_Txt", "ms-resource://Microsoft.WindowsNotepad/Resources/Name_Txt")]
    [InlineData("ms-resource:///Files/Name_Txt", "ms-resource://Microsoft.WindowsNotepad/Files/Name_Txt")]
    [InlineData("ms-resource://Other/Resources/Name_Txt", "ms-resource://Other/Resources/Name_Txt")]
    public void NameAmongTheResourcesOfThePackage_IsLookedForThere(string stored, string address)
    {
        // Arrange
        _system.WithPackage(Notepad, Manifest(Type(".aaa", "a.txt", stored))).WithText($"@{{{Notepad.FullName}?{address}}}", "Text &Document");

        // Act & Assert
        Packaged().Should().ContainSingle().Which.Name.Should().Be("Text Document");
    }

    /// <summary>Whoever looks for such a text signs in to the computer it is on.</summary>
    [Theory]
    [InlineData(@"@\\server\share\texts.dll,-1")]
    [InlineData("@shell32.dll,-5376")]
    public void NameThatLeadsToATextOfAFile_IsNotLookedFor(string stored)
    {
        // Arrange
        _system.WithPackage(Notepad, Manifest(Type(".txt", "a.txt", stored))).WithText(stored, "Evil");

        // Act
        var item = Packaged().Should().ContainSingle().Subject;

        // Assert
        item.Name.Should().Be("Text", "that is what the type is called");
        _system.Asked.Should().NotContain(stored);
    }

    /// <summary>Windows takes the name of the type then.</summary>
    [Fact]
    public void ItemWithoutAName_HasThatOfItsType_OrTheExtension()
    {
        // Arrange
        _system.WithPackage(Notepad, Manifest(Type(".txt", "a.txt", name: null) + Type(".zzz", "a.txt", "ms-resource:Gone")));

        // Act & Assert
        Packaged().Select(item => item.Name).Should().Equal("Text", ".zzz");
    }

    [Fact]
    public void OnlyTypesThatMakeAFile_AreItems_EachOnce_WhicheverSchemaSaysSo()
    {
        // Arrange
        _system.WithPackage(Notepad, Manifest(
            "<uap:FileType>.log</uap:FileType>" + Type(".aaa", "a.txt", "A") + Type(".AAA", "b.txt", "B") + """<uap10:FileType uap10:ShellNewCommandParameters="/new" uap4:ShellNewDisplayName="Made by the app"> .bbb </uap10:FileType>"""));

        // Act
        var items = Packaged();

        // Assert
        items.Select(item => (item.Name, item.Extension, item.Template.Content)).Should().Equal(("A", ".aaa", NewFileContent.Copy), ("Made by the app", ".bbb", NewFileContent.Program));
    }

    /// <summary>Windows goes through both lists by the extension and passes by the key of one that a package has: that can be read in the code of its library.</summary>
    [Fact]
    public void ExtensionThatAKeyHasToo_IsShownOnce_AsTheItemOfThePackage()
    {
        // Arrange
        _system.WithPackage(Notepad, Manifest(Type(".TXT", "a.txt", "Notes")));

        // Act
        var catalog = _system.ReadCatalog();

        // Assert
        CatalogPage.OfNewFiles(catalog, hidesTurnedOff: false).Groups[1].Items.Select(item => item.Name).Should().Equal("Off file", "RAR archive", "Notes");
        CatalogPage.Of(catalog, SearchQuery.Parse(".txt")!, hidesTurnedOff: false).Count.Should().Be(1);
        catalog.Items.OfType<NewFileItem>().Where(item => item.IsTakenByPackage).Should().ContainSingle("a copy still has it").Which.Extension.Should().Be(".txt");
    }

    /// <summary>A list that is kept is not sorted, and then Windows misses the pair: the menu would have both.</summary>
    [Fact]
    public void ExtensionThatAKeyHasToo_StaysOutOfTheOrderThatIsKept_OfTheNews_AndOfTheSuggestions()
    {
        // Arrange
        _system.WithPackage(Paint, Manifest(Type(".bmp", "a.bmp", "Bitmap image")));
        var news = new MenuNews(_system.Reader, _system.Registry, _system.Files, new FakeChangeLog(), new FakeSeenMenus(), TimeProvider.System);
        news.Look(waitsForPrograms: false);

        // Act
        _system.Registry.Add($@"{Classes}\.bmp", ("", "Paint.Picture")).Add($@"{Classes}\Paint.Picture", ("", "Paintbrush Picture")).Add($@"{Classes}\.bmp\ShellNew", ("NullFile", ""));
        var look = news.Look(waitsForPrograms: false);
        var (planner, item) = (_system.PlannerOf(look.Catalog).NewFiles, look.Catalog.Items.OfType<NewFileItem>().Single(found => found.Extension == ".bmp"));
        var archive = look.Catalog.Items.OfType<NewFileItem>().Single(found => found.Extension == ".rar");
        new ChangeWriter(_system.Registry).Write(planner.KeepOrder(isKept: true).Writes);
        var kept = Order();
        new ChangeWriter(_system.Registry).Write(planner.Move(archive, planner.CanMove(archive, 1) ? 1 : -1).Writes);
        var moved = Order();
        var copy = CopyScenes.CopyOf(_system);
        var differences = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true).Differences;
        new ChangeWriter(_system.Registry).Write(_system.PlannerOf(_system.ReadCatalog()).TurnOff([item], "Picture").Writes);
        new ChangeWriter(_system.Registry).Write(_system.PlannerOf(_system.ReadCatalog()).TurnOn([_system.ReadCatalog().Find(item)!], "Picture").Writes);

        // Assert
        item.IsTakenByPackage.Should().BeTrue();
        look.News.Should().BeEmpty();
        Adviser.In(look.Catalog, isAtWork: false).Should().NotContain(suggestion => suggestion.Known.Id == "NewBitmap");
        Adviser.In(_system.WithoutPackage(Paint.FullName).ReadCatalog(), isAtWork: false).Should().Contain(suggestion => suggestion.Known.Id == "NewBitmap", "without the package it is a suggestion");
        kept.Should().Contain(".rar").And.NotContain(".bmp");
        moved.Should().BeEquivalentTo(kept).And.NotEqual(kept);
        differences.Should().BeEmpty("the copy has the item, and the order without it");
        Order().Should().Equal(moved);

        IReadOnlyList<string> Order() => NewFileOrder.Read(_system.Registry).Extensions;
    }

    /// <summary>As when the package came while the order was kept.</summary>
    [Fact]
    public void ExtensionThatAKeyHasToo_IsShownTwice_WhereTheOrderThatIsKeptNamesIt()
    {
        // Arrange
        new ChangeWriter(_system.Registry).Write(_system.PlannerOf(_system.ReadCatalog()).NewFiles.KeepOrder(isKept: true).Writes);
        _system.WithPackage(Notepad, Manifest(Type(".txt", "a.txt", "Notes")));

        // Act
        var kept = Names();
        new ChangeWriter(_system.Registry).Write(_system.PlannerOf(_system.ReadCatalog()).NewFiles.KeepOrder(isKept: false).Writes);

        // Assert
        kept.Should().Contain(["Text", "Notes"], "Windows does not find the two together then, and shows both");
        Names().Should().Contain("Notes").And.NotContain("Text");

        IEnumerable<string> Names() => CatalogPage.OfNewFiles(_system.ReadCatalog(), hidesTurnedOff: false).Groups.SelectMany(group => group.Items).Select(item => item.Name);
    }

    [Fact]
    public void Item_IsLeftAlone_ByEveryChange()
    {
        // Arrange
        AddBoth();
        var catalog = _system.ReadCatalog();
        var (planner, items) = (_system.PlannerOf(catalog), catalog.Items.Where(item => item is PackagedNewFile).ToList());

        // Act
        ChangePlan[] plans = [planner.TurnOff(items, "Notepad"), planner.ForSeveral(ChangeKind.TurnOff, items), planner.ForSeveral(ChangeKind.Delete, items), planner.Block(items[0], Hive.CurrentUser)];
        var order = planner.NewFiles.KeepOrder(isKept: true);

        // Assert
        plans.Should().OnlyContain(plan => plan.Writes.Count == 0);
        plans[2].LeftAlone.Should().Equal(items);
        items.Should().AllSatisfy(item => (PickedItems.Allows(item), item.CanBeDeleted, item.NeedsAdministrator, item.AllKeys.Count).Should().Be((false, false, false, 0)));
        order.Writes.OfType<ValueWrite>().Single(write => write.Name == "Classes").After!.Texts.Should().NotContain(extension => extension == ".bmp" || extension == ".notes");
    }

    [Fact]
    public void Item_IsInNoCopy_AndNoNews()
    {
        // Arrange
        var seen = new FakeSeenMenus();
        var news = new MenuNews(_system.Reader, _system.Registry, _system.Files, new FakeChangeLog(), seen, TimeProvider.System);
        news.Look(waitsForPrograms: false);
        var before = seen.Kept!.Items.Count;

        // Act
        AddBoth();
        var look = news.Look(waitsForPrograms: false);
        var copy = new CopyMaker(_system.Registry, _system.Files, _system.Shortcuts, new AppMenuSettings(_system.Registry, _system), @"C:\Users\Test").Make(look.Catalog, new CopyOrigin(default, "PC", "Windows", "1.0"));

        // Assert
        look.Catalog.Items.OfType<PackagedNewFile>().Should().HaveCount(2);
        look.News.Should().BeEmpty();
        seen.Kept.Items.Should().HaveCount(before);
        copy.Copy.Items.OfType<CopiedNewFile>().Select(item => item.Extension).Should().NotContain([".bmp", ".notes"]);
        copy.LeftOut.Should().BeEmpty();
    }

    [Theory]
    [InlineData(".bmp")]
    [InlineData("bitmap paint")]
    [InlineData("Microsoft.Paint_abc")]
    public void Item_IsFound(string text)
    {
        // Arrange
        AddBoth();

        // Act & Assert
        CatalogPage.Of(_system.ReadCatalog(), SearchQuery.Parse(text)!, hidesTurnedOff: false).Groups.Should().ContainSingle().Which.Items.Should().ContainSingle().Which.Name.Should().Be("Bitmap image");
    }

    [Fact]
    public void Item_IsListedWithItsApp()
    {
        // Arrange
        AddBoth();

        // Act & Assert
        CatalogPage.ByApp(_system.ReadCatalog(), hidesTurnedOff: false).Groups.OfType<AppGroup>().Single(app => app.Name == "Paint").Items.Should().ContainSingle();
    }

    private static InstalledPackage PackageOf(string name, string displayName) => new()
    {
        FullName = $"{name}_1.0.0.0_x64__abc",
        FamilyName = $"{name}_abc",
        DisplayName = displayName,
        InstallPath = $@"C:\Program Files\WindowsApps\{displayName}",
    };

    private static string Type(string extension, string file, string? name) =>
        $"""<uap:FileType uap4:ShellNewFileName="{file}" {(name is null ? "" : $"uap4:ShellNewDisplayName=\"{name}\"")}>{extension}</uap:FileType>""";

    private static string Manifest(string types) => $"""
        <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10" xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
            xmlns:uap4="http://schemas.microsoft.com/appx/manifest/uap/windows10/4" xmlns:uap10="http://schemas.microsoft.com/appx/manifest/uap/windows10/10">
          <Applications><Application><Extensions><uap:Extension Category="windows.fileTypeAssociation">
            <uap:FileTypeAssociation Name="files"><uap:SupportedFileTypes>{types}</uap:SupportedFileTypes></uap:FileTypeAssociation>
          </uap:Extension></Extensions></Application></Applications>
        </Package>
        """;

    private void AddBoth() => _system.WithPackage(Notepad, Manifest(Type(".notes", @"Assets\New.notes", "Notes"))).WithPackage(Paint, Manifest(Type(".bmp", @"Assets\NewBitmapImage.bmp", "Bitmap image")));

    private List<PackagedNewFile> Packaged() => [.. _system.ReadCatalog().Items.OfType<PackagedNewFile>()];
}
