using AwesomeAssertions;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Catalog;

/// <summary>What the classic menu was seen to leave out, on the packages it was seen with.</summary>
public class LeftOutCommandsTests
{
    private const string Archive = "{B41DB860-64E4-11D2-9906-E49FADC173CA}";
    private const string Convert = "{A7D9C6B2-1F34-4C8B-9E5F-ABCDEF123456}";
    private const string Edit = "{E6950302-61F0-4FEB-97DB-855E30D4A991}";
    private const string Cloud = "{F9E3E837-B080-4BB1-A508-632CC3E751B7}";
    private const string Graphics = "{6767B3BC-8FF7-11EC-B909-0242AC120002}";
    private const string Terminal = "{9F156763-7844-4DC4-B2B1-901F640F5155}";
    private const string Photos = "{BFE0E2A4-C70C-4AD7-AC3D-10D1ECEBB5B4}";

    private readonly FakeSystem _system = new();

    public LeftOutCommandsTests()
    {
        // Not in the order of the ids: how the packages are installed does not matter.
        Install("Terminal", Terminal, "OpenTerminalHere", "Directory", @"Directory\Background");
        Install("Cloud", Cloud, "MEGAShellExtMenuCmd1", "*", "Directory");
        Install("Edit", Edit, "EditWithNotepadPlusPlus", "*");
        Install("Photos", Photos, "AShellEdit", ".bmp");
        Install("Archive", Archive, "ATopItemWinRAR", "*", "Directory");
        Install("Convert", Convert, "convertToPDF", "*");
        Install("Graphics", Graphics, "Command1", @"Directory\Background");
        _system.Registry.Add(@"HKCU\Software").Add(@"HKLM\Software");
    }

    [Theory]
    [InlineData(Archive, "Convert *, Edit *, Cloud *, Cloud Directory, Terminal Directory")]
    [InlineData(Convert, "Edit *, Cloud *")]
    [InlineData(Edit, "Cloud *")]
    [InlineData(Cloud, "Terminal Directory")]
    [InlineData(Graphics, @"Terminal Directory\Background")]
    [InlineData(Photos, "")]
    [InlineData("B41DB860-64E4-11D2-9906-E49FADC173CA", "")] // without braces Windows does not take it for the class
    public void BlockedCommand_EndsThePackagedCommandsOfItsPlaces(string blocked, string expected)
    {
        // Arrange
        _system.Registry.Add($@"HKCU\{RegistryLocation.BlockedClasses}", (blocked, ""));

        // Act
        var commands = _system.ReadCatalog().Items.OfType<PackagedCommand>().ToList();

        // Assert
        LeftOut(commands).Should().BeEquivalentTo(expected.Split(", ", StringSplitOptions.RemoveEmptyEntries));
        commands.SelectMany(command => command.LeftOut).Should().AllSatisfy(left => left.Because.Should().Be(commands.Single(command => command.State is MenuItemState.Disabled).Name));
        commands.Where(command => command.LeftOut.Count > 0).Should().AllSatisfy(command => command.State.Should().Be(MenuItemState.Enabled));
    }

    [Fact]
    public void NothingBlocked_NothingIsLeftOut() =>
        LeftOut(_system.ReadCatalog().Items.OfType<PackagedCommand>()).Should().BeEmpty();

    [Fact]
    public void FirstOfTheBlocked_IsTheReason()
    {
        // Arrange
        _system.Registry.Add($@"HKCU\{RegistryLocation.BlockedClasses}", (Edit, "")).Add($@"HKLM\{RegistryLocation.BlockedClasses}", (Convert, ""));

        // Act
        var cloud = Find("Cloud");

        // Assert
        cloud.LeftOut.Should().Equal(new LeftOutPlace(MenuPlace.AllFiles, "Convert"));
    }

    [Fact]
    public void PlanToTurnOff_TellsWhatElseDisappears_AndOnlyWhatDidNotBefore()
    {
        // Arrange
        _system.Registry.Add($@"HKCU\{RegistryLocation.BlockedClasses}", (Edit, ""));

        // Act
        var plan = Planner.TurnOff([Find("Archive")], "Archive");

        // Assert
        LeftOut(plan.LeftOut).Should().BeEquivalentTo("Convert *", "Cloud Directory", "Terminal Directory");
        plan.AlsoAffected.Should().BeEmpty("they are not turned off");
        plan.ReachesOtherApps.Should().BeFalse();
    }

    [Fact]
    public void PlanForSeveralItems_NamesOnlyTheOthers()
    {
        // Act
        var plan = Planner.TurnOff([Find("Archive"), Find("Convert"), Find("Edit")], "Archive");

        // Assert
        LeftOut(plan.LeftOut).Should().BeEquivalentTo("Cloud *", "Cloud Directory", "Terminal Directory");
    }

    [Fact]
    public void PlanToTurnOn_TakesNothingAway()
    {
        // Arrange
        _system.Registry.Add($@"HKCU\{RegistryLocation.BlockedClasses}", (Edit, ""), (Archive, ""));

        // Act
        var plan = Planner.TurnOn([Find("Edit")], "Edit");

        // Assert
        plan.LeftOut.Should().BeEmpty("the item itself stays left out, but it was off before");
    }

    private ChangePlanner Planner => _system.PlannerOf(_system.ReadCatalog());

    private PackagedCommand Find(string name) => _system.ReadCatalog().Items.OfType<PackagedCommand>().Single(command => command.Name == name);

    private static IEnumerable<string> LeftOut(IEnumerable<PackagedCommand> commands) =>
        commands.SelectMany(command => command.LeftOut, (command, left) => $"{command.Name} {left.Place.ClassKey}");

    private void Install(string name, string classId, string verb, params string[] places) => _system.WithPackage(
        new InstalledPackage { FullName = $"{name}_1", FamilyName = $"{name}_abc", DisplayName = name },
        $"""
        <Package>
          <FileExplorerContextMenus>{string.Concat(places.Select(place => $"""<ItemType Type="{place}"><Verb Id="{verb}" Clsid="{classId}" /></ItemType>"""))}</FileExplorerContextMenus>
          <ComServer><SurrogateServer DisplayName="{name}"><Class Id="{classId}" Path="menu.dll" /></SurrogateServer></ComServer>
        </Package>
        """);
}
