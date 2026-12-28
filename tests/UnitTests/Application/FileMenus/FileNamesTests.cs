using AwesomeAssertions;

using System.Text;

using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Application.SystemAccess;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.FileMenus;

public class FileNamesTests
{
    private const FileAttributes OfNames = FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive;
    private const string OfWindows = "\r\n[LocalizedFileNames]\r\n1 - Run.lnk=@shell32.dll,-12710\r\n2 - Search.lnk=@shell32.dll,-30517\r\n[Other]\r\nA=1\r\n";

    [Fact]
    public void Names_AreReadAndChanged_AndTheRestStaysToTheByte()
    {
        // Arrange
        var content = new FileContent(Encoding.ASCII.GetBytes(OfWindows), OfNames);
        var names = FileNames.Read(content);

        // Act & Assert
        names.ToContent().Should().Be(content);
        names.Of("1 - RUN.lnk").Should().Be("@shell32.dll,-12710");
        names.Of("A").Should().BeNull("it is of another section");

        names.Set("1 - Run.lnk", "Start");
        names.Set("2 - Search.lnk", name: null);
        names.Set("3 - New.lnk", "New");
        names.Set("4 - Gone.lnk", name: null);
        Encoding.ASCII.GetString(names.ToContent().Bytes).Should().Be("\r\n[LocalizedFileNames]\r\n3 - New.lnk=New\r\n1 - Run.lnk=Start\r\n[Other]\r\nA=1\r\n");
    }

    [Fact]
    public void LettersTheCodePageHasNot_AreWrittenInUnicode()
    {
        // Arrange
        var names = FileNames.Read(new FileContent(Encoding.ASCII.GetBytes(OfWindows), OfNames));

        // Act
        names.Set("3 - 世界.lnk", "Привіт, 世界");
        var content = names.ToContent();

        // Assert
        content.Bytes.Should().StartWith([0xFF, 0xFE]);
        content.Attributes.Should().Be(OfNames);
        FileNames.Read(content).Of("3 - 世界.lnk").Should().Be("Привіт, 世界");
        FileNames.Read(content).ToContent().Should().Be(content);
    }

    [Fact]
    public void FileThatIsNotThere_IsMadeAsWindowsMakesIt()
    {
        // Arrange
        var names = FileNames.Read(content: null);

        // Act
        names.Set("Tool.lnk", "Tool");

        // Assert
        names.ToContent().Attributes.Should().Be(OfNames);
        Encoding.Unicode.GetString(names.ToContent().Bytes).Should().Be("\uFEFF[LocalizedFileNames]\r\nTool.lnk=Tool\r\n");
    }
}
