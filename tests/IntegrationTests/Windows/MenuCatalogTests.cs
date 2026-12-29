using AwesomeAssertions;

using Microsoft.Win32;

using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public sealed class MenuCatalogTests : IDisposable
{
    private readonly TemporaryRegistry _registry = new();

    public void Dispose() => _registry.Dispose();

    [Fact]
    public void RegisteredItems_AreReadWithTheFilesAndTextsOfWindows()
    {
        // Arrange
        const string classId = "{ABCDEF01-2222-3333-4444-555555555555}";
        var classes = new RegistryLocation(Hive.LocalMachine, RegistryLocation.Classes);
        var verb = classes.Child(@"Directory\shell\cmd");
        var handler = classes.Child(@"Directory\shellex\-ContextMenuHandlers\Tool");
        var blocked = new RegistryLocation(Hive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked");

        _registry.Write(verb, ("", "@shell32.dll,-8506", RegistryValueKind.String), ("HideBasedOnVelocityId", 0x639bc8, RegistryValueKind.DWord));
        _registry.Write(verb.Child("command"), ("", "cmd.exe /k cd \"%V\"", RegistryValueKind.String));
        _registry.Write(handler, ("", classId, RegistryValueKind.String));
        _registry.Write(classes.Child($@"CLSID\{classId}"), ("", "Tool Menu", RegistryValueKind.String));
        _registry.Write(classes.Child($@"CLSID\{classId}\InprocServer32"), ("", @"%SystemRoot%\System32\shell32.dll", RegistryValueKind.ExpandString));
        _registry.Write(blocked, (classId, "", RegistryValueKind.String));

        // Act
        var items = ReaderOf(_registry).Read().Items.OfType<ClassicMenuItem>().ToList();

        // Assert
        items.Select(item => (item.Key, item.State, item.Owner.Name)).Should().Equal(
            (verb, MenuItemState.Disabled, "Windows"), (handler, MenuItemState.Disabled, "Windows"));
        items[0].Name.Should().NotStartWith("@").And.NotBe("cmd");
        items[1].DisableMarks.Should().Equal(
            new DisableMark(DisableMarkKind.MovedAside, handler, ValueName: null), new DisableMark(DisableMarkKind.Blocked, blocked, classId));
        items.Should().AllSatisfy(item => item.Problems.Should().BeEmpty());
    }

    [Theory]
    [InlineData(@"%CommonProgramFiles%\Microsoft Shared\DAO\dao360.dll")]
    [InlineData(@"%SystemRoot%\System32\msvbvm60.dll")]
    [InlineData("msvbvm60.dll")]
    public void LibraryThatWindowsHasFor32BitProgramsOnly_IsFound(string file)
    {
        // Arrange
        const string classId = "{ABCDEF01-2222-3333-4444-555555555555}";
        var classes = new RegistryLocation(Hive.LocalMachine, RegistryLocation.Classes);
        _registry.Write(classes.Child(@"*\shellex\ContextMenuHandlers\Tool"), ("", classId, RegistryValueKind.String));
        _registry.Write(classes.Child($@"WOW6432Node\CLSID\{classId}\InprocServer32"), ("", file, RegistryValueKind.ExpandString));

        // Act
        var item = Menus.ReaderOf(_registry).Read().Items.Single();

        // Assert
        new WindowsFiles().Find(file).Should().BeNull("Explorer finds none there");
        if (RuntimeInformation.OSArchitecture is Architecture.Arm64)
        {
            item.Problems.Should().BeEmpty("nobody has seen what the menu makes of it there");
            ((ShellExtension)item).Fit.Should().Be(LibraryFit.EmulatedX86);
        }
        else
        {
            item.Problems.Should().Equal(new ReadProblem(ReadProblemKind.ClassOnlyFor32Bit, classId));
        }
    }

    [Fact]
    public void TypeWithALongTextInPlaceOfItsClass_KeepsNoOtherItemFromBeingRead()
    {
        // Arrange
        var classes = new RegistryLocation(Hive.CurrentUser, RegistryLocation.Classes);
        _registry.Write(classes.Child(".waa"), ("", new string('x', 300), RegistryValueKind.String));
        _registry.Write(classes.Child(@".waa\ShellNew"), ("NullFile", "", RegistryValueKind.String));
        _registry.Write(classes.Child(@"*\shell\Tool\command"), ("", "cmd.exe", RegistryValueKind.String));

        // Act
        var catalog = Menus.ReaderOf(_registry).Read(new CatalogScope(HasAllTypes: true));

        // Assert
        catalog.Items.Should().ContainSingle().Which.Name.Should().Be("Tool");
    }

    [Fact]
    public void CatalogOfThisComputer_HasAnItemForEveryKey()
    {
        // Arrange
        var keys =
            from root in new[] { Registry.CurrentUser, Registry.LocalMachine }
            from place in MenuPlace.Common
            from folder in new[] { "shell", @"shellex\ContextMenuHandlers", @"shellex\-ContextMenuHandlers", @"shellex\DragDropHandlers", @"shellex\-DragDropHandlers" }
            let path = $@"Software\Classes\{place.ClassKey}\{folder}"
            from name in NamesIn(root, path)
            select $@"{(root == Registry.CurrentUser ? "HKCU" : "HKLM")}\{path}\{name}";

        // Act
        var catalog = ReaderOf(new WindowsRegistry()).Read();

        // Assert
        catalog.Items.OfType<ClassicMenuItem>().Select(item => item.Key.ToString()).Should().BeEquivalentTo(keys);
        catalog.Items.Should().AllSatisfy(item => item.Name.Should().NotBeNullOrWhiteSpace());
    }

    [Fact]
    public void PackagesOfThisComputer_AreReadWithoutAGap()
    {
        // Act
        var packages = new UserPackages().OfCurrentUser();
        var catalog = ReaderOf(_registry).Read();

        // Assert
        packages.Should().NotBeEmpty();
        catalog.Gaps.Should().BeEmpty();
        catalog.Items.Should().AllBeAssignableTo<PackagedItem>();
    }

    private static MenuCatalogReader ReaderOf(IRegistry registry) => Menus.ReaderOf(registry, new UserPackages());

    private static string[] NamesIn(RegistryKey root, string path)
    {
        using var key = root.OpenSubKey(path);
        return key?.GetSubKeyNames() ?? [];
    }
}
