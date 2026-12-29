using AwesomeAssertions;

using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>What is found of the package beside the app. Nothing is registered.</summary>
public sealed class MenuPackageTests : IDisposable
{
    private static readonly string Manifest = $"""
        <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
          <Identity Name="WinContextMenuEditor" Publisher="CN=Somebody, O=&quot;A, B&quot;" Version="1.2.3.0" ProcessorArchitecture="{RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant()}" />
        </Package>
        """;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"WinContextMenuEditor.Tests.{Guid.NewGuid():N}");

    public MenuPackageTests() => Directory.CreateDirectory(_folder);

    private MenuPackage Package => new(_folder, Path.Combine(_folder, "target"));

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("WinContextMenuEditor.msix", true)]
    [InlineData(OwnPackage.Library, false)]
    public void PackageBesideTheApp_IsTakenByItsManifest(string file, bool isSigned)
    {
        // Arrange
        Write(file, "");
        Write("AppxManifest.xml", Manifest);

        // Act
        var included = Package.Included;

        // Assert
        included.Should().Be(new IncludedPackage(new Version(1, 2, 3, 0), "CN=Somebody, O=\"A, B\"", isSigned));
    }

    [Theory]
    [InlineData("x64", Architecture.X64)]
    [InlineData("arm64", Architecture.Arm64)]
    public void PackageForAnotherProcessor_IsKnownByItsManifest(string processor, Architecture ofWindows)
    {
        // Arrange
        Write(OwnPackage.Library, "");
        Write("AppxManifest.xml", $"""<Package><Identity Name="WinContextMenuEditor" Publisher="CN=Somebody" Version="1.2.3.0" ProcessorArchitecture="{processor}" /></Package>""");

        // Act
        var included = Package.Included;

        // Assert
        included!.IsForOtherProcessor.Should().Be(RuntimeInformation.OSArchitecture != ofWindows);
    }

    [Fact]
    public void FamilyName_IsThatOfThePackageWindowsHas()
    {
        // Act
        var family = Package.FamilyName;

        // Assert
        family.Should().Be(new UserPackages().OfCurrentUser().FirstOrDefault(package => OwnPackage.IsFamily(package.FamilyName))?.FamilyName);
    }

    /// <summary>It is needed before Windows has the package, and it is Windows that makes it.</summary>
    [Theory]
    [InlineData("CN=WinContextMenuEditor", "WinContextMenuEditor_zbf2e7rmd6mea")]
    [InlineData("CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US", "WinContextMenuEditor_8wekyb3d8bbwe")]
    [InlineData("", null)]
    public void FamilyNameOfWhatTheAppBrings_IsKnownBeforeItIsRegistered(string publisher, string? expected)
    {
        // Arrange
        Write(OwnPackage.Library, "");
        Write("AppxManifest.xml", $"""<Package><Identity Name="WinContextMenuEditor" Publisher="{publisher}" Version="1.2.3.0" /></Package>""");

        // Act
        var family = Package.IncludedFamilyName;

        // Assert
        family.Should().Be(expected);
    }

    [Fact]
    public void ManifestForWindows_IsThatOfTheApp_UnderAnotherVersion()
    {
        // Arrange
        Write("AppxManifest.xml", Manifest);
        var target = Path.Combine(_folder, "other.xml");
        File.WriteAllText(target, "what was there before, and longer than what comes".PadRight(2000));

        // Act
        MenuPackage.WriteManifest(Path.Combine(_folder, "AppxManifest.xml"), target, new Version(1, 2, 3, 4));

        // Assert
        var text = File.ReadAllText(target);
        text[text.IndexOf("<Package", StringComparison.Ordinal)..].TrimEnd().Should().Be(Manifest.Replace("1.2.3.0", "1.2.3.4", StringComparison.Ordinal).Trim());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("<Package><Identity Version='1.0.0.0' /></Package>")]
    [InlineData("<Package><Identity Publisher='CN=x' Version='new' /></Package>")]
    public void WithoutAManifest_ThereIsNone(string? manifest)
    {
        // Arrange
        Write(OwnPackage.Library, "");
        if (manifest is not null)
            Write("AppxManifest.xml", manifest);

        // Act
        var included = Package.Included;

        // Assert
        included.Should().BeNull();
    }

    [Fact]
    public void ManifestAlone_IsNoPackage()
    {
        // Arrange
        Write("AppxManifest.xml", Manifest);

        // Act
        var package = Package;

        // Assert
        package.Included.Should().BeNull();
        package.IncludedFamilyName.Should().BeNull();
        package.Read().Should().BeOneOf(MenuPackageState.NotIncluded, MenuPackageState.Registered);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FilesOfOtherVersions_AreLeftAlone_WithMoreRightsThanTheUserHas(bool isRaised)
    {
        // Arrange
        var target = Path.Combine(_folder, "target");
        Directory.CreateDirectory(Path.Combine(target, "older"));

        // Act
        new MenuPackage(_folder, target, isRaised).Clean(except: null);

        // Assert
        Directory.Exists(Path.Combine(target, "older")).Should().Be(isRaised, "the folder may be a link that another program made");
    }

    private void Write(string file, string text) => File.WriteAllText(Path.Combine(_folder, file), text);
}
