using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Catalog;

public class FileTypeReaderTests
{
    private const string Classes = @"HKLM\Software\Classes";

    private readonly FakeSystem _system = new();

    [Fact]
    public void ItemsOfAType_ComeFromItsProgramItsExtensionAndItsKind_AndAreNotAmongThoseOfAllFiles()
    {
        // Arrange
        Add("*", "All");
        Add("Text", "open");
        Add("Text", "Print");
        Add(@"SystemFileAssociations\.txt", "Count");
        Add(@"SystemFileAssociations\text", "Edit");
        Add("Other", "Else");
        _system.WithFileType(".txt", "Text", "text");

        // Act
        var catalog = Read(".txt");
        var page = CatalogPage.OfType(catalog, hidesTurnedOff: false);

        // Assert
        page.Groups.Cast<TypeGroup>().Select(group => $"{group.Key.Role}: {string.Join(", ", group.Items.Select(item => item.Name))}")
            .Should().Equal("Program: open, Print", "Type: Count", "Kind: Edit");
        catalog.Items.Select(item => item.Name).Should().Equal("All");
        CatalogPage.Of(catalog, ClickTarget.Files, hidesTurnedOff: false).Count.Should().Be(1);
        catalog.Type!.Items.Should().AllSatisfy(item => item.Menu.Should().Be(MenuKind.OfType));
    }

    /// <summary>No menu shows it, and Windows calls it as it calls the other one.</summary>
    [Fact]
    public void CommandForPrinters_IsNoItem()
    {
        // Arrange
        Add("Text", "print");
        Add("Text", "PrintTo");
        _system.WithFileType(".txt", "Text");

        // Act & Assert
        Read(".txt").Type!.Items.OfType<ShellVerb>().Select(item => item.Key.Name).Should().Equal("print");
    }

    [Fact]
    public void WithoutAProgram_TheExtensionItselfCounts()
    {
        // Arrange
        Add(".txt", "Direct");
        Add("Unknown", "OpenWith");

        // Act
        var keys = Read(".txt").Type!.Keys;

        // Assert
        keys.Select(key => (key.Place.ClassKey, key.Role)).Should().Equal(
            (".txt", TypeKeyRole.NoProgram), ("Unknown", TypeKeyRole.NoProgram), (@"SystemFileAssociations\.txt", TypeKeyRole.Type));
    }

    [Theory]
    [InlineData("text", @"SystemFileAssociations\text")]
    [InlineData("document", @"SystemFileAssociations\document")]
    [InlineData("image", @"SystemFileAssociations\image")]
    [InlineData("video", @"SystemFileAssociations\video")]
    [InlineData("audio", @"SystemFileAssociations\audio")]
    [InlineData("compressed", @"SystemFileAssociations\compressed")]
    [InlineData("system", @"SystemFileAssociations\system")]
    [InlineData("Directory.Document", @"SystemFileAssociations\Directory.Document")]
    [InlineData("Directory.Image", @"SystemFileAssociations\Directory.Image")]
    [InlineData("Directory.Video", @"SystemFileAssociations\Directory.Video")]
    [InlineData("Directory.Audio", @"SystemFileAssociations\Directory.Audio")]
    [InlineData("lnkfile", "lnkfile")]
    [InlineData("Launcher.ImmersiveApplication", "Launcher.ImmersiveApplication")]
    [InlineData("Launcher.DesktopPackagedApplication", "Launcher.DesktopPackagedApplication")]
    [InlineData("exefile", "exefile")]
    [InlineData("Unknown", "Unknown")]
    public void TypeWithAKeyOfItsOwn_IsOffered_AndItsItemsAreOnItsPageAndInASearch(string type, string place)
    {
        // Arrange
        Add(place, "Command");
        _system.Registry.Add($@"HKCU\Software\Classes\{place}\shellex\ContextMenuHandlers\Extension");

        // Act
        var page = CatalogPage.OfType(Read(type), hidesTurnedOff: false);
        var found = _system.ReadCatalog(new CatalogScope(HasAllTypes: true)).ItemsOfTypes;

        // Assert
        page.Groups.Cast<TypeGroup>().Should().ContainSingle().Which.Items.Select(item => item.Name).Should().Equal("Command", "Extension");
        found.Select(item => item.Name).Should().Equal("Command", "Extension");
        FileType.KindsOfFiles.Concat(FileType.KindsOfFolders).Concat(FileType.Special).Should().Contain(new FileType(type));
    }

