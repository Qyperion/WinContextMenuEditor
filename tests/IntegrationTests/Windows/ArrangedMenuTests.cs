using AwesomeAssertions;

using Microsoft.Win32;

using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>The menu that the user can arrange, with the texts of this Windows and the keys in a place of the test's own.</summary>
public sealed class ArrangedMenuTests : IDisposable
{
    private static readonly RegistryLocation Folder = new(Hive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\ContextMenu");

    private readonly TemporaryRegistry _registry = new();

    public ArrangedMenuTests() => _registry.Write(Folder.Child(@"DefaultState\extensions"));

    public void Dispose() => _registry.Dispose();

    [Fact]
    public void CommandsOfWindows_AreCalledAsOnThePageOfWindows_AndHaveTheIconsThatThereAre()
    {
        // Arrange
        var page = $@"{Environment.GetFolderPath(Environment.SpecialFolder.Windows)}\SystemResources\Windows.UI.SettingsAppThreshold\Windows.UI.SettingsAppThreshold.pri";
        var names = new[] { "ST", "PNT", "CS", "CAP", "RLR" }
            .Select(name => new TextResources().Load($"@{{{page}?ms-resource://Windows.UI.SettingsAppThreshold/SystemSettings/Resources/SystemSettings_CM_{name}/DisplayName}}")).ToList();
        Assert.SkipWhen(names.TrueForAll(name => name is null), "This Windows has no such page.");

        // Act
        var items = Menus.ReaderOf(_registry).Read().Items.OfType<SwitchedCommand>().ToList();

        // Assert
        items.Select(item => item.Name).Should().Equal(names).And.OnlyHaveUniqueItems().And.NotContainNulls();
        items.Count(item => item.Icon is ModuleIcon { File: var file } && File.Exists(file)).Should().Be(3);
    }

    [Fact]
    public void Switch_IsWrittenAsTheMenuReadsIt_AndUndoneToTheByte()
    {
        // Arrange
        var before = _registry.Snapshot;
        var catalog = Menus.ReaderOf(_registry).Read();
        var item = catalog.Items.OfType<SwitchedCommand>().First();
        var writer = new ChangeWriter(_registry, Menus.NoFiles);
        var plan = Menus.PlannerOf(_registry, catalog).TurnOn([item], item.Name);

        // Act
        writer.Write(plan.Writes);
        var (value, kind) = Stored();
        var state = Menus.ReaderOf(_registry).Read().Items.OfType<SwitchedCommand>().First().State;
        writer.Write(plan.Writes.Reversed);

        // Assert
        (value, kind, state).Should().Be((1, RegistryValueKind.DWord, MenuItemState.Enabled));
        _registry.Snapshot.Should().Be(before);
    }

    /// <summary>With a text there the real menu does not open at all, so nothing but the type that Windows writes may count.</summary>
    [Theory]
    [InlineData("1", RegistryValueKind.String)]
    [InlineData(1L, RegistryValueKind.QWord)]
    [InlineData(new byte[] { 1, 0, 0, 0 }, RegistryValueKind.Binary)]
    public void ValueOfAnotherType_IsAProblem(object value, RegistryValueKind kind)
    {
        // Arrange
        _registry.Write(Folder.Child($@"Preferences\{MenuSwitch.SendTo.Name}"), ("Enabled", value, kind));

        // Act
        var item = Menus.ReaderOf(_registry).Read().Items.OfType<SwitchedCommand>().First();

        // Assert
        item.State.Should().Be(MenuItemState.Disabled);
        item.Problems.Should().ContainSingle().Which.Kind.Should().Be(ReadProblemKind.BrokenSwitch);
    }

    /// <summary>What lies in the registry, read by nothing of the app.</summary>
    private (object? Value, RegistryValueKind? Kind) Stored()
    {
        using var key = Registry.CurrentUser.OpenSubKey(_registry.LocationOf(Folder.Child($@"Preferences\{MenuSwitch.SendTo.Name}")).Path);
        return (key?.GetValue("Enabled"), key?.GetValueKind("Enabled"));
    }
}
