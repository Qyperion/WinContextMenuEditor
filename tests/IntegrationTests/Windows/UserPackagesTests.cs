using AwesomeAssertions;

using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public sealed class UserPackagesTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("WinContextMenuEditor.Tests.").FullName;

    private InstalledPackage Package => new() { FullName = "Tool_1", FamilyName = "Tool", DisplayName = "Tool", InstallPath = _folder };

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(false, "icon.targetsize-48_altform-unplated.png", "icon.targetsize-48.png", "icon.targetsize-48_altform-lightunplated.png", "icon.targetsize-16_altform-unplated.png")]
    [InlineData(true, "icon.targetsize-48_altform-lightunplated.png", "icon.targetsize-48.png", "icon.targetsize-48_altform-unplated.png")]
    [InlineData(true, "icon.targetsize-48_altform-unplated.png", "icon.targetsize-48.png", "icon.scale-400.png")]
    [InlineData(false, "icon.scale-100.png", "icon.scale-400.png", "icon.contrast-black_targetsize-48.png")]
    [InlineData(false, "icon.png", "iconic.targetsize-48.png")]
    public void Picture_IsTheVariantClosestToAnIconOfAList(bool isOnLight, string expected, params string[] others)
    {
        // Arrange
        foreach (var name in others.Append(expected))
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "assets")).FullName, name), "");

        // Act
        var picture = new UserPackages().FindPicture(Package, @"assets\icon.png", isOnLight);

        // Assert
        picture.Should().Be(Path.Combine(_folder, "assets", expected));
    }

    /// <summary>A name may come from a file that somebody else has written, and a server that is asked learns who asks.</summary>
    [Fact]
    public void PictureOutsideOfThePackage_IsNotLookedFor()
    {
        // Arrange
        var package = Directory.CreateDirectory(Path.Combine(_folder, "Tool")).FullName;
        File.WriteAllText(Path.Combine(_folder, "icon.png"), "");
        var packages = new UserPackages();

        // Act
        var found = new[] { @"..\icon.png", Path.Combine(_folder, "icon.png"), @"\\localhost\no-such-share\icon.png" }.Select(name => packages.FindPicture(Package with { InstallPath = package }, name, isOnLight: false));

        // Assert
        found.Should().OnlyContain(picture => picture == null);
    }

    [Theory]
    [InlineData("icon.png")]
    [InlineData(@"no such folder\icon.png")]
    public void MissingPicture_IsNull(string name) => new UserPackages().FindPicture(Package, name, isOnLight: false).Should().BeNull();

    [Theory]
    [InlineData("")]
    [InlineData("no such folder")]
    public void ManifestThatIsGone_IsNull(string folder)
    {
        // Act
        using var manifest = new UserPackages().OpenManifest(Package with { InstallPath = Path.Combine(_folder, folder) });

        // Assert
        manifest.Should().BeNull();
    }

    [Fact]
    public void ManifestThatIsOnlyOutOfReach_IsAnError()
    {
        // Arrange
        var free = Enumerable.Range('D', 'Z' - 'D' + 1).Select(letter => (char)letter).Except(DriveInfo.GetDrives().Select(drive => drive.Name[0])).Last();

        foreach (var folder in new[] { $@"{free}:\WindowsApps\Tool", null })
        {
            // Act
            var open = () => new UserPackages().OpenManifest(Package with { InstallPath = folder });

            // Assert
            open.Should().Throw<IOException>(folder);
        }
    }
}
