using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Browsing;

public class ItemFactsTests
{
    private const string ClassId = "{ABCDEF01-2222-3333-4444-555555555555}";
    private const string Blocked = @"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked";
    private const string Classes = @"Software\Classes\*";

    private readonly FakeSystem _system = new();

    [Theory]
    [InlineData("extension", "HKCU", false)]
    [InlineData("extension", "HKLM", true)]
    [InlineData("packaged command", "HKCU", false)]
    [InlineData("packaged command", "HKLM", true)]
    [InlineData("command", "HKCU", false)]
    [InlineData("command", "HKLM", true)]
    public void ItemOfTheUser_NeedsAnAdministrator_WhenWhatTurnsItOffIsForAll(string kind, string hive, bool isForAll)
    {
        // Arrange
        switch (kind)
        {
            case "extension":
                _system.Registry.Add($@"HKCU\{Classes}\shellex\ContextMenuHandlers\Tool", ("", ClassId)).Add($@"{hive}\{Blocked}", (ClassId, ""));
                break;
            case "packaged command":
                _system.WithPackage(
                    new InstalledPackage { FullName = "Tool_1", FamilyName = "Tool_abc", DisplayName = "Tool" },
                    $"""<Package><FileExplorerContextMenus><ItemType Type="*"><Verb Id="Tool" Clsid="{ClassId}" /></ItemType></FileExplorerContextMenus></Package>""")
                    .Registry.Add($@"{hive}\{Blocked}", (ClassId, ""));
                break;
            default:
                _system.Registry.Add($@"HKCU\{Classes}\shell\Tool", ("", "Tool")).Add($@"{hive}\{Classes}\shell\Tool", ("LegacyDisable", ""));
                break;
        }

        // Act
        var catalog = _system.ReadCatalog();
        var item = catalog.Items.First();

        // Assert
        (item.State, item.RegisteredIn?.Hive ?? Hive.CurrentUser).Should().Be((MenuItemState.Disabled, Hive.CurrentUser));
        item.NeedsAdministrator.Should().Be(isForAll);
        _system.PlannerOf(catalog).TurnOn([item], item.Name).NeedsAdministrator.Should().Be(isForAll, "the item says what the change will need");
    }

    [Theory]
    [InlineData("System.FileExtension:=\".txt\" OR System.FileExtension:=\".log\"", @"SystemFileAssociations\.txt, SystemFileAssociations\.log", "Directory, SystemFileAssociations\\.txt, SystemFileAssociations\\.log")]
    [InlineData("(System.ItemType:=.md)", @"SystemFileAssociations\.md", @"Directory, SystemFileAssociations\.md")]
    [InlineData("System.Size:>1MB", "*", "Directory, AllFilesystemObjects")]
    [InlineData(null, "*", "Directory, AllFilesystemObjects")]
    public void CommandForSomeExtensions_IsShownForThose_AndNotForAllFiles(string? condition, string ofFiles, string ofFoldersAndFiles)
    {
        // Arrange
        ShellVerb In(MenuPlace place) => TestItems.Verb("Count", place) with { Condition = condition };

        // Act & Assert
        PlacesOf(In(MenuPlace.AllFiles)).Should().Be(ofFiles);
        PlacesOf(OwnCommand.Of([In(MenuPlace.Directory), In(MenuPlace.AllObjects)])).Should().Be(ofFoldersAndFiles, "no folder has an extension");
        In(MenuPlace.AllFiles).Places.Should().Equal([MenuPlace.AllFiles], "it is registered there");
    }

    /// <summary>Someone may have changed one of its keys by hand.</summary>
    [Theory]
    [InlineData("System.FileExtension:=\".txt\"", ".txt", @"SystemFileAssociations\.txt")]
    [InlineData("System.FileExtension:=\".txt\"", ".txt .md", @"SystemFileAssociations\.txt, SystemFileAssociations\.md")]
    [InlineData("System.FileExtension:=\".txt\"", "", "*")]
    [InlineData(null, ".txt", "*")]
    public void CommandInBothMenus_IsShownForWhatEitherHasItFor(string? ofClassic, string ofModern, string expected)
    {
        // Arrange
        var modern = new ModernVerb
        {
            Name = "Count",
            Owner = OwnerApp.Unknown,
            Key = RegistryLocation.ModernCommands.Child($"{OwnCommand.KeyPrefix}Count"),
            ShownFor = [MenuPlace.AllFiles],
            Extensions = ofModern.Split(' ', StringSplitOptions.RemoveEmptyEntries),
        };

        // Act & Assert
        PlacesOf(OwnCommand.Of([TestItems.Verb("Count") with { Condition = ofClassic }, modern])).Should().Be(expected);
    }

    private static string PlacesOf(MenuItem item) => string.Join(", ", item.NarrowedPlaces.Select(place => place.ClassKey));

    [Fact]
    public void KeyInTheOtherHive_IsOneOfTheKeys_AndToldApart()
    {
        // Arrange
        _system.Registry.Add($@"HKCU\{Classes}\shell\Tool", ("", "Tool")).Add($@"HKLM\{Classes}\shell\Tool", ("", "Tool")).Add($@"HKLM\{Classes}\shell\Other", ("", "Other"));

        // Act
        var items = _system.ReadCatalog().Items;

        // Assert
        var (ofUser, one) = (items.Single(item => item.Name == "Tool" && item.RegisteredIn!.Hive is Hive.CurrentUser), items.Single(item => item.Name == "Other"));
        ofUser.AllKeys.Should().Equal(new RegistryLocation(Hive.CurrentUser, $@"{Classes}\shell\Tool"), new RegistryLocation(Hive.LocalMachine, $@"{Classes}\shell\Tool"));
        ofUser.OtherKey.Should().Be(ofUser.AllKeys[1]);
        one.AllKeys.Should().ContainSingle();
        one.OtherKey.Should().BeNull();
    }

    [Theory]
    [InlineData(@"C:\Tools\tool.exe", true, true)]
    [InlineData(@"C:\Tools\TOOL.DLL", true, true)]
    [InlineData(@"C:\Tools\notes.txt", false, true)]
    [InlineData(@"C:\Tools\tool.bat", false, true)]
    [InlineData(@"C:\Tools\native.node", false, true)]
    // Asking for a file on a server signs in there.
    [InlineData(@"\\server\share\tool.exe", false, false)]
    [InlineData(@"\\?\UNC\server\share\tool.exe", false, false)]
    [InlineData("tool.exe", false, false)]
    [InlineData(null, false, false)]
    public void SignatureIsAskedFor_OfProgramsAndLibraries_OnThisComputer(string? file, bool ofCommand, bool ofLibrary)
    {
        // Arrange
        var owner = new OwnerApp("Tool", Publisher: null, file);

        // Act & Assert
        (TestItems.Verb("Tool") with { Owner = owner }).SignedFile.Should().Be(ofCommand ? file : null);
        (TestItems.Packaged("Tool") with { Owner = owner }).SignedFile.Should().Be(ofLibrary ? file : null, "the library behind a class may be called anything");
        (TestItems.Verb("Tool") with { Owner = owner, Problems = [new ReadProblem(ReadProblemKind.FileMissing, file ?? "")] }).SignedFile.Should().BeNull();
    }
}
