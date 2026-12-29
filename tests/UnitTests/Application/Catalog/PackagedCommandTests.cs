using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Catalog;

public class PackagedCommandTests
{
    private const string ClassId = "ABCDEF01-2222-3333-4444-555555555555";
    private const string BlockedList = @"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked";

    private static readonly InstalledPackage Package = new()
    {
        FullName = "Tool_1.0.0.0_x64__abc",
        FamilyName = "Tool_abc",
        DisplayName = "Tool",
        Publisher = "Tool Makers",
        InstallPath = @"C:\Program Files\WindowsApps\Tool",
        ContentPath = @"C:\Tools",
        LogoPath = @"C:\Tools\logo.png",
    };

    private readonly FakeSystem _system = new FakeSystem().WithFile(@"C:\Tools\menu\menu.dll", new FileDetails("Menu", null, null));

    [Fact]
    public void ClassOfManyPlaces_IsOneItem()
    {
        // Arrange
        _system.WithPackage(Package, Manifest(
            Menu(("*", "OpenTool"), ("Directory", "OpenTool"), (@"Directory\Background", "OpenToolHere")) + Drive("OpenTool"),
            $"""<com:SurrogateServer DisplayName="Tool commands"><com:Class Id="{ClassId}" Path="menu/menu.dll" ThreadingModel="STA" /></com:SurrogateServer>"""));

        // Act
        var command = ReadCommand();

        // Assert
        command.Should().BeEquivalentTo(new PackagedCommand
        {
            Name = "Tool commands",
            Owner = new OwnerApp("Tool", "Tool Makers", @"C:\Tools\menu\menu.dll"),
            Icon = new ImageIcon(@"C:\Tools\logo.png"),
            Package = Package,
            ClassId = Guid.Parse(ClassId),
            Verbs =
            [
                new PackagedVerb(MenuPlace.AllFiles, "OpenTool"),
                new PackagedVerb(MenuPlace.Directory, "OpenTool"),
                new PackagedVerb(MenuPlace.DirectoryBackground, "OpenToolHere"),
                new PackagedVerb(MenuPlace.Drive, "OpenTool"),
            ],
        });
        command.State.Should().Be(MenuItemState.Enabled);
    }

    [Theory]
    [InlineData(Hive.CurrentUser, "HKCU", "{abcdef01-2222-3333-4444-555555555555}")]
    [InlineData(Hive.LocalMachine, "HKLM", "{ABCDEF01-2222-3333-4444-555555555555}")]
    public void BlockedClass_TurnsTheCommandOff(Hive hive, string root, string valueName)
    {
        // Arrange
        _system.WithPackage(Package, Manifest(Menu(("*", "OpenTool")), Server));
        _system.Registry.Add($@"{root}\{BlockedList}", (valueName, ""));

        // Act
        var command = ReadCommand();

        // Assert
        command.State.Should().Be(MenuItemState.Disabled);
        command.DisableMarks.Should().Equal(new DisableMark(DisableMarkKind.Blocked, new RegistryLocation(hive, BlockedList), valueName));
    }

    [Theory]
    [InlineData("HKCU")]
    [InlineData("HKLM")]
    public void BlockedClass_TurnsTheExtensionOfAPackageOff(string root)
    {
        // Arrange
        _system.WithPackage(Package, Manifest("", Server, Handlers("*")));
        _system.Registry.Add($@"{root}\{BlockedList}", ($"{{{ClassId}}}", ""));

        // Act
        var item = _system.ReadCatalog().Items.Single();

        // Assert
        item.State.Should().Be(MenuItemState.Disabled);
    }

    /// <summary>The modern menu of Windows for ARM64 shows nothing of a library for x64, though the package is taken without an error. A program may be for x64 all the same.</summary>
    [Theory]
    [InlineData("SurrogateServer", "Path", "menu.dll", LibraryFit.EmulatedX64, 1)]
    [InlineData("SurrogateServer", "Path", "menu.dll", LibraryFit.EmulatedX86, 0)]
    [InlineData("SurrogateServer", "Path", "menu.dll", LibraryFit.Foreign, 0)]
    [InlineData("SurrogateServer", "Path", "menu.dll", LibraryFit.Fits, 0)]
    [InlineData("ExeServer", "Executable", "menu.exe", LibraryFit.EmulatedX64, 0)]
    public void CommandOfALibraryForX64_IsInNoMenuOfWindowsForArm64(string server, string attribute, string file, LibraryFit fit, int problems)
    {
        // Arrange
        var path = $@"C:\Tools\menu\{file}";
        var (onServer, onClass) = attribute is "Path" ? ("", $"Path=\"menu/{file}\"") : ($"{attribute}=\"menu/{file}\"", "");
        _system.WithFile(path, new FileDetails("Menu", null, null)).Fits[path] = fit;
        _system.WithPackage(Package, Manifest(Menu(("*", "OpenTool")), $"""<com:{server} DisplayName="Tool" {onServer}><com:Class Id="{ClassId}" {onClass} /></com:{server}>"""));

        // Act
        var command = ReadCommand();

        // Assert
        command.Owner.File.Should().Be(path);
        command.Problems.Should().BeEquivalentTo(Enumerable.Repeat(new ReadProblem(ReadProblemKind.FileForOtherProcessor, path), problems));
        command.IsInNoMenu.Should().Be(problems > 0);
        (LookQuestion.For(command) is null).Should().Be(problems > 0);
    }

