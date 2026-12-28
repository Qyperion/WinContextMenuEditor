using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Catalog;

public class ShellExtensionTests
{
    private const string ClassId = "{ABCDEF01-2222-3333-4444-555555555555}";
    private const string ClassKey = $@"HKLM\Software\Classes\CLSID\{ClassId}";
    private const string Handlers = @"HKLM\Software\Classes\Directory\shellex\ContextMenuHandlers";
    private const string HandlersMovedAside = @"HKLM\Software\Classes\Directory\shellex\-ContextMenuHandlers";
    private const string BlockedList = @"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked";
    private const string Library = @"C:\Tools\menu.dll";

    private readonly FakeSystem _system = new FakeSystem().WithFile(Library, new FileDetails("Toolbox", "Tool Makers", "Menu of the tool"));

    [Fact]
    public void Extension_TellsItsClassAndOwner()
    {
        // Arrange
        AddClass("Tool Menu");
        _system.Registry.Add($@"{Handlers}\Tool", ("", ClassId));

        // Act
        var extension = ReadExtension();

        // Assert
        extension.Should().BeEquivalentTo(new ShellExtension
        {
            Place = MenuPlace.Directory,
            Key = KeyOf($@"{Handlers}\Tool"),
            Name = "Tool Menu",
            ClassId = Guid.Parse(ClassId),
            Owner = new OwnerApp("Toolbox", "Tool Makers", Library),
            Icon = new ModuleIcon(Library, 0),
        });
        extension.State.Should().Be(MenuItemState.Enabled);
    }

    [Theory]
    [InlineData("Tool Menu", "Tool", ClassId, "Tool Menu")]
    [InlineData("", "Tool", ClassId, "Tool")]
    [InlineData("", ClassId, "Pin the tool", "Pin the tool")]
    [InlineData("", ClassId, "", "Menu of the tool")]
    [InlineData("", ClassId, ClassId, "Menu of the tool")]
    public void Name_IsTheClosestThatWindowsKnows(string className, string key, string value, string expected)
    {
        // Arrange
        AddClass(className);
        _system.Registry.Add($@"{Handlers}\{key}", ("", value));

        // Act
        var extension = ReadExtension();

        // Assert
        extension.Name.Should().Be(expected);
        extension.ClassId.Should().Be(Guid.Parse(ClassId));
    }

    [Fact]
    public void LocalizedNameOfTheClass_ComesFirst()
    {
        // Arrange
        AddClass("Tool Menu");
        _system.WithText("@menu.dll,-5", "Меню інструмента");
        _system.Registry.Add(ClassKey, ("LocalizedString", "@menu.dll,-5")).Add($@"{Handlers}\Tool", ("", ClassId));

        // Act
        var extension = ReadExtension();

        // Assert
        extension.Name.Should().Be("Меню інструмента");
    }

    [Fact]
    public void KeyMovedAside_TurnsTheExtensionOff_AndACopyInPlaceStaysOn()
    {
        // Arrange
        AddClass("Tool Menu");
        _system.Registry.Add($@"{Handlers}\Tool", ("", ClassId)).Add($@"{HandlersMovedAside}\Tool", ("", ClassId));

        // Act
        var extensions = _system.ReadCatalog().Items.Cast<ShellExtension>().ToList();

        // Assert
        var aside = KeyOf($@"{HandlersMovedAside}\Tool");
        extensions.Select(extension => (extension.Key, extension.State)).Should().Equal(
            (KeyOf($@"{Handlers}\Tool"), MenuItemState.Enabled), (aside, MenuItemState.Disabled));
        extensions[1].DisableMarks.Should().Equal(new DisableMark(DisableMarkKind.MovedAside, aside, ValueName: null));
    }

    [Theory]
    [InlineData(Handlers, HandlersMovedAside)]
    [InlineData(HandlersMovedAside, Handlers)]
    public void ExtensionOfAnOlderReading_IsFound_AfterItsKeyWasMoved(string before, string after)
    {
        // Arrange
        var older = CatalogWith(before).Items.Single();
        var catalog = CatalogWith(after);

        // Act
        var found = catalog.Find(older);

        // Assert
        found.Should().Be(catalog.Items.Single());
        CatalogWith(@"HKCU\Software\Classes\Drive\shellex\ContextMenuHandlers").Find(older).Should().BeNull();

        static MenuCatalog CatalogWith(string handlers)
        {
            var system = new FakeSystem();
            system.Registry.Add($@"{handlers}\Tool", ("", ClassId));
            return system.ReadCatalog();
        }
    }

