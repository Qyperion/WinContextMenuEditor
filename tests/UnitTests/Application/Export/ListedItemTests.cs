using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Export;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Export;

public class ListedItemTests
{
    private readonly FakeSystem _system = new();

    [Fact]
    public void Item_IsListedWithWhatItStarts_AndWhereItIsRegistered()
    {
        // Arrange
        SpecialMenuActions.SendTo(_system);
        SpecialMenuActions.OpenWith(_system);
        SpecialMenuActions.NewFiles(_system);
        _system.Files.Add(@"SendTo\Tool.lnk", FakeShortcuts.Text(@"C:\tool.exe", "--in"));

        // Act & Assert
        Of("Tool").Should().Be(new ListedItem(@"C:\tool.exe --in", @"SendTo\Tool.lnk", ""));
        Of("Papers").Should().Be(new ListedItem("", @"SendTo\Papers.mydocs", ""));
        Of("Editor").Should().Be(new ListedItem("\"C:\\editor.exe\" \"%1\"", @"HKLM\Software\Classes\Applications\editor.exe", ""));
        Of("RAR archive").Starts.Should().Be(@"C:\rarnew.dat");
    }

    [Fact]
    public void ItemOfAPackage_IsListedWithThePackageItsFileAndItsClass()
    {
        // Arrange
        var item = TestItems.Packaged("Scan");

        // Act & Assert
        ListedItem.Of(item).Should().Be(new ListedItem(item.Owner.File!, item.Package.FullName, ClassIds.Text(item.ClassId)));
    }

    [Fact]
    public void CommandOfTheUser_IsListedOnce_WithAllOfItsKeys()
    {
        // Arrange
        CommandActions.Prepare("command in both menus", _system.Registry);
        var catalog = _system.ReadCatalog(new CatalogScope(HasAllTypes: true));

        // Act
        var item = CatalogPage.OfAll(catalog).Groups.SelectMany(group => group.Items).Single(item => item.Name == "Tool");
        var listed = ListedItem.Of(item);

        // Assert
        listed.Registered.Split('\n').Should().HaveCount(3).And.AllSatisfy(key => key.Should().StartWith(@"HKCU\"));
        listed.Starts.Should().NotBeEmpty();
    }

    private ListedItem Of(string name) => ListedItem.Of(SpecialMenuActions.Named(_system, name));
}