    [Fact]
    public void ExtensionOfTheClassicMenu_IsReadFromTheManifest()
    {
        // Arrange
        _system.WithPackage(Package, Manifest(
            "",
            $"""<com:SurrogateServer DisplayName="Tool menu"><com:Class Id="{ClassId}" Path="menu/menu.dll" ThreadingModel="STA" /></com:SurrogateServer>""",
            Handlers("*", ".txt", "Directory", "directory")));

        // Act
        var item = _system.ReadCatalog().Items.Should().ContainSingle().Subject;

        // Assert
        item.Should().BeOfType<PackagedExtension>().Which.Should().BeEquivalentTo(new PackagedExtension
        {
            Name = "Tool menu",
            Owner = new OwnerApp("Tool", "Tool Makers", @"C:\Tools\menu\menu.dll"),
            Icon = new ImageIcon(@"C:\Tools\logo.png"),
            Package = Package,
            ClassId = Guid.Parse(ClassId),
            HandledPlaces = [MenuPlace.AllFiles, new MenuPlace(".txt"), MenuPlace.Directory],
        });
        item.Menu.Should().Be(MenuKind.Classic);
        item.State.Should().Be(MenuItemState.Enabled);
    }

    /// <summary>Whether the classic menu of Windows for ARM64 has it is not known, so nobody is told that it is not there, nor what it adds.</summary>
    [Fact]
    public void ExtensionOfAPackageForX64_IsNotAskedOnWindowsForArm64()
    {
        // Arrange
        const string file = @"C:\Tools\menu\menu.dll";
        _system.WithFile(file).WithPackage(Package, Manifest(
            "",
            $"""<com:SurrogateServer DisplayName="Tool menu"><com:Class Id="{ClassId}" Path="menu/menu.dll" ThreadingModel="STA" /></com:SurrogateServer>""",
            Handlers("*")));
        var before = _system.ReadCatalog().Items.Single();

        // Act
        _system.Fits[file] = LibraryFit.EmulatedX64;
        var item = _system.ReadCatalog().Items.Single();

        // Assert
        LookQuestion.For(before).Should().NotBeNull();
        LookQuestion.For(item).Should().BeNull();
        item.Problems.Should().BeEmpty();
    }

