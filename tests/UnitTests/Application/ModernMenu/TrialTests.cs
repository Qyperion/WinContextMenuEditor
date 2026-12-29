using AwesomeAssertions;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Domain;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.ModernMenu;

public class TrialTests
{
    private static readonly CommandSettings Tool = new() { Name = "Tool", Line = new CommandLine(@"C:\tool.exe", "\"%V\" %Extension%") };

    public static TheoryData<string, string, string, LookSample?, bool> Subjects => new()
    {
        { "*", "", "*", LookSample.Text, false },
        { "", "", "*", LookSample.Text, false }, // an entry of a submenu in the modern menu
        { "*", ".JPG, .png", "*", new LookSample(LookSampleKind.File, ".jpg"), false },
        { "*", ".exe", "*", new LookSample(LookSampleKind.Program), false },
        { @"SystemFileAssociations\image", "", @"SystemFileAssociations\image", new LookSample(LookSampleKind.File, ".png"), false },
        { @"Directory\Background", "", @"Directory\Background", new LookSample(LookSampleKind.Folder), true },
        { "DesktopBackground", "", "DesktopBackground", new LookSample(LookSampleKind.Folder), true },
        { "Drive", "", "Drive", null, true },
        { "Drive|Directory", "", "Directory", new LookSample(LookSampleKind.Folder), true }, // what can be made comes first
    };

    [Theory]
    [MemberData(nameof(Subjects))]
    public void Command_IsTriedOnSomethingItIsFor(string places, string extensions, string place, LookSample? sample, bool takesFolder)
    {
        // Act
        var subject = TrialSubject.Of(PlacesOf(places), extensions.Length > 0 ? new FileFilter(FileFilterKind.Extensions, extensions) : FileFilter.None);

        // Assert
        subject.Should().Be(new TrialSubject(new MenuPlace(place), sample, takesFolder));
    }

    [Fact]
    public void CommandForNothingThatCouldBeChosen_IsNotTried() => TrialSubject.Of([MenuPlace.RecycleBin, MenuPlace.ThisPC], FileFilter.None).Should().BeNull();

    [Theory]
    [InlineData(CommandMenus.Modern, SelectionLimit.Fifteen, "\"C:\\a b.txt\" .txt|\"C:\\c.txt\" .txt")]
    [InlineData(CommandMenus.Modern, SelectionLimit.Together, "\"C:\\a b.txt\" \"C:\\c.txt\" .txt")]
    [InlineData(CommandMenus.Both, SelectionLimit.Together, "\"C:\\a b.txt\" \"C:\\c.txt\" .txt")]
    [InlineData(CommandMenus.Classic, SelectionLimit.Fifteen, "\"C:\\a b.txt\" .txt|\"C:\\c.txt\" .txt")]
    public void SeveralFiles_AreGivenAsTheMenuGivesThem(CommandMenus menus, SelectionLimit limit, string expected)
    {
        // Act
        var launches = Trial.Of(Tool with { SelectionLimit = limit }, MenuPlace.AllFiles, menus, [@"C:\a b.txt", @"C:\c.txt"]);

        // Assert
        launches.Select(launch => launch.Arguments).Should().Equal(expected.Split('|'));
        launches.Should().OnlyContain(launch => launch.Program == @"C:\tool.exe" && launch.Folder == @"C:\");
    }

    /// <summary>The classic menu knows nothing of a folder to start in.</summary>
    [Theory]
    [InlineData(CommandMenus.Modern, @"C:\Windows")]
    [InlineData(CommandMenus.Classic, @"D:\in")]
    public void FolderToStartIn_IsThatOfTheMenu(CommandMenus menus, string expected) =>
        Trial.Of(Tool with { Modern = new ModernSettings { WorkingFolder = @"C:\Windows" } }, MenuPlace.AllFiles, menus, [@"D:\in\a.txt"]).Single().Folder.Should().Be(expected);

    /// <summary>A command for the files of a type gets files, which have an extension, and one for a kind of folders gets folders.</summary>
    [Theory]
    [InlineData(@"SystemFileAssociations\.jpg", @"C:\a.jpg", ".jpg")]
    [InlineData(@"SystemFileAssociations\Directory.Image", @"C:\a.b", "")]
    public void ExtensionOfWhatIsTried_GoesByWhatItIs(string place, string path, string extension)
    {
        // Act
        var launch = Trial.Of(Tool with { Line = new CommandLine("tool.exe", "\"%Extension%\"") }, new MenuPlace(place), CommandMenus.Classic, [path]).Single();
        var preview = StartPreview.Of(Tool with { Line = new CommandLine("tool.exe", "\"%Extension%\"") }, [new MenuPlace(place)], CommandMenus.Classic)!;

        // Assert
        launch.Arguments.Should().Be($"\"{extension}\"");
        preview.Arguments.Should().Equal(extension);
    }

    private static List<MenuPlace> PlacesOf(string places) => [.. places.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(place => new MenuPlace(place))];
}