    [Fact]
    public void Programs_HaveWhatTheirExtensionHas_AndTheirClassFirst()
    {
        // Arrange
        Add("exefile", "open");
        Add("exefile", "runas");
        Add(@"SystemFileAssociations\.exe", "Inspect");
        Add(@"SystemFileAssociations\application", "Scan");
        Add(".exe", "Direct");
        AddPackage(".exe");
        _system.WithFileType(".exe", "exefile", "application");

        // Act
        var (programs, typed) = (Read("exefile"), Read(".exe"));
        var changed = _system.WithFileType(".exe", "Other", "application").Reader.Read(new CatalogScope(FileType.Programs)).Type!;

        // Assert
        GroupsOf(programs).Should().Equal("Modern: Packaged", "exefile: open, runas", @"SystemFileAssociations\.exe: Inspect", @"SystemFileAssociations\application: Scan");
        GroupsOf(typed).Should().Equal(GroupsOf(programs), "it is the same menu");
        programs.Type!.Items.Select(item => (item.Name, item.Lock)).Should().Equal(
            ("open", ItemLock.OpensFiles), ("runas", ItemLock.RunsPrograms), ("Inspect", ItemLock.RunsPrograms), ("Scan", ItemLock.OfAllUsers));
        changed.Keys.Select(key => key.Place.ClassKey).Should().Equal("exefile", "Other", @"SystemFileAssociations\.exe", @"SystemFileAssociations\application");
    }

    [Fact]
    public void Shortcuts_HaveWhatPackagesHaveForThem_ButNothingOfTheirExtension()
    {
        // Arrange
        Add("lnkfile", "Inspect");
        Add(@"SystemFileAssociations\.lnk", "Ignored");
        AddPackage(".LNK");
        _system.WithFileType(".lnk", "lnkfile");

        // Act & Assert
        GroupsOf(Read("lnkfile")).Should().Equal("Modern: Packaged", "lnkfile: Inspect");
    }

    [Theory]
    [InlineData(".txt", "HKLM", "Text", "open", ItemLock.OpensFiles)]
    [InlineData(".txt", "HKCU", "Text", "open", ItemLock.OpensFiles)]
    [InlineData(".txt", "HKLM", "Text", "print", null)]
    [InlineData(".exe", "HKLM", "exefile", "runas", ItemLock.RunsPrograms)]
    [InlineData(".exe", "HKCU", "exefile", "runas", null)]
    [InlineData(".exe", "HKLM", @"SystemFileAssociations\.exe", "Tool", ItemLock.RunsPrograms)]
    [InlineData(".log", "HKLM", @"Applications\tool.exe", "edit", ItemLock.OfAllUsers)]
    [InlineData("text", "HKLM", @"SystemFileAssociations\text", "open", ItemLock.OfAllUsers)]
    [InlineData("text", "HKCU", @"SystemFileAssociations\text", "open", null)]
    [InlineData("image", "HKLM", @"SystemFileAssociations\image", "edit", null)]
    public void ItemNobodyMayChangeHere_SaysWhy(string type, string hive, string place, string verb, ItemLock? expected)
    {
        // Arrange
        _system.WithFileType(".txt", "Text").WithFileType(".exe", "exefile").WithFileType(".log", @"Applications\tool.exe");
        foreach (var program in new[] { "Text", "exefile", @"Applications\tool.exe" })
            Add(program, "open");
        _system.Registry.Add($@"{hive}\Software\Classes\{place}\shell\{verb}\command", ("", "tool.exe"));

        // Act
        var item = Read(type).Type!.Items.Single(item => item.RegisteredIn!.ToString() == $@"{hive}\Software\Classes\{place}\shell\{verb}");

        // Assert
        item.Lock.Should().Be(expected);
        item.CanBeEdited.Should().Be(expected is null);
        item.CanBeDeleted.Should().Be(expected is null);
    }