    [Fact]
    public void ClassInBothMenus_IsTwoItems()
    {
        // Arrange
        _system.WithPackage(Package, Manifest(Menu(("*", "OpenTool")), Server, Handlers("*")));

        // Act
        var items = _system.ReadCatalog().Items;

        // Assert
        items.Select(item => item.Menu).Should().Equal(MenuKind.Modern, MenuKind.Classic);
        items.Select(item => item.Id).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void FilesOfAPackage_AreTakenFromItsOwnFolder_WhenTheAppsHasNone()
    {
        // Arrange
        const string inPackage = @"C:\Program Files\WindowsApps\Tool\tool.exe";
        _system.WithFile(inPackage).WithPackage(Package, Manifest(
            Menu(("*", "OpenTool")), $"""<com:ExeServer Executable="tool.exe"><com:Class Id="{ClassId}" /></com:ExeServer>"""));

        // Act
        var command = ReadCommand();

        // Assert
        command.Owner.File.Should().Be(inPackage);
        command.Name.Should().Be("OpenTool", "a server without a name leaves only the id of the command");
    }

    [Fact]
    public void Icon_IsThatOfTheApp_WhenThePackageHasOne()
    {
        // Arrange
        const string icon = @"C:\Program Files\WindowsApps\Tool\icon.png";
        _system.WithFile(icon).WithPackage(Package, Manifest(Menu(("*", "OpenTool")), Server + """<uap:VisualElements Square44x44Logo="icon.png" />"""));

        // Act
        var command = ReadCommand();

        // Assert
        command.Icon.Should().Be(new ImageIcon(icon), "the logo of the package may be an empty picture");
    }

    [Fact]
    public void Icon_HasAnotherFileForALightBackground_WhenThePackageHasOne()
    {
        // Arrange
        const string folder = @"C:\Program Files\WindowsApps\Tool";
        _system.WithFile($@"{folder}\icon.png").WithFile($@"{folder}\light-icon.png")
            .WithPackage(Package, Manifest(Menu(("*", "OpenTool")), Server + """<uap:VisualElements Square44x44Logo="icon.png" />"""));

        // Act
        var command = ReadCommand();

        // Assert
        command.Icon.Should().Be(new ImageIcon($@"{folder}\icon.png", $@"{folder}\light-icon.png"));
    }

    [Fact]
    public void CommandWithoutItsServer_StaysWithAReason()
    {
        // Arrange
        _system.WithPackage(Package, Manifest(Menu(("*", "OpenTool")), ""));

        // Act
        var command = ReadCommand();

        // Assert
        command.Owner.Name.Should().Be("Tool");
        command.Problems.Should().Equal(new ReadProblem(ReadProblemKind.ClassNotRegistered, $"{{{ClassId}}}"));
    }

    [Fact]
    public void CommandWhoseLibraryIsGone_StaysWithAReason()
    {
        // Arrange
        _system.WithPackage(Package with { InstallPath = null }, Manifest(
            Menu(("*", "OpenTool")), $"""<com:SurrogateServer><com:Class Id="{ClassId}" Path="gone.dll" /></com:SurrogateServer>"""));

        // Act
        var command = ReadCommand();

        // Assert
        command.Problems.Should().Equal(new ReadProblem(ReadProblemKind.FileMissing, @"C:\Tools\gone.dll"));
    }

    [Theory]
    [InlineData("not a manifest")]
    [InlineData("<Package><FileExplorerContextMenus><ItemType Type=\"*\"><Verb Id=\"Open\" Clsid=\"none\" /></ItemType></FileExplorerContextMenus></Package>")]
    public void UnreadableManifest_IsAGap_AndOtherPackagesAreRead(string manifest)
    {
        // Arrange
        _system.WithPackage(Package with { FullName = "Broken_1" }, manifest).WithPackage(Package, Manifest(Menu(("*", "OpenTool")), Server));

        // Act
        var catalog = _system.ReadCatalog();

        // Assert
        catalog.Items.Should().ContainSingle();
        var gap = catalog.Gaps.Should().ContainSingle().Subject;
        gap.Kind.Should().Be(ReadProblemKind.PackageUnreadable);
        gap.Detail.Should().StartWith("Broken_1: ");
    }

    [Fact]
    public void PackageWithoutItsFiles_IsNoGap()
    {
        // Arrange
        _system.WithPackage(Package with { FullName = "Gone_1" }, manifest: null).WithPackage(Package, Manifest(Menu(("*", "OpenTool")), Server));

        // Act
        var catalog = _system.ReadCatalog();

        // Assert
        catalog.Items.Should().ContainSingle();
        catalog.Gaps.Should().BeEmpty("nothing is missing from the menus");
    }

    [Fact]
    public void WindowsWithoutAPackageList_StillHasItsClassicMenu()
    {
        // Arrange
        _system.HasNoPackageList = true;
        _system.Registry.Add(@"HKCU\Software\Classes\Drive\shell\Tool", ("", "Tool"));

        // Act
        var catalog = _system.ReadCatalog();

        // Assert
        catalog.Items.Should().ContainSingle();
        catalog.Gaps.Should().Equal(new ReadProblem(ReadProblemKind.PackageUnreadable, "The service is off."));
    }

    private static string Server => $"""<com:SurrogateServer><com:Class Id="{ClassId}" Path="menu\menu.dll" /></com:SurrogateServer>""";

    private static string Menu(params (string Type, string Id)[] verbs) => string.Concat(verbs.Select(verb =>
        $"""<desktop5:ItemType Type="{verb.Type}"><desktop5:Verb Id="{verb.Id}" Clsid="{ClassId.ToLowerInvariant()}" /></desktop5:ItemType>"""));

    private static string Drive(string id) =>
        $"""<desktop10:ItemType Type="Drive"><desktop10:Verb Id="{id}" Clsid="{ClassId}" /></desktop10:ItemType>""";

    private static string Handlers(params string[] types) => $"""
        <desktop9:Extension Category="windows.fileExplorerClassicContextMenuHandler">
          <desktop9:FileExplorerClassicContextMenuHandler>
            {string.Concat(types.Select(type => $"<desktop9:ExtensionHandler Type=\"{type}\" Clsid=\"{ClassId}\" />"))}
          </desktop9:FileExplorerClassicContextMenuHandler>
        </desktop9:Extension>
        """;

    private static string Manifest(string menu, string servers, string handlers = "") => $"""
        <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
                 xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
                 xmlns:com="http://schemas.microsoft.com/appx/manifest/com/windows10"
                 xmlns:desktop4="http://schemas.microsoft.com/appx/manifest/desktop/windows10/4"
                 xmlns:desktop5="http://schemas.microsoft.com/appx/manifest/desktop/windows10/5"
                 xmlns:desktop9="http://schemas.microsoft.com/appx/manifest/desktop/windows10/9"
                 xmlns:desktop10="http://schemas.microsoft.com/appx/manifest/desktop/windows10/10">
          <Applications>
            <Application Id="App" Executable="tool.exe" EntryPoint="Windows.FullTrustApplication">
              <Extensions>
                {handlers}
                <desktop4:Extension Category="windows.fileExplorerContextMenus">
                  <desktop4:FileExplorerContextMenus>{menu}</desktop4:FileExplorerContextMenus>
                </desktop4:Extension>
                <com:Extension Category="windows.comServer">
                  <com:ComServer>{servers}</com:ComServer>
                </com:Extension>
              </Extensions>
            </Application>
          </Applications>
        </Package>
        """;

    private PackagedCommand ReadCommand() =>
        _system.ReadCatalog().Items.Should().ContainSingle().Which.Should().BeOfType<PackagedCommand>().Subject;
}
