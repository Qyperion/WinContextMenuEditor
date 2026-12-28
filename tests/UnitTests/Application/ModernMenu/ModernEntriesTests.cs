using AwesomeAssertions;

using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.ModernMenu;

public class ModernEntriesTests
{
    private const string Commands = @"HKCU\Software\WinContextMenuEditor\ModernMenu\shell";

    private readonly FakeRegistry _registry = new();

    [Theory]
    [InlineData("*", "file", true)]
    [InlineData("*", "folder", false)]
    [InlineData("*", "file folder", false)]
    [InlineData("*|Directory", "file folder", true)]
    [InlineData("Directory", "drive", false)]
    [InlineData("Drive", "drive", true)]
    [InlineData(@"Directory\Background", "space", true)]
    [InlineData(@"Directory\Background", "desktop", true)]
    [InlineData("DesktopBackground", "space", false)]
    [InlineData("DesktopBackground", "desktop", true)]
    [InlineData("Directory", "space", false)]
    [InlineData("LibraryFolder", "file", false)]
    public void Command_IsShownWhereAllOfTheClickedFits(string places, string clicked, bool isShown)
    {
        // Arrange
        Add("Tool", 10, places);

        // Act
        var entry = ModernEntries.For(_registry, Clicked(clicked.Split(' ')));

        // Assert
        (entry is not null).Should().Be(isShown);
    }

    /// <summary>As in the classic menu, it is about what lies on the desktop too.</summary>
    [Theory]
    [InlineData(@"Directory\Background", "space", false, true)]
    [InlineData(@"Directory\Background", "desktop", true, false)]
    [InlineData("DesktopBackground", "desktop", true, false)]
    [InlineData("*|Directory", "file", false, true)]
    [InlineData("*|Directory", "file folder", true, false)]
    public void CommandForExplorerWindowsOnly_IsNotOnTheDesktop(string places, string clicked, bool isOnDesktop, bool isShown)
    {
        // Arrange
        Add("Tool", 10, places, ("OnlyInBrowserWindow", ""));
        Add("Other", 20, places);

        // Act
        var entry = ModernEntries.For(_registry, Clicked(clicked.Split(' ')) with { IsOnDesktop = isOnDesktop })!;

        // Assert
        (entry.Entries is [] ? [entry.Title] : entry.Entries.Select(inner => inner.Title)).Should().Equal(isShown ? ["Tool", "Other"] : ["Other"]);
    }

    [Theory]
    [InlineData("Extensions", ".jpg, .PNG", "a.JPG", true)]
    [InlineData("Extensions", ".jpg, .PNG", "a.png", true)]
    [InlineData("Extensions", ".jpg", "jpg", false)]
    [InlineData("Extensions", ".jpg", "a.jpg.txt", false)]
    [InlineData("NamePattern", @"^img_\d+\.", "IMG_12.png", true)]
    [InlineData("NamePattern", @"^img_\d+\.", "my IMG_12.png", false)]
    [InlineData("NamePattern", "(", "a.png", false)]
    [InlineData("NamePattern", "^(a+)+$", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa!", false)]
    public void Files_AreToldByExtensionOrName(string value, string filter, string file, bool isShown)
    {
        // Arrange
        Add("Tool", 10, "*|Directory", (value, filter));
        var clock = System.Diagnostics.Stopwatch.StartNew();

        // Act
        var entry = ModernEntries.For(_registry, Clicked([$"file:{file}"]));

        // Assert
        (entry is not null).Should().Be(isShown);
        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1), "a menu does not wait for an expression");
        ModernEntries.For(_registry, Clicked(["folder"])).Should().NotBeNull("the filter is for files");
    }

    [Theory]
    [InlineData(null, 15, true)]
    [InlineData(null, 16, false)]
    [InlineData("Single", 1, true)]
    [InlineData("Single", 2, false)]
    [InlineData("Player", 1000, true)]
    [InlineData("Together", 1000, true)]
    public void Command_IsShownForAsManyItemsAsItTakes(string? limit, int count, bool isShown)
    {
        // Arrange
        Add("Tool", 10, "*", limit is null ? [] : [("MultiSelectModel", limit)]);

        // Act
        var entry = ModernEntries.For(_registry, new Selection([new SelectedItem(@"C:\a.txt", MenuPlace.AllFiles)], count));

        // Assert
        (entry is not null).Should().Be(isShown);
    }

    [Fact]
    public void OneCommand_IsShownByItself()
    {
        // Arrange
        Add("Tool", 10, "*", ("Icon", "light.ico"), ("IconOnDark", "dark.ico"));
        Add("Off", 5, "*", ("TurnedOff", ""));
        Add("For folders", 5, "Directory");

        // Act
        var entry = ModernEntries.For(_registry, Clicked(["file"]))!;

        // Assert
        entry.Title.Should().Be("Tool");
        entry.Entries.Should().BeEmpty();
        entry.Settings!.Line.Program.Should().Be("Tool.exe");
        entry.IconFor(isDark: false).Should().Be("light.ico");
        entry.IconFor(isDark: true).Should().Be("dark.ico");
    }

