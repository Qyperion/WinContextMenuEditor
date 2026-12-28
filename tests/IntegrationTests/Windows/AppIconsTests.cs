using AwesomeAssertions;

using Microsoft.Win32;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public sealed class AppIconsTests : IDisposable
{
    private static readonly string Logo = Path.Combine(AppContext.BaseDirectory, "ModernMenu", "Logo.png");

    private readonly TemporaryFolder _folder = new();

    private string Folder => _folder.PathOf(@"app\icons");

    private AppIcons Icons => new(Folder);

    public void Dispose() => _folder.Dispose();

    /// <summary>Of a picture, of the name an app of the Store starts by, and of a file that is gone Windows shows no more than of any other file.</summary>
    [Fact]
    public void KeptIcon_IsShownByTheClassicMenu_WhereNothingElseOfTheAppIs()
    {
        // Arrange
        using var registry = new TemporaryRegistry();
        var kept = Icons.Keep(new AppPicture("Tool_abc!App", new ImageIcon(Logo)))!;
        var gone = _folder.PathOf(@"app\icons\Gone.ico");
        var icons = new Dictionary<string, string>(StringComparer.Ordinal) { ["Kept"] = kept.File, ["Picture"] = Logo, ["Link"] = @"shell:AppsFolder\Tool_abc!App", ["Gone"] = gone };
        foreach (var (name, icon) in icons)
        {
            var key = new RegistryLocation(Hive.CurrentUser, $@"{RegistryLocation.Classes}\*\shell\{name}");
            registry.Write(key, ("", name, RegistryValueKind.String), ("Icon", icon, RegistryValueKind.String));
            registry.Write(key.Child("command"), ("", "notepad.exe", RegistryValueKind.String));
        }

        // Act
        var pictures = ClassicMenu.PicturesOf(registry, Logo, MenuPlace.AllFiles);

        // Assert
        var page = pictures["Gone"]!;
        pictures["Picture"]!.Bgra.Should().Equal(page.Bgra);
        pictures["Link"]!.Bgra.Should().Equal(page.Bgra);
        var own = new ModuleIcons().Load(new ModuleIcon(kept.File, 0), page.Width)!;
        Distance(pictures["Kept"]!, own).Should().BeLessThan(2, "Windows only makes it smaller in another way");
        Distance(page, own).Should().BeGreaterThan(20);
        new[] { kept.File, $"{kept.File},0", gone, $"{gone},0", $"{Logo}x" }.Select(Icons.IsMissing).Should().Equal([false, false, true, true, false], "the icon dialog of Windows writes a number behind the file");

        static double Distance(IconPixels one, IconPixels other) => one.Bgra.Zip(other.Bgra, (a, b) => Math.Abs(a - b)).Average();
    }

    [Fact]
    public void PictureForADarkBackground_IsKeptBesideTheOther_OnlyWhereItIsAnother()
    {
        // Arrange
        var (same, other) = (_folder.PathOf("same.png"), _folder.PathOf("other.png"));
        File.Copy(Logo, same);
        File.WriteAllBytes(other, [.. File.ReadAllBytes(Logo), 0]);

        // Act
        var one = Icons.Keep(new AppPicture("One", new ImageIcon(Logo, same)));
        var two = Icons.Keep(new AppPicture("Two", new ImageIcon(other, Logo)));

        // Assert
        one.Should().Be(new KeptIcon(Path.Combine(Folder, "One.ico"), ""));
        two.Should().Be(new KeptIcon(Path.Combine(Folder, "Two.ico"), Path.Combine(Folder, "Two-dark.ico")));
        File.ReadAllBytes(two!.File).Should().Equal(File.ReadAllBytes(one!.File)).And.NotEqual(File.ReadAllBytes(two.OnDark));
    }

    [Theory]
    [InlineData(null)] // the app was updated meanwhile
    [InlineData("a picture of another kind, such as a photo")]
    public void WhatIsNoSuchPicture_GivesNoIcon(string? content)
    {
        // Arrange
        var file = _folder.PathOf("picture.jpg");
        if (content is not null)
            File.WriteAllText(file, content);

        // Act & Assert
        Icons.Keep(new AppPicture("Tool", new ImageIcon(file))).Should().BeNull();
        Directory.Exists(Folder).Should().BeFalse();
    }

    [Fact]
    public void Icons_GoWithTheirFolder_ButNotWithTheRestOfTheApp()
    {
        // Arrange
        Icons.Keep(new AppPicture("Tool", new ImageIcon(Logo)));
        File.WriteAllText(_folder.PathOf(@"app\settings.json"), "{}");

        // Act
        Icons.Clear();
        Icons.Clear();

        // Assert
        Directory.GetFileSystemEntries(_folder.PathOf("app")).Should().Equal(_folder.PathOf(@"app\settings.json"));
    }

    /// <summary>Which apps there are is not the same on two computers, but their pictures are of this kind.</summary>
    [Fact]
    public void AppsOfTheStore_HavePicturesThatIconsCanBeMadeOf()
    {
        // Act
        var pictures = new StoreApps(new InstalledApps(), new UserPackages(), new WindowsFiles()).OfCurrentUser().Select(app => app.Picture).OfType<AppPicture>().ToList();

        // Assert
        pictures.Where(picture => Path.GetExtension(picture.Image.File) == ".png").Should().AllSatisfy(picture => Icons.Keep(picture).Should().NotBeNull(picture.ToString()));
    }
}