    [Theory]
    [InlineData("exefile", ItemLock.RunsPrograms)]
    [InlineData(@"SystemFileAssociations\image", null)]
    public void ExtensionOfTheUserThatIsNamedByItsClass_StaysOn_WhenItsHalfForAllUsersHasTo(string place, ItemLock? expected)
    {
        // Arrange
        foreach (var hive in new[] { "HKCU", "HKLM" })
            _system.Registry.Add($@"{hive}\Software\Classes\{place}\shellex\ContextMenuHandlers\{{ABCDEF01-2222-3333-4444-555555555555}}", ("", "Tool"));

        // Act
        var items = Read(place.Split('\\')[^1]).Type!.Items;

        // Assert
        items.Should().HaveCount(2).And.AllSatisfy(item => item.Lock.Should().Be(expected));
    }

    [Theory]
    [InlineData("", "CommandStateHandler")]
    [InlineData("", "ExplorerCommandHandler")]
    [InlineData(@"\command", "DelegateExecute")]
    [InlineData(@"\DropTarget", "CLSID")]
    public void CommandThatAClassHasAPartIn_IsNotDeletedForAllUsers(string key, string value)
    {
        // Arrange
        _system.WithFileType(".txt", "Text");
        Add("Text", "open");
        foreach (var hive in new[] { "HKCU", "HKLM" })
            _system.Registry.Add($@"{hive}\Software\Classes\Text\shell\{hive}{key}", (value, "no class id"));

        // Act
        var items = Read(".txt").Type!.Items;

        // Assert
        items.Where(item => item.CanBeDeleted).Select(item => item.Name).Should().Equal("HKCU");
    }

    [Fact]
    public void CommandsOfAType_StayOn_WhenItCannotBeToldWhichOpensTheFiles()
    {
        // Arrange
        _system.WithFileType(".txt", "Text");
        _system.Registry.Add(@"HKCU\Software\Classes\Text\shell\open").Add(@"HKCU\Software\Classes\Text\shell\print").Deny(@"HKLM\Software\Classes\Text\shell");

        // Act
        var items = Read(".txt").Type!.Items;

        // Assert
        items.Should().HaveCount(2).And.AllSatisfy(item => item.Lock.Should().Be(ItemLock.OpensFiles));
    }

    [Fact]
    public void AnotherType_IsReadWithoutTheRestOfTheMenus()
    {
        // Arrange
        _system.WithFileType(".txt", "Text").WithFileType(".log", "Log");
        Add("Text", "print");
        Add("Log", "clear");
        Add("*", "Tool");
        var reader = _system.Reader;
        var catalog = reader.Read(new CatalogScope(new FileType(".txt")));

        // Act
        Add("*", "Later");
        var other = reader.With(catalog, new CatalogScope(new FileType(".log")));
        var none = reader.With(other, new CatalogScope());

        // Assert
        catalog.Type!.Items.Select(item => item.Name).Should().Equal("print");
        other.Type!.Items.Select(item => item.Name).Should().Equal("clear");
        other.Items.Should().BeSameAs(catalog.Items);
        none.Type.Should().BeNull();
        reader.Read().Items.Select(item => item.Name).Should().Contain("Later");
    }

    [Fact]
    public void OpenThatAnotherProgramTurnedOff_CanBeTurnedOnAgain()
    {
        // Arrange
        _system.WithFileType(".txt", "Text");
        _system.Registry.Add(@"HKCU\Software\Classes\Text\shell\open", ("LegacyDisable", "")).Add(@"HKCU\Software\Classes\Text\shell\open\command", ("", "tool.exe")).Add(@"HKCU\Software\Classes\Text\shell\print");

        // Act
        var items = Read(".txt").Type!.Items;

        // Assert
        items.Select(item => (item.Name, item.Lock)).Should().Equal(("open", null), ("print", ItemLock.OpensFiles));
    }

    [Fact]
    public void CommandWithWhichAKindOfFoldersOpens_StaysOn()
    {
        // Arrange
        Add("Folder", "open");
        Add(@"SystemFileAssociations\Directory.Image", "Slideshow");

        // Act
        var item = Read("Directory.Image").Type!.Items.Single();

        // Assert
        item.Lock.Should().Be(ItemLock.OpensFiles, "it comes before the command of all folders");
        ClickTarget.Folders.Shows(item).Should().BeTrue();
        ClickTarget.Files.Shows(item).Should().BeFalse();
    }

