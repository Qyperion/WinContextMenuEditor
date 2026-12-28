using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Copies;

/// <summary>An app may have the same item for a hundred types of files. What the user takes for one thing is told once.</summary>
public class CopiedThingsTests
{
    private const string Classes = @"HKLM\Software\Classes";

    private static readonly string[] Types = [.. Enumerable.Range(0, 30).Select(number => $".a{number}")];
    private static readonly string[] Places = ["*", .. Types.Select(type => $@"SystemFileAssociations\{type}")];

    private readonly FakeSystem _system = new FakeSystem().WithFile(@"C:\player.exe", new FileDetails("Player", null, null)).WithFile(@"C:\other.exe", new FileDetails("Other", null, null));

    public CopiedThingsTests()
    {
        _system.Registry.Add(@"HKCU\Software\Classes").Add($@"{Classes}\afile\shell\open\command", ("", @"C:\other.exe"));
        foreach (var type in Types)
            _system.WithFileType(type, "afile").Registry.Add($@"{Classes}\{type}", ("", "afile"));
        foreach (var place in Places)
            Add(place, "Play", "Play it", @"C:\player.exe ""%1""");
    }

    [Fact]
    public void ItemOfManyTypes_IsOneThing_AndEachOfItCanStillBeRestoredAlone()
    {
        // Arrange
        var copy = CopyScenes.CopyOf(_system);
        Make(planner => planner.TurnOff(Items(), "Play it"));

        // Act
        var comparison = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true);
        var thing = comparison.Things.Should().ContainSingle().Subject;
        Make(_ => CopyScenes.ComparerOf(_system).Plan(comparison, [thing[7]], "copy"));

        // Assert
        thing.Select(difference => difference.Id).Should().BeEquivalentTo(comparison.Differences.Select(difference => difference.Id)).And.HaveCount(Places.Length);
        Items().Where(item => item.State is not MenuItemState.Disabled).Should().ContainSingle().Which.Id.Should().Be(thing[7].Item!.Id);
    }

    [Theory]
    [InlineData("Play it", @"C:\player.exe /shuffle ""%1""", "it starts something else")]
    [InlineData("Play it", @"C:\other.exe ""%1""", "it is of another app")]
    [InlineData("Play it again", @"C:\player.exe ""%1""", "it is called otherwise")]
    public void WhatTellsAnything_IsAThingOfItsOwn(string name, string command, string because)
    {
        // Arrange
        Add("*", "Other", name, command);
        var copy = CopyScenes.CopyOf(_system);
        Items().ForEach(Remove);

        // Act
        var things = CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true).Things;

        // Assert
        things.Select(thing => thing.Count).Should().BeEquivalentTo([Places.Length, 1], because);
        things.Should().AllSatisfy(thing => thing.Select(difference => difference.Starts.Single().Text).Distinct().Should().ContainSingle("a line tells it once for all"));
    }

    [Fact]
    public void WhatHasBecomeOfItInOnePlace_IsNotToldOfTheOthers()
    {
        // Arrange
        var copy = CopyScenes.CopyOf(_system);
        Make(planner => planner.TurnOff([.. Items().Skip(1)], "Play it"));
        Remove(Items()[0]);

        // Act & Assert
        CopyScenes.ComparerOf(_system).Compare(copy, isOwn: true).Things.Select(thing => (thing[0].Kind, thing.Count)).Should().BeEquivalentTo([(DifferenceKind.Gone, 1), (DifferenceKind.TurnedOff, Places.Length - 1)]);
    }

    private void Add(string place, string key, string name, string command) => _system.Registry.Add($@"{Classes}\{place}\shell\{key}", ("", name)).Add($@"{Classes}\{place}\shell\{key}\command", ("", command));

    private void Remove(MenuItem item)
    {
        _system.Registry.DeleteKey(item.RegisteredIn!.Child("command"));
        _system.Registry.DeleteKey(item.RegisteredIn!);
    }

    private List<MenuItem> Items() => [.. _system.ReadCatalog(new CatalogScope(HasAllTypes: true)).AllItems.OfType<ShellVerb>().Where(item => item.Lock is null)];

    private void Make(Func<ChangePlanner, ChangePlan> plan) =>
        new ChangeWriter(_system.Registry, _system.Files).Write(plan(_system.PlannerOf(_system.ReadCatalog(new CatalogScope(HasAllTypes: true)))).Writes);
}
