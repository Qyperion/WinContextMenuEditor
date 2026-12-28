using AwesomeAssertions;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>"Send to" and the menu under Win+X in folders of the test's own, which start with what Windows gives a new user.</summary>
public sealed class FileMenuTests : IDisposable
{
    private readonly TemporaryRegistry _registry = new();
    private readonly string _root = Directory.CreateTempSubdirectory("WinContextMenuEditor.Tests.").FullName;
    private readonly MenuFiles _files;

    public FileMenuTests()
    {
        foreach (var folder in Enum.GetValues<MenuFolder>())
            Directory.CreateDirectory(Path.Combine(_root, folder.ToString()));
        _files = new MenuFiles(folder => Path.Combine(_root, folder.ToString()), DefaultFolder);
        foreach (var (file, content) in Enum.GetValues<MenuFolder>().SelectMany(MenuFiles.OfUser.DefaultsOf))
        {
            if (file.Group is { } group && _files.ReadGroup(new MenuFile(file.Folder, group)) is null)
                _files.CreateGroup(new MenuFile(file.Folder, group), FileAttributes.Directory | FileAttributes.ReadOnly);
            _files.Create(file, content);
        }

        // Where the class looks for the defaults of Windows itself.
        static string DefaultFolder(MenuFolder folder) => Path.Combine(
            Path.GetDirectoryName(Environment.GetEnvironmentVariable("PUBLIC"))!, "Default", "AppData", folder is MenuFolder.SendTo ? @"Roaming\Microsoft\Windows\SendTo" : @"Local\Microsoft\Windows\WinX");
    }

