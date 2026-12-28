using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Browsing;

public class SearchQueryTests
{
    private static readonly ShellVerb Verb = TestItems.Verb("Open Git Bash here", MenuPlace.DirectoryBackground, app: "Git", command: "\"C:\\Tools\\git-bash.exe\" \"--cd=%v.\"");

    private static readonly RegistryLocation NewFileKey = new(Hive.LocalMachine, @"Software\Classes\Extension\ShellNew");

    private static readonly PackagedCommand Packaged = TestItems.Packaged("Edit with Editor", app: "Editor", places: [MenuPlace.AllFiles, new MenuPlace(".bmp")]);

    /// <summary>An item of each of the other kinds. Nothing but its name is in more than one of its texts.</summary>
    private static readonly Dictionary<string, MenuItem> Others = new(StringComparer.Ordinal)
    {
        ["own"] = OwnCommand.Of([TestItems.Verb($"{OwnCommand.KeyPrefix}Notes", app: null, command: "\"C:\\Editors\\pad.exe\" --wrap \"%V\"")]),
        ["new"] = new NewFileItem
        {
            Name = "Notes",
            Owner = OwnerApp.Unknown,
            Extension = ".note",
            Class = "Notes.1",
            Key = NewFileKey,
            Keys = [NewFileKey],
            Template = new NewFileTemplate(NewFileContent.Copy, @"C:\Templates\empty.dat"),
        },
        ["send to"] = new SendToItem { Name = "Notes", Owner = OwnerApp.Unknown, File = new MenuFile(MenuFolder.SendTo, "Shortcut.lnk"), Target = @"C:\Editors\pad.exe", Arguments = "--wrap" },
        ["win+x"] = new WinXItem { Name = "Notes", Owner = OwnerApp.Unknown, File = new MenuFile(MenuFolder.WinX, @"Group2\4 - Shortcut.lnk"), Label = "Shortcut", Target = @"C:\Editors\pad.exe", Arguments = "--wrap" },
        ["open with"] = new OpenWithItem { Name = "Notes", Owner = OwnerApp.Unknown, Key = new RegistryLocation(Hive.CurrentUser, @"Software\Classes\Applications\alias.exe"), Command = "\"C:\\Editors\\pad.exe\" \"%1\"" },
    };

    [Theory]
    [InlineData("bash")]
    [InlineData("GIT")]
    [InlineData("git-bash.exe")]
    [InlineData(@"HKLM\Software\Classes\Directory\Background")]
    [InlineData(@"HKEY_LOCAL_MACHINE\SOFTWARE\Classes")]
    [InlineData("background git")]
    [InlineData("  bash   here ")]
    public void Command_IsFound(string text) => SearchQuery.Parse(text)!.Matches(Verb).Should().BeTrue();

    [Theory]
    [InlineData("Editor")]
    [InlineData("makers")]
    [InlineData(@"C:\Tools\menu.dll")]
    [InlineData("{abcdef01-2222-3333-4444-555555555555}")]
    [InlineData("ABCDEF01-2222")]
    [InlineData("Vendor.Tool_1.0.0.0_x64__abc")]
    [InlineData("Vendor.Tool_abc")]
    [InlineData("OpenTool")]
    [InlineData(".bmp")]
    public void PackagedCommand_IsFound(string text) => SearchQuery.Parse(text)!.Matches(Packaged).Should().BeTrue();

    [Theory]
    [InlineData("own", "pad.exe")]
    [InlineData("own", "--WRAP")]
    [InlineData("own", "notes editors")]
    [InlineData("new", ".note")]
    [InlineData("new", @"C:\Templates\empty.dat")]
    [InlineData("new", "notes dat")]
    [InlineData("send to", "Shortcut.lnk")]
    [InlineData("send to", @"C:\Editors\pad.exe")]
    [InlineData("send to", "--wrap")]
    [InlineData("win+x", @"Group2\4 - ")]
    [InlineData("win+x", @"C:\Editors\pad.exe")]
    [InlineData("win+x", "--wrap")]
    [InlineData("open with", @"C:\Editors\pad.exe")]
    [InlineData("open with", "notes alias.exe")]
    public void ItemOfAnotherMenu_IsFound_ByWhatOnlyItsKindHas(string kind, string text)
    {
        // Act & Assert
        SearchQuery.Parse(text)!.Matches(Others[kind]).Should().BeTrue();
        SearchQuery.Parse($"{text} zip")!.Matches(Others[kind]).Should().BeFalse();
    }

    [Fact]
    public void CommandForSomeExtensions_IsFoundByEachOfThem()
    {
        // Arrange
        var limited = OwnCommand.Of([Verb with { Place = MenuPlace.AllFiles, Condition = "System.FileExtension:=\".log\" OR System.FileExtension:=\".md\"" }]);

        // Act & Assert
        SearchQuery.Parse("bash .md")!.Matches(limited).Should().BeTrue();
        SearchQuery.Parse("bash .txt")!.Matches(limited).Should().BeFalse();
    }

    [Theory]
    [InlineData("7zip", "7-Zip")]
    [InlineData("7-zip", "7zip.dll")]
    [InlineData("sendto", "Send to")]
    [InlineData("vscode", "Open with VS Code")]
    [InlineData("programfiles", @"C:\Program Files\Tool")]
    [InlineData("shareex", "FileShare-Ex")]
    [InlineData("комп'ютер", "Цей комп’ютер")]
    [InlineData("компʼютер", "Цей комп’ютер")]
    [InlineData("09A4786011B0", "{09A47860-11B0-4DA5-AFA5-26D86198A780}")]
    [InlineData("c++", "C++ Builder")]
    [InlineData("notepad++", "Edit with Notepad++")]
    [InlineData("-Zip", "7-Zip")]
    public void SignsAndSpaces_MakeNoDifferenceInsideOfAWord(string typed, string text) => SearchQuery.Parse(typed)!.Matches(text).Should().BeTrue();

    [Theory]
    [InlineData("c++", "Copy")]
    [InlineData("notepad++", "Edit in Notepad")]
    [InlineData(".txt", "txtfile")]
    [InlineData("nw", "Open with")]
    [InlineData("7zip", "7-Zap")]
    [InlineData("7zipper", "7-Zip")]
    [InlineData("---", "7-Zip")]
    public void SignAtTheEndOfAWord_AndTheEndsOfWords_AreMeantAsTheyAre(string typed, string text) => SearchQuery.Parse(typed)!.Matches(text).Should().BeFalse();

    [Theory]
    [InlineData("zip")]
    [InlineData("git zip")]
    public void ItemWithoutOneOfTheWords_IsNotFound(string text) => SearchQuery.Parse(text)!.Matches(Verb).Should().BeFalse();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void NothingToLookFor_IsNoQuery(string? text) => SearchQuery.Parse(text).Should().BeNull();
}
