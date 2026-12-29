using AwesomeAssertions;

using Microsoft.Win32;

using System.Text;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>The submenu "New" of Windows itself, made of the keys the app writes.</summary>
public sealed class NewFileTests : IDisposable
{
    private readonly TemporaryRegistry _registry = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("WinContextMenuEditor.Tests.").FullName;

    /// <summary>What Windows adds here from packages, such as those of Paint and Notepad, whatever the registry of the test has.</summary>
    private readonly List<string> _ofPackages;

    public NewFileTests()
    {
        // An app of the user has all of its keys in their hive, and there the app writes as well.
        foreach (var (extension, name) in new[] { (".waa", "A type"), (".wbb", "B type"), (".wcc", "C type") })
        {
            _registry.Write(Class(extension), ("", $"Class{extension}", RegistryValueKind.String));
            _registry.Write(Class($@"{extension}\ShellNew"), ("NullFile", "", RegistryValueKind.String));
            _registry.Write(Class($"Class{extension}"), ("", name, RegistryValueKind.String));
        }

        _registry.Write(Class("Folder"), ("", "Folder", RegistryValueKind.String));
        _registry.Write(Class(@"Folder\ShellNew"), ("Directory", "", RegistryValueKind.String));
        _registry.Write(Class(@".wbb\ShellNew\Config"), ("BeforeSeparator", "", RegistryValueKind.String));
        _ofPackages = [.. Menus.ReaderOf(_registry, new UserPackages()).Read().Items.OfType<PackagedNewFile>().Select(item => item.Name)];
    }

    public void Dispose()
    {
        _registry.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Submenu_IsWhatTheAppShows_AfterEachChange()
    {
        // Act & Assert
        await ShouldShowAsync("Folder, B type, , A type, C type");

        Make(planner => planner.NewFiles.Add(new NewFileSettings(".wcmetest", "Мій файл", "", new(NewFileContent.Text, "привіт"), IsAboveLine: false), new FileTypes(), nameNow: null));
        await ShouldShowAsync("Folder, B type, , A type, C type, Мій файл");

        Make(planner => planner.NewFiles.Move(Item(".wcmetest"), -1));
        await ShouldShowAsync("Folder, B type, , A type, Мій файл, C type");

        Make(planner => planner.TurnOff([Item(".waa")], ""));
        await ShouldShowAsync("Folder, B type, , Мій файл, C type");

        Make(planner => planner.TurnOn([Item(".waa")], ""));
        await ShouldShowAsync("Folder, B type, , Мій файл, C type, A type");

        Make(planner => planner.NewFiles.Edit(Item(".wbb"), NewFileSettings.Of(Item(".wbb")) with { Name = "Renamed", IsAboveLine = false }));
        await ShouldShowAsync("Folder, , Renamed, Мій файл, C type, A type");

        Make(planner => planner.NewFiles.KeepOrder(isKept: false));
        await ShouldShowAsync("Folder, , A type, Renamed, C type, Мій файл");
    }

    [Theory]
    [InlineData(NewFileContent.Empty, "")]
    [InlineData(NewFileContent.Text, "Привіт, 世界\r\n")]
    [InlineData(NewFileContent.Copy, "of a template")]
    public async Task NewFile_HasInItWhatTheUserSet(NewFileContent content, string expected)
    {
        // Arrange
        var template = Path.Combine(_folder, "template.dat");
        var into = Directory.CreateDirectory(Path.Combine(_folder, "In")).FullName;
        await File.WriteAllTextAsync(template, expected, TestContext.Current.CancellationToken);
        Make(planner => planner.NewFiles.Add(new NewFileSettings(".wcmetest", "Test file", "", new(content, content is NewFileContent.Copy ? template : expected), IsAboveLine: true), new FileTypes(), nameNow: null));

        // Act
        await OpenedMenu.OfNewFilesAsync(_registry, Hive.CurrentUser, into, "Test file");

        // Assert
        var made = Directory.GetFiles(into).Should().ContainSingle().Subject;
        Path.GetFileName(made).Should().EndWith("Test file.wcmetest");
        (await File.ReadAllBytesAsync(made, TestContext.Current.CancellationToken)).Should().Equal(Encoding.UTF8.GetBytes(expected));
    }

    private static RegistryLocation Class(string path) => new(Hive.CurrentUser, $@"{RegistryLocation.Classes}\{path}");

    private MenuCatalog Read() => Menus.ReaderOf(_registry).Read();

    private NewFileItem Item(string extension) => Read().Items.OfType<NewFileItem>().Single(item => item.Extension == extension);

    private void Make(Func<ChangePlanner, ChangePlan> plan) => new ChangeWriter(_registry).Write(plan(Menus.PlannerOf(_registry, Read())).Writes);

    private async Task ShouldShowAsync(string expected)
    {
        var shown = await OpenedMenu.OfNewFilesAsync(_registry, Hive.CurrentUser, _folder);
        // Once in a while Windows leaves out an item that was made a moment ago, when the computer is busy.
        if (string.Join(", ", shown.Where(name => !_ofPackages.Contains(name))) != expected)
            shown = await OpenedMenu.OfNewFilesAsync(_registry, Hive.CurrentUser, _folder);

        var parts = CatalogPage.OfNewFiles(Read(), hidesTurnedOff: true).Groups.Cast<NewFileGroup>().Select(part => string.Join(", ", part.Items.Select(item => item.Name)));

        string.Join(", ", shown.Where(name => !_ofPackages.Contains(name))).Should().Be(expected);
        string.Join(", , ", parts).Should().Be(expected, "the app shows the submenu as Windows does");
    }
}