    [Fact]
    public void SeveralCommands_ShareASubmenu_InTheirOrder()
    {
        // Arrange
        Add("B", 10, "*");
        Add("A", 20, "*");
        Add("Without a number", null, "*");
        AddSubmenu("Tools", 15);

        // Act
        var menu = ModernEntries.For(_registry, Clicked(["file"]))!;
        _registry.Add(@"HKCU\Software\WinContextMenuEditor\ModernMenu", ("MUIVerb", "My tools"), ("Icon", "mine.ico"));
        var named = ModernEntries.For(_registry, Clicked(["file"]))!;

        // Assert
        menu.Title.Should().Be("WinContextMenuEditor");
        menu.Settings.Should().BeNull();
        menu.Entries.Select(entry => entry.Title).Should().Equal("B", "Tools › First", "Tools › More › Deep", "A", "Without a number");
        named.Title.Should().Be("My tools");
        named.IconFor(isDark: true).Should().Be("mine.ico");
    }

    [Fact]
    public void OneSubmenu_KeepsItsName_AndLeavesOutWhatThisMenuCannotShow()
    {
        // Arrange
        AddSubmenu("Tools", 10);
        _registry.Add($@"{Commands}\Empty", ("MUIVerb", "Empty"), ("Places", "*"), ("SubCommands", "")).Add($@"{Commands}\Empty\shell\010.Line", ("CommandFlags", 8));

        // Act
        var menu = ModernEntries.For(_registry, Clicked(["file"]))!;
        _registry.Add($@"{Commands}\Tools\shell\040.More", ("TurnedOff", ""));
        var withoutMore = ModernEntries.For(_registry, Clicked(["file"]))!;
        _registry.Add($@"{Commands}\Tools\shell\010.First", ("TurnedOff", ""));

        // Assert
        menu.Title.Should().Be("Tools");
        menu.Entries.Select(entry => entry.Title).Should().Equal("First", "More › Deep");
        withoutMore.Entries.Select(entry => entry.Title).Should().Equal("First");
        ModernEntries.For(_registry, Clicked(["file"])).Should().BeNull("a submenu with nothing to show is left out");
    }

    [Theory]
    [InlineData("file:tool.exe", 1, "For programs|For one|First|More › Deep")]
    [InlineData("file:note.txt", 1, "For one|First")]
    [InlineData("file:tool.exe", 2, "For programs|First|More › Deep")]
    [InlineData("folder", 1, "For programs|For one|First|More › Deep")]
    [InlineData("file:tool.exe", 20, "For programs|First|More › Deep")]
    public void EntryOfASubmenu_IsShownOnlyForWhatItIsFor(string clicked, int count, string expected)
    {
        // Arrange
        AddSubmenu("Tools", 10);
        _registry.Add($@"{Commands}\Tools", ("Places", "*|Directory"), ("MultiSelectModel", "Player")).Add($@"{Commands}\Tools\shell\040.More", ("Extensions", ".exe"));
        foreach (var (name, filter) in new[] { ("For programs", ("Extensions", ".exe")), ("For one", ("MultiSelectModel", "Single")) })
            _registry.Add($@"{Commands}\Tools\shell\005.{name}", ("MUIVerb", name), filter).Add($@"{Commands}\Tools\shell\005.{name}\command", ("", "\"tool.exe\""));

        // Act
        var menu = ModernEntries.For(_registry, Clicked([clicked]) with { Count = count })!;

        // Assert
        menu.Entries.Select(entry => entry.Title).Should().BeEquivalentTo(expected.Split('|'));
    }

    [Fact]
    public void WithoutCommands_ThereIsNothingToShow()
    {
        // Assert
        ModernEntries.For(_registry, Clicked(["file"])).Should().BeNull();
    }

    private void Add(string name, int? order, string places, params (string Name, object Value)[] values)
    {
        _registry.Add($@"{Commands}\{name}", ("MUIVerb", name), ("Places", places)).Add($@"{Commands}\{name}", values).Add($@"{Commands}\{name}\command", ("", $"\"{name}.exe\" \"%V\""));
        if (order is { } number)
            _registry.Add($@"{Commands}\{name}", ("Order", number));
    }

    private void AddSubmenu(string name, int order) => _registry
        .Add($@"{Commands}\{name}", ("MUIVerb", name), ("Places", "*"), ("Order", order), ("SubCommands", ""))
        .Add($@"{Commands}\{name}\shell\010.First", ("MUIVerb", "First")).Add($@"{Commands}\{name}\shell\010.First\command", ("", "\"first.exe\""))
        .Add($@"{Commands}\{name}\shell\020.Line", ("CommandFlags", 8))
        .Add($@"{Commands}\{name}\shell\030.Windows", ("MUIVerb", "Of Windows"), ("ExplorerCommandHandler", "{0}"))
        .Add($@"{Commands}\{name}\shell\040.More", ("MUIVerb", "More"), ("SubCommands", ""))
        .Add($@"{Commands}\{name}\shell\040.More\shell\010.Deep", ("MUIVerb", "Deep")).Add($@"{Commands}\{name}\shell\040.More\shell\010.Deep\command", ("", "\"deep.exe\""));

    private static Selection Clicked(string[] kinds) => new(
    [
        .. kinds.Select(kind => kind switch
        {
            "file" => new SelectedItem(@"C:\a.txt", MenuPlace.AllFiles),
            "folder" => new SelectedItem(@"C:\folder", Selection.PlaceOf(@"C:\folder", isFolder: true)),
            "drive" => new SelectedItem(@"C:\", Selection.PlaceOf(@"C:\", isFolder: true)),
            "space" => new SelectedItem(@"C:\folder", MenuPlace.DirectoryBackground),
            "desktop" => new SelectedItem(@"C:\Desktop", MenuPlace.DesktopBackground),
            _ => new SelectedItem($@"C:\{kind["file:".Length..]}", MenuPlace.AllFiles),
        }),
    ], kinds.Length);
}