    [Fact]
    public void ExtensionThatIsThereTwice_IsFoundByItsKey()
    {
        // Arrange
        _system.Registry.Add($@"{Handlers}\Tool", ("", ClassId)).Add($@"{HandlersMovedAside}\Tool", ("", ClassId));
        var catalog = _system.ReadCatalog();

        // Act
        var found = catalog.Items.Select(catalog.Find);

        // Assert
        found.Should().Equal(catalog.Items);
    }

    [Theory]
    [InlineData(Hive.CurrentUser, "HKCU", "{ABCDEF01-2222-3333-4444-555555555555}")]
    [InlineData(Hive.LocalMachine, "HKLM", "{abcdef01-2222-3333-4444-555555555555}")]
    public void BlockedClass_TurnsTheExtensionOff_InEitherCase(Hive hive, string root, string valueName)
    {
        // Arrange
        AddClass("Tool Menu");
        _system.Registry.Add($@"{Handlers}\Tool", ("", ClassId)).Add($@"{root}\{BlockedList}", (valueName, "Tool"));

        // Act
        var extension = ReadExtension();

        // Assert
        extension.State.Should().Be(MenuItemState.Disabled);
        extension.DisableMarks.Should().Equal(new DisableMark(DisableMarkKind.Blocked, new RegistryLocation(hive, BlockedList), valueName));
    }

    [Theory]
    [InlineData("ABCDEF01-2222-3333-4444-555555555555")]
    [InlineData("(ABCDEF01-2222-3333-4444-555555555555)")]
    [InlineData(" {ABCDEF01-2222-3333-4444-555555555555}")]
    [InlineData("ABCDEF01222233334444555555555555")]
    [InlineData("not a class")]
    public void NameWindowsDoesNotLookFor_BlocksNothing(string valueName)
    {
        // Arrange
        AddClass("Tool Menu");
        _system.Registry.Add($@"{Handlers}\Tool", ("", ClassId)).Add($@"HKCU\{BlockedList}", (valueName, "Tool"));

        // Act
        var extension = ReadExtension();

        // Assert
        extension.State.Should().Be(MenuItemState.Enabled);
    }

    [Fact]
    public void ClassBlockedTwice_HasBothMarks()
    {
        // Arrange
        AddClass("Tool Menu");
        _system.Registry.Add($@"{Handlers}\Tool", ("", ClassId))
            .Add($@"HKCU\{BlockedList}", (ClassId, ""))
            .Add($@"HKLM\{BlockedList}", (ClassId, ""));

        // Act
        var extension = ReadExtension();

        // Assert
        extension.DisableMarks.Select(mark => (mark.Key.Hive, mark.ValueName)).Should().Equal(
            (Hive.CurrentUser, ClassId), (Hive.LocalMachine, ClassId));
    }

    [Fact]
    public void BlockedListThatMayNotBeRead_IsAGap_AndTheStateUnknown()
    {
        // Arrange
        AddClass("Tool Menu");
        _system.Registry.Add($@"{Handlers}\Tool", ("", ClassId)).Deny($@"HKLM\{BlockedList}");

        // Act
        var catalog = _system.ReadCatalog();

        // Assert
        catalog.Gaps.Should().Equal(new ReadProblem(ReadProblemKind.KeyUnreadable, $@"HKLM\{BlockedList}"));
        catalog.Items.Should().ContainSingle().Which.State.Should().Be(MenuItemState.Unknown);
    }

    [Fact]
    public void DotNetExtension_BelongsToItsOwnLibrary()
    {
        // Arrange
        _system.Registry
            .Add($@"{ClassKey}\InprocServer32", ("", "mscoree.dll"), ("CodeBase", "file:///C:/Tools/menu.dll"))
            .Add($@"{Handlers}\Tool", ("", ClassId));

        // Act
        var extension = ReadExtension();

        // Assert
        extension.Owner.File.Should().Be(Library);
    }

