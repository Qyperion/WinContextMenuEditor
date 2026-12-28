using AwesomeAssertions;

using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Names;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public sealed partial class NamesOfWindowsTests : IDisposable
{
    private readonly TemporaryRegistry _registry = new();

    public static TheoryData<string> WithTextOfWindows => [.. KnownNames.All.Where(known => known.TextsOfWindows.Count > 0).Select(known => known.Id)];

    public void Dispose() => _registry.Dispose();

    /// <summary>A number that means something else in another Windows would give the item a name that is no name of it: these are all short, and none is a sentence.</summary>
    [Theory]
    [MemberData(nameof(WithTextOfWindows))]
    public void TextOfWindows_IsThere(string id)
    {
        // Arrange
        Assert.SkipUnless(id is not "Actions" || Directory.Exists(Environment.ExpandEnvironmentVariables(@"%SystemRoot%\SystemApps\MicrosoftWindows.Client.FileExp_cw5n1h2txyewy")), "This Windows has no such package.");

        // Act
        var name = new ItemNames(new TextResources(), _ => null).Of(id);

        // Assert
        name.Should().NotBeNullOrWhiteSpace().And.NotContainAny("&", "%", "@", ".dll", "\n");
        name!.Length.Should().BeLessThan(50);
    }

    /// <summary>The names of files that packages add to "New" are among their resources, as their own names are: those Windows tells itself.</summary>
    [Fact]
    public void NameAmongTheResourcesOfAPackage_IsRead()
    {
        // Arrange
        var packages = new PackagesWithTheirNamesInNew();

        // Act
        var items = Menus.ReaderOf(_registry, packages).Read().Items.OfType<PackagedNewFile>().ToList();

        // Assert
        var named = items.Where(item => item.Name != item.Extension).ToList();
        named.Should().AllSatisfy(item => item.Name.Should().Be(item.Package.DisplayName));
        named.Should().HaveCountGreaterThan(items.Count / 2, "only a few parts of Windows have their resources under another name than their own");
    }

    /// <summary>Explorer tells the type of a file by the one, and the settings of Windows tell by the other what opens it.</summary>
    [Fact]
    public void ClassesOfThisComputer_AreCalledWhatWindowsCallsThem()
    {
        // Arrange
        const int nameOfType = 3, nameOfProgram = 4; // ASSOCSTR_FRIENDLYDOCNAME, ASSOCSTR_FRIENDLYAPPNAME
        var (reader, types) = (Menus.ReaderOf(new WindowsRegistry()), new FileTypes());
        var catalog = reader.Read();

        // Act
        var named = catalog.Extensions.Where(extension => types.ClassOf(extension) is not null).DistinctBy(types.ClassOf)
            .Select(extension => (Extension: extension, Place: reader.With(catalog, new CatalogScope(new FileType(extension))).Type!.Keys[0].Place)).Where(found => FileType.Of(found.Place) is null).ToList();

        // Assert
        named.Should().Contain(found => found.Place.ClassKey == "batfile" && found.Place.Name != null);
        named.Where(found => found.Place.Name is not null).Should().AllSatisfy(found => found.Place.Name.Should().BeOneOf([.. new[] { nameOfType, nameOfProgram }.Select(name => Asked(name, found.Extension)).OfType<string>()], "of {0}", found));

        static string? Asked(int name, string extension)
        {
            var (text, length) = (new char[1024], 1024u);
            return AssocQueryStringW(0, name, extension, extra: 0, text, ref length) == 0 ? new string(text, 0, (int)length - 1) : null;
        }
    }

    [Fact]
    public void Extension_IsReadByTheWordOfTheMenu_AndByWhatItIsRegisteredBy()
    {
        // Arrange
        var classes = new RegistryLocation(Hive.CurrentUser, RegistryLocation.Classes);
        _registry.Write(classes.Child(@"*\shellex\ContextMenuHandlers\ModernSharing"), ("", "{e2bf9676-5f8f-435c-97eb-11607a5bedf7}", Microsoft.Win32.RegistryValueKind.String));

        // Act
        var item = Menus.ReaderOf(_registry).Read().Items.Should().ContainSingle().Subject;

        // Assert
        (item.Name, item.RegisteredName, item.KnownAs).Should().Be((new TextResources().Load("@ntshrui.dll,-5168")!.Replace("&", "", StringComparison.Ordinal), "ModernSharing", "Share"));
    }

    [LibraryImport("shlwapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int AssocQueryStringW(uint flags, int part, string extension, nint extra, [Out] char[] text, ref uint length);

    /// <summary>The packages of this computer, each with a manifest that has nothing but an item of "New" by the name of the package.</summary>
    private sealed class PackagesWithTheirNamesInNew : IPackages
    {
        private readonly UserPackages _packages = new();

        public IReadOnlyList<InstalledPackage> OfCurrentUser() => [.. _packages.OfCurrentUser().Where(package => NameOf(package) is { } name && name.StartsWith("ms-resource:", StringComparison.Ordinal))];

        public Stream OpenManifest(InstalledPackage package) => new MemoryStream(Encoding.UTF8.GetBytes(new XElement("Package", new XElement("SupportedFileTypes",
            new XElement("FileType", new XAttribute("ShellNewFileName", "x"), new XAttribute("ShellNewDisplayName", NameOf(package)!), ".waa"))).ToString()));

        public string? FindPicture(InstalledPackage package, string name, bool isOnLight) => null;

        private string? NameOf(InstalledPackage package)
        {
            if (package.InstallPath is null)
                return null;

            using var manifest = _packages.OpenManifest(package);
            return manifest is null ? null : XElement.Load(manifest).Descendants().FirstOrDefault(element => element.Name.LocalName == "DisplayName" && element.Parent?.Name.LocalName == "Properties")?.Value;
        }
    }
}
