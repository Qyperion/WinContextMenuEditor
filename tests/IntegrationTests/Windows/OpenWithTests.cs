using AwesomeAssertions;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>The list "Open with" of Windows itself, made of the keys the app writes.</summary>
public sealed class OpenWithTests : IDisposable
{
    private readonly TemporaryRegistry _registry = new();

    public OpenWithTests() => _registry.Write(new RegistryLocation(Hive.CurrentUser, RegistryLocation.Classes));

    public void Dispose() => _registry.Dispose();

    [Fact]
    public async Task Program_IsOfferedForAnyFile_UntilItIsTurnedOff()
    {
        // Act & Assert
        Make(planner => planner.OpenWith.Add(Path.Combine(Environment.SystemDirectory, "charmap.exe"), "Characters"));
        Make(planner => planner.OpenWith.Add(Path.Combine(Environment.SystemDirectory, "notepad.exe"), "Notepad"));
        await ShouldOfferAsync("charmap.exe", "notepad.exe");

        Make(planner => planner.TurnOff([Item("charmap.exe")], ""));
        await ShouldOfferAsync("notepad.exe");

        Make(planner => planner.TurnOn([Item("charmap.exe")], ""));
        await ShouldOfferAsync("charmap.exe", "notepad.exe");
    }

    private async Task ShouldOfferAsync(params string[] expected)
    {
        var offered = await OpenedMenu.OfOpenWithAsync(_registry, ".wcmetest");
        var shown = Read().Items.OfType<OpenWithItem>().Where(item => item.State is MenuItemState.Enabled).Select(item => $"{item.Name}|{item.Key.Name}");

        offered.Select(line => line.Split('|')[1]).Should().BeEquivalentTo(expected);
        shown.Should().BeEquivalentTo(offered, "the app names the programs as Windows does");
    }

    private MenuCatalog Read() => Menus.ReaderOf(_registry).Read();

    private OpenWithItem Item(string name) => Read().Items.OfType<OpenWithItem>().Single(item => item.Key.Name == name);

    private void Make(Func<ChangePlanner, ChangePlan> plan) => new ChangeWriter(_registry).Write(plan(Menus.PlannerOf(_registry, Read())).Writes);
}