    /// <summary>Every file with its attributes and bytes.</summary>
    private string Snapshot => string.Join('\n', new DirectoryInfo(_root).EnumerateFileSystemInfos("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.None })
        .OrderBy(entry => entry.FullName, StringComparer.Ordinal).Select(entry => $"{entry.FullName} {entry.Attributes} {(entry is FileInfo file ? Convert.ToHexString(File.ReadAllBytes(file.FullName)) : "")}"));

    public void Dispose()
    {
        _registry.Dispose();
        foreach (var entry in new DirectoryInfo(_root).EnumerateFileSystemInfos("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.None }))
            entry.Attributes = FileAttributes.Normal;
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void MenuOfWindows_IsReadWithNamesAndIcons()
    {
        // Act
        var items = Read().Items;

        // Assert
        items.OfType<WinXItem>().Where(item => !item.IsOfWindows || item.Problems.Count > 0 || item.State is MenuItemState.Disabled).Select(item => item.ToString()).Should().BeEmpty();
        items.Select(item => item.Name).Should().HaveCountGreaterThan(3).And.AllSatisfy(name => name.Should().NotStartWith("@").And.NotMatchRegex("^[0-9]+a? - "));
        items.OfType<SendToItem>().Select(item => item.File.Name).Should().HaveCountGreaterThanOrEqualTo(3).And.NotContain(name => name.EndsWith(".ini", StringComparison.OrdinalIgnoreCase));
        _files.GroupsIn(MenuFolder.WinX).Should().HaveCountGreaterThan(1);
        Changes(planner => planner.WinX.BringBackDefaults()).Should().BeEmpty("nothing is missing");
        Changes(planner => planner.SendTo.BringBackDefaults()).OfType<FileWrite>().Select(write => write.File.Name).Should().Equal("Documents.mydocs");
    }

    [Fact]
    public void ChangesOfTheMenus_AreUndoneToTheByte_FromTheLastToTheFirst()
    {
        // Arrange
        var notepad = Path.Combine(Environment.SystemDirectory, "notepad.exe");
        var before = Snapshot;
        Func<ChangePlanner, ChangePlan>[] actions =
        [
            planner => planner.WinX.Add(new ShortcutSettings("Мій блокнот", notepad, "a.txt", ""), "Group2"),
            planner => planner.WinX.Move(Item<WinXItem>("Мій блокнот"), 1),
            planner => planner.WinX.Edit(Item<WinXItem>("Мій блокнот"), new ShortcutSettings("Notes", notepad, "b.txt", notepad) { AsAdministrator = true }),
            planner => planner.WinX.Edit(Item<WinXItem>("Notes"), ShortcutSettings.Of(Item<WinXItem>("Notes")) with { AsAdministrator = false }),
            planner => planner.TurnOff([Item<WinXItem>("Notes")], ""),
            planner => planner.TurnOff([.. Read().Items.OfType<WinXItem>().Where(item => item.Group == "Group3")], ""),
            planner => planner.WinX.BringBackDefaults(),
            planner => planner.SendTo.Add(new ShortcutSettings("Тека: проєкти", _root, "", "")),
            planner => planner.SendTo.Edit(Item<SendToItem>("Тека: проєкти"), new ShortcutSettings("Notes", notepad, "", "")),
            planner => planner.SendTo.Edit(Item<SendToItem>("Notes"), ShortcutSettings.Of(Item<SendToItem>("Notes")) with { AsAdministrator = true }),
            planner => planner.TurnOff([Item<SendToItem>("Notes")], ""),
        ];

        // Act
        List<IReadOnlyList<ChangeWrite>> made = [];
        foreach (var action in actions)
        {
            made.Add(Changes(action));
            new ChangeWriter(_registry, _files).Write(made[^1]);
        }

        // Assert
        var items = Read().Items;
        items.OfType<WinXItem>().Should().AllSatisfy(item => item.Problems.Should().BeEmpty("Windows takes every item, also one with other arguments"));
        items.OfType<WinXItem>().Where(item => item.State is MenuItemState.Disabled).Select(item => item.Name).Should().Equal("Notes");
        items.OfType<WinXItem>().Single(item => item.Name == "Notes").AsAdministrator.Should().BeFalse();
        var hidden = items.OfType<SendToItem>().Where(item => item.State is MenuItemState.Disabled).Should().ContainSingle().Which;
        hidden.Target.Should().BeEquivalentTo(notepad);
        hidden.AsAdministrator.Should().BeTrue();

        foreach (var writes in made.AsEnumerable().Reverse())
            new ChangeWriter(_registry, _files).Write(writes.Reversed);
        Snapshot.Should().Be(before);
    }

    [Theory]
    [InlineData("diskmgmt.msc", true)]
    [InlineData("diskmgmt.msc", false)]
    // Windows has it with these rights and without.
    [InlineData(@"WindowsPowerShell\v1.0\powershell.exe", true)]
    [InlineData(@"WindowsPowerShell\v1.0\powershell.exe", false)]
    public void ToolOfWindows_ThatIsAddedOnceMore_CanBeEdited_AndStays(string tool, bool asAdministrator)
    {
        // Arrange
        var ofWindows = OfWindows();
        var settings = new ShortcutSettings("Мій засіб", Path.Combine(Environment.SystemDirectory, tool), "", "") { AsAdministrator = asAdministrator };
        Make(planner => planner.WinX.Add(settings, "Group3"));
        var added = Item<WinXItem>("Мій засіб");

        // Act
        Make(planner => planner.WinX.Edit(added, settings with { AsAdministrator = !asAdministrator }));
        Make(planner => planner.WinX.BringBackDefaults());

        // Assert
        var after = Item<WinXItem>("Мій засіб");
        (added.IsOfWindows, added.AsAdministrator).Should().Be((false, asAdministrator));
        (after.IsOfWindows, after.AsAdministrator).Should().Be((false, !asAdministrator));
        OfWindows().Should().Equal(ofWindows);

        List<(MenuFile File, string Name)> OfWindows() => [.. Read().Items.OfType<WinXItem>().Where(item => item.IsOfWindows).Select(item => (item.File, item.Name))];
        void Make(Func<ChangePlanner, ChangePlan> plan) => new ChangeWriter(_registry, _files).Write(Changes(plan));
    }

    private MenuCatalog Read() => Menus.ReaderOf(_registry, files: _files).Read();

    private T Item<T>(string name)
        where T : MenuItem => Read().Items.OfType<T>().Single(item => item.Name == name);

    private IReadOnlyList<ChangeWrite> Changes(Func<ChangePlanner, ChangePlan> plan) => plan(Menus.PlannerOf(_registry, Read(), _files)).Writes;
}
