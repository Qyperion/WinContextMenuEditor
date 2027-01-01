using AwesomeAssertions;

using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Application.SystemAccess;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.ModernMenu;

public class PackageVersionsTests
{
    private const string Owner = "CN=Owner, C=UA";

    private static readonly IncludedPackage Loose = new(new Version(1, 2, 0, 0), "CN=WinContextMenuEditor", IsSigned: false);
    private static readonly IncludedPackage Signed = new(new Version(1, 2, 0, 0), Owner, IsSigned: true);

    private static readonly InstalledMenuPackage SameLoose = new(new Version(1, 2, 0, 0), Loose.Publisher, IsSigned: false, HasLibrary: true, HasSameLibrary: true);
    private static readonly InstalledMenuPackage SameSigned = new(new Version(1, 2, 0, 0), Owner, IsSigned: true, HasLibrary: true, HasSameLibrary: false);

    [Theory]
    [InlineData(true, MenuPackageState.NotRegistered)]
    [InlineData(false, MenuPackageState.NeedsDeveloperMode)]
    public void WithoutASignature_DeveloperModeDecides(bool isDeveloperModeOn, MenuPackageState expected) =>
        PackageVersions.Compare(Loose, installed: null, isDeveloperModeOn).Should().Be(expected);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WithASignature_DeveloperModeIsNoMatter(bool isDeveloperModeOn)
    {
        PackageVersions.Compare(Signed, installed: null, isDeveloperModeOn).Should().Be(MenuPackageState.NotRegistered);
        PackageVersions.Compare(Signed, SameSigned, isDeveloperModeOn).Should().Be(MenuPackageState.Registered);
        PackageVersions.Compare(Signed, SameSigned with { Version = new Version(1, 1, 0, 0) }, isDeveloperModeOn).Should().Be(MenuPackageState.Outdated);
    }

    [Fact]
    public void SignedPackage_TakesThePlaceOfALooseOne_AndOfOneFromAnotherPublisher()
    {
        PackageVersions.Compare(Signed, SameLoose, isDeveloperModeOn: true).Should().Be(MenuPackageState.Outdated);
        PackageVersions.Compare(Signed, SameSigned with { Publisher = "CN=Before" }, isDeveloperModeOn: false).Should().Be(MenuPackageState.Outdated);
    }

    [Fact]
    public void LooseFiles_AreCompared_SinceTwoBuildsMayShareAVersion()
    {
        PackageVersions.Compare(Loose, SameLoose, isDeveloperModeOn: true).Should().Be(MenuPackageState.Registered);
        PackageVersions.Compare(Loose, SameLoose with { HasSameLibrary = false }, isDeveloperModeOn: true).Should().Be(MenuPackageState.Outdated);
        PackageVersions.Compare(Loose, SameLoose with { HasSameLibrary = false }, isDeveloperModeOn: false).Should().Be(MenuPackageState.Behind, "the older one goes on to work, but nobody could renew it");
    }

    [Fact]
    public void SignedPackage_IsKept_WhenLooseFilesOfTheSameVersionComeAlong()
    {
        PackageVersions.Compare(Loose, SameSigned, isDeveloperModeOn: true).Should().Be(MenuPackageState.Registered);
        PackageVersions.Compare(Loose, SameSigned with { Version = new Version(1, 1, 0, 0) }, isDeveloperModeOn: true).Should().Be(MenuPackageState.Outdated);
    }

    [Fact]
    public void NewerPackage_IsLeftAlone()
    {
        PackageVersions.Compare(Loose, SameLoose with { Version = new Version(1, 3, 0, 0), HasSameLibrary = false }, isDeveloperModeOn: true).Should().Be(MenuPackageState.Registered);
        PackageVersions.Compare(Signed, SameLoose with { Version = new Version(1, 3, 0, 0) }, isDeveloperModeOn: true).Should().Be(MenuPackageState.Registered);
    }

    /// <summary>Windows takes the files of another build only under a version it has not.</summary>
    [Theory]
    [InlineData("", "1.2.0.0")]
    [InlineData("1.2.0.0", "1.2.0.1")]
    [InlineData("1.2.0.41", "1.2.0.42")]
    [InlineData("1.2.0.65535", "1.2.0.0")]
    [InlineData("1.1.0.7", "1.2.0.0")]
    [InlineData("1.3.0.7", "1.2.0.0")]
    [InlineData("1.2.0.3 1.2.0.0 1.1.0.9", "1.2.0.4")]
    public void NextVersion_IsOneThatWindowsHasNot(string registered, string expected) =>
        PackageVersions.Next(Loose.Version, registered.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Version.Parse)).Should().Be(Version.Parse(expected));

    [Fact]
    public void NextVersion_IsStillThatOfTheSameApp()
    {
        PackageVersions.Compare(Loose, SameLoose with { Version = new Version(1, 2, 0, 9) }, isDeveloperModeOn: true).Should().Be(MenuPackageState.Registered);
        PackageVersions.Compare(Loose, SameLoose with { Version = new Version(1, 2, 0, 9), HasSameLibrary = false }, isDeveloperModeOn: true).Should().Be(MenuPackageState.Outdated);
        PackageVersions.Compare(Signed, SameLoose with { Version = new Version(1, 2, 0, 9) }, isDeveloperModeOn: true).Should().Be(MenuPackageState.Outdated);
    }

    [Theory]
    [InlineData(true, MenuPackageState.Stale)]
    [InlineData(false, MenuPackageState.NeedsDeveloperMode)]
    public void PackageWithoutItsFiles_ShowsNothing(bool isDeveloperModeOn, MenuPackageState ofLoose)
    {
        PackageVersions.Compare(Loose, SameLoose with { HasLibrary = false, HasSameLibrary = false }, isDeveloperModeOn).Should().Be(ofLoose);
        PackageVersions.Compare(Signed, SameSigned with { HasLibrary = false }, isDeveloperModeOn).Should().Be(MenuPackageState.Stale);
    }

    /// <summary>Windows takes the package of an edition it only emulates, and shows nothing of it: no error tells.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EditionForAnotherProcessor_LeavesTheRightOneAlone_AndBringsNothing(bool isDeveloperModeOn)
    {
        var other = Loose with { IsForOtherProcessor = true };
        PackageVersions.Compare(other, installed: null, isDeveloperModeOn).Should().Be(MenuPackageState.ForOtherProcessor);
        PackageVersions.Compare(other, SameLoose with { HasLibrary = false, HasSameLibrary = false }, isDeveloperModeOn).Should().Be(MenuPackageState.ForOtherProcessor);
        PackageVersions.Compare(other, SameLoose with { Version = new Version(1, 1, 0, 0), HasSameLibrary = false }, isDeveloperModeOn).Should().Be(MenuPackageState.Registered);
    }

    [Fact]
    public void AppWithoutAPackage_LeavesTheOneThatIsThere()
    {
        PackageVersions.Compare(included: null, installed: null, isDeveloperModeOn: true).Should().Be(MenuPackageState.NotIncluded);
        PackageVersions.Compare(included: null, SameLoose, isDeveloperModeOn: true).Should().Be(MenuPackageState.Registered);
    }
}