    [Fact]
    public void ClassOfAPackage_BelongsToThePackage()
    {
        // Arrange
        _system.WithPackage(
            new InstalledPackage { FullName = "Tool_1", FamilyName = "Tool", DisplayName = "Packaged tool", ContentPath = @"C:\Tools" },
            $"""
            <Package><ComServer><SurrogateServer DisplayName="Tool Menu"><Class Id="{ClassId}" Path="menu.dll" /></SurrogateServer></ComServer></Package>
            """);
        _system.Registry.Add($@"{Handlers}\Tool", ("", ClassId));

        // Act
        var extension = ReadExtension();

        // Assert
        extension.Name.Should().Be("Tool Menu");
        extension.Owner.Should().Be(new OwnerApp("Packaged tool", Publisher: null, Library));
        extension.Problems.Should().BeEmpty();
    }

    [Fact]
    public void ExtensionThatCannotWork_StaysWithAReason()
    {
        // Arrange
        const string gone = "{ABCDEF01-0000-0000-0000-000000000001}";
        _system.Registry
            .Add($@"{Handlers}\1 no class", ("", "Tool"))
            .Add($@"{Handlers}\2 not registered", ("", ClassId))
            .Add($@"{Handlers}\3 no file", ("", gone))
            .Add($@"HKLM\Software\Classes\CLSID\{gone}\InprocServer32", ("", @"C:\Gone\gone.dll"));

        // Act
        var items = _system.ReadCatalog().Items;

        // Assert
        items.SelectMany(item => item.Problems).Should().Equal(
            new ReadProblem(ReadProblemKind.NoClassId, $@"{Handlers}\1 no class"),
            new ReadProblem(ReadProblemKind.ClassNotRegistered, ClassId),
            new ReadProblem(ReadProblemKind.FileMissing, @"C:\Gone\gone.dll"));
        items.Should().AllSatisfy(item => item.State.Should().Be(MenuItemState.Enabled));
    }

    [Fact]
    public void ExtensionForDragging_IsAnItemOfThatMenu_AndOfNoOther()
    {
        // Arrange
        AddClass("Tool Menu");
        _system.Registry.Add(@"HKLM\Software\Classes\Folder\shellex\DragDropHandlers\Tool", ("", ClassId)).Add(@"HKCU\Software\Classes\Drive\shellex\-DragDropHandlers\Tool", ("", ClassId));
        var package = new InstalledPackage { FullName = "Tool_1", FamilyName = "Tool_abc", DisplayName = "Packaged tool" };
        _system.WithPackage(package, $"""
            <Package><FileExplorerClassicDragDropContextMenuHandler><ExtensionHandler Type="Directory" Clsid="{ClassId}" /></FileExplorerClassicDragDropContextMenuHandler>
            <FileExplorerClassicContextMenuHandler><ExtensionHandler Type="Directory" Clsid="{ClassId}" /></FileExplorerClassicContextMenuHandler></Package>
            """);

        // Act
        var items = _system.ReadCatalog().Items;

        // Assert
        items.Select(item => item.Id).Should().OnlyHaveUniqueItems().And.HaveCount(4);
        var dragged = items.Where(item => item.Menu is MenuKind.Dragging).ToList();
        dragged.Select(item => (item.Places[0], item.State)).Should().BeEquivalentTo(new[]
        {
            (MenuPlace.Folder, MenuItemState.Enabled), (MenuPlace.Drive, MenuItemState.Disabled), (MenuPlace.Directory, MenuItemState.Enabled),
        });
        dragged.Should().AllSatisfy(item => item.Targets.Should().Equal(ClickTarget.Dragging));
        items.Except(dragged).Should().ContainSingle().Which.Targets.Should().Equal(ClickTarget.Folders);
    }

    private static RegistryLocation KeyOf(string path) => new(Hive.LocalMachine, path[@"HKLM\".Length..]);

    private void AddClass(string name) =>
        _system.Registry.Add(ClassKey, ("", name)).Add($@"{ClassKey}\InprocServer32", ("", Library));

    private ShellExtension ReadExtension() =>
        _system.ReadCatalog().Items.Should().ContainSingle().Which.Should().BeOfType<ShellExtension>().Subject;
}