    [Fact]
    public void CommandTheUserMadeForAType_IsAmongTheirCommands_WhateverPageIsOpen()
    {
        // Arrange
        foreach (var place in new[] { @"SystemFileAssociations\.txt", "exefile" })
            _system.Registry.Add($@"HKCU\Software\Classes\{place}\shell\{OwnCommand.KeyPrefix}Tool\command", ("", "tool.exe"));
        Add(@"SystemFileAssociations\.txt", "Other");

        // Act
        var catalog = _system.ReadCatalog();

        // Assert
        catalog.OwnCommands.Should().ContainSingle().Which.Places.Select(place => place.ClassKey).Should().BeEquivalentTo(@"SystemFileAssociations\.txt", "exefile");
        catalog.Items.Should().HaveCount(2).And.AllSatisfy(item => item.Menu.Should().Be(MenuKind.Classic));
    }

    [Fact]
    public void AllTypes_AreReadOnce_ForASearch()
    {
        // Arrange
        _system.WithFileType(".txt", "Text", "text").WithFileType(".log", "Text", "text");
        foreach (var extension in new[] { ".txt", ".log", ".LOG" })
            _system.Registry.Add($@"{Classes}\{extension}");
        Add("Text", "open");
        Add(@"SystemFileAssociations\text", "Edit");
        Add("lnkfile", "Runas");

        // Act
        var catalog = _system.ReadCatalog(new CatalogScope(new FileType(".txt"), HasAllTypes: true));

        // Assert
        catalog.Extensions.Should().Equal(".log", ".txt");
        catalog.ItemsOfTypes.Select(item => item.Name).Should().Equal("open", "Edit", "Runas");
        CatalogPage.Of(catalog, SearchQuery.Parse("open")!, hidesTurnedOff: false).Count.Should().Be(1);
        CatalogPage.Of(_system.ReadCatalog(), SearchQuery.Parse("open")!, hidesTurnedOff: false).Count.Should().Be(0);
    }

    [Fact]
    public void CommandThatOpensOneTypeOfAKind_StaysOn_ThoughAnotherTypeOfItHasAProgram()
    {
        // Arrange
        _system.WithFileType(".aaa", "Paint", "image").WithFileType(".zzz", program: null, "image");
        foreach (var extension in new[] { ".aaa", ".zzz" })
            _system.Registry.Add($@"{Classes}\{extension}");
        Add("Paint", "open");
        Add(@"SystemFileAssociations\image", "view");
        Add(@"SystemFileAssociations\image", "zoom");

        // Act
        var items = _system.ReadCatalog(new CatalogScope(HasAllTypes: true)).ItemsOfTypes;

        // Assert
        items.Select(item => (item.Name, item.Lock)).Should().Equal(("open", ItemLock.OpensFiles), ("view", ItemLock.OpensFiles), ("zoom", null));
    }

    private static IEnumerable<string> GroupsOf(MenuCatalog catalog) => CatalogPage.OfType(catalog, hidesTurnedOff: false).Groups.Select(group =>
        $"{(group is TypeGroup { Key.Place.ClassKey: var key } ? key : ((MenuGroup)group).Menu.ToString())}: {string.Join(", ", group.Items.Select(item => item.Name))}");

    private void AddPackage(string type)
    {
        const string classId = "ABCDEF01-2222-3333-4444-555555555555";
        _system.WithPackage(
            new InstalledPackage { FullName = "Tool_1", FamilyName = "Tool", DisplayName = "Tool", InstallPath = @"C:\Tool" },
            $"""<Package><FileExplorerContextMenus><ItemType Type="{type}"><Verb Id="Packaged" Clsid="{classId}" /></ItemType></FileExplorerContextMenus></Package>""");
    }

    private MenuCatalog Read(string type) => _system.ReadCatalog(new CatalogScope(new FileType(type)));

    private void Add(string place, string verb) => _system.Registry.Add($@"{Classes}\{place}\shell\{verb}\command", ("", "tool.exe"));
}
