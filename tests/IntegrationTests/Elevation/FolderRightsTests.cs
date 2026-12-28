using AwesomeAssertions;

using WinContextMenuEditor.Infrastructure.Windows.Elevation;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Elevation;

public sealed class FolderRightsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"WinContextMenuEditor.Tests.{Guid.NewGuid():N}");

    public FolderRightsTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "helper.exe"), "");
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(Environment.SpecialFolder.System, "cmd.exe")]
    [InlineData(Environment.SpecialFolder.ProgramFiles, @"Common Files\System\wab32.dll")]
    public void FolderOfAnAdministrator_KeepsOthersOut(Environment.SpecialFolder folder, string file)
    {
        // Act
        var isSafe = FolderRights.KeepOthersOut(Environment.GetFolderPath(folder), File.Exists(Path.Combine(Environment.GetFolderPath(folder), file)) ? [file] : []);

        // Assert
        isSafe.Should().BeTrue();
    }

    [Fact]
    public void FolderOfTheUser_DoesNot()
    {
        // Act
        var isSafe = FolderRights.KeepOthersOut(_folder, "helper.exe");

        // Assert
        isSafe.Should().BeFalse();
    }

    [Fact]
    public void FileThatIsGone_IsNotSafe()
    {
        // Act
        var isSafe = FolderRights.KeepOthersOut(Environment.SystemDirectory, "WinContextMenuEditor.Tests.gone.exe");

        // Assert
        isSafe.Should().BeFalse();
    }
}
