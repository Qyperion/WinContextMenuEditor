using AwesomeAssertions;

using WinContextMenuEditor.Application.Clicked;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Clicked;

public class ClickedThingsTests
{


    private readonly FakeSystem _system = new();

    [Theory]
    [InlineData(@"C:\a.txt", FileAttributes.Archive, ClickedKind.File, ".txt")]
    [InlineData(@"C:\a", FileAttributes.Archive, ClickedKind.File, "Unknown")]
    [InlineData(@"C:\a.b c", FileAttributes.Archive, ClickedKind.File, "Unknown")]
    [InlineData(@"C:\a.", FileAttributes.Archive, ClickedKind.File, "Unknown")]
    [InlineData(@"C:\folder.txt", FileAttributes.Directory, ClickedKind.Folder, null)]
    [InlineData(@"C:\", FileAttributes.Directory | FileAttributes.Hidden | FileAttributes.System, ClickedKind.Drive, null)]
    [InlineData(@"\\server\share", FileAttributes.Directory, ClickedKind.Folder, null)]
    [InlineData(@"C:\Libraries\Documents.library-ms", FileAttributes.Archive, ClickedKind.Library, null)]
    public void Thing_IsToldByTheDisk(string path, FileAttributes attributes, ClickedKind kind, string? type)
    {
        // Arrange
        _system.WithOnDisk(path, attributes);

        // Act
        var thing = Things.Look(path)!;

        // Assert
        (thing.Kind, thing.Type?.Key, thing.IsGuessed).Should().Be((kind, type, false));
    }

    [Theory]
    [InlineData(@"\\server\share\a.txt", null, ClickedKind.File, ".txt")]
    [InlineData(@"\\server\share\a", null, ClickedKind.Folder, null)]
    [InlineData(@"\\server\share\a", false, ClickedKind.File, "Unknown")]
    [InlineData(@"\\server\share\a.txt", true, ClickedKind.Folder, null)]
    [InlineData(@"\\server\share.old", null, ClickedKind.Folder, null)]
    [InlineData(@"Z:\", null, ClickedKind.Drive, null)]
    public void Thing_NobodyAnswersFor_IsToldByItsName(string path, bool? isFolder, ClickedKind kind, string? type)
    {
        // Act
        var thing = ClickedThings.ByName(path, isFolder);

        // Assert
        (thing.Kind, thing.Type?.Key, thing.IsGuessed).Should().Be((kind, type, true));
    }

    [Theory]
    [InlineData("Pictures", "Directory.Image")]
    [InlineData("musicalbum", "Directory.Audio")]
    [InlineData("Generic", null)]
    public void Folder_IsOfTheKindItsSettingsName(string type, string? expected)
    {
        // Arrange
        _system.WithOnDisk(@"C:\folder", FileAttributes.Directory).WithOnDisk(@"C:\folder\desktop.ini", FileAttributes.Hidden, $"[ViewState]\r\nMode=\r\nFolderType={type}\r\n");

        // Act & Assert
        Things.Look(@"C:\folder")!.Type?.Key.Should().Be(expected);
    }

    [Fact]
    public void Shortcut_BringsWhatItLeadsTo_AlsoWhenThatIsGone_ButNoFurther()
    {
        // Arrange
        _system.WithOnDisk(@"C:\folder.dir", FileAttributes.Directory)
            .WithOnDisk(@"C:\a.lnk", text: FakeShortcuts.Text(@"C:\folder.dir"))
            .WithOnDisk(@"C:\b.lnk", text: FakeShortcuts.Text(@"C:\gone.txt"))
            .WithOnDisk(@"C:\c.lnk", text: FakeShortcuts.Text(@"C:\a.lnk"))
            .WithOnDisk(@"C:\app.lnk", text: FakeShortcuts.Text("Some.App!Id"))
            .WithOnDisk(@"C:\broken.lnk", text: "no shortcut");

        // Act
        var (folder, gone, shortcut) = (Things.Look(@"C:\a.lnk")!.LeadsTo!, Things.Look(@"C:\b.lnk")!.LeadsTo!, Things.Look(@"C:\c.lnk")!.LeadsTo!);

        // Assert
        (folder.Kind, folder.IsGuessed).Should().Be((ClickedKind.Folder, false));
        (gone.Type!.Key, gone.IsGuessed).Should().Be((".txt", true));
        (shortcut.Type!.Key, shortcut.LeadsTo).Should().Be((".lnk", null));
        Things.Look(@"C:\app.lnk")!.LeadsTo.Should().BeNull("an app of the Store is no file");
        Things.Look(@"C:\broken.lnk")!.LeadsTo.Should().BeNull();
        Things.Look(@"C:\nothing.lnk").Should().BeNull();
    }

    private ClickedThings Things => new(_system, _system.Shortcuts);
}
