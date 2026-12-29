using AwesomeAssertions;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>What Windows makes of the keys the app writes.</summary>
public sealed class ClassicMenuTests : IDisposable
{
    private static readonly string File = Path.Combine(Environment.SystemDirectory, "notepad.exe");
    /// <summary>A class that every Windows has. In a test another object takes its place.</summary>
    private static readonly Guid Sharing = new("F81E9010-6EA4-11CE-A7FF-00AA003CA9F6");

    private static readonly RegistryLocation Verbs = new(Hive.CurrentUser, @"Software\Classes\*\shell");

    private readonly TemporaryRegistry _registry = new();

    public ClassicMenuTests() => _registry.Write(new RegistryLocation(Hive.CurrentUser, RegistryLocation.Classes));

    private CommandPlanner Planner => new(_registry);

    /// <summary>The keys of the only submenu.</summary>
    private CommandKey[] Submenu => [new CommandKey(MenuPlace.AllFiles, Verbs.Child(_registry.Read(Verbs)!.SubKeys[0]))];

    private string Menu => ClassicMenu.Of(_registry, File, MenuPlace.AllFiles);

    public void Dispose() => _registry.Dispose();

    [Fact]
    public void Entries_AreShownInTheOrderTheUserGaveThem()
    {
        // Arrange
        Add(new SubmenuDraft(Named("Top"), [Command("b"), new SeparatorDraft(), Command("a"), new SubmenuDraft(Named("In"), [Command("deep")])]), [MenuPlace.AllFiles]);
        var made = Menu;

        // Act
        Make(Planner.MoveEntry(Submenu, 2, 0, NameAt(2), "a"));
        var movedUp = Menu;
        Make(Planner.MoveEntry(Submenu, 0, 3, NameAt(0), "a"));
        var movedToTheEnd = Menu;
        Make(Planner.AddEntry(Submenu, Command("new"), 1));
        var added = Menu;
        Make(Planner.DeleteEntry(Submenu, 2, NameAt(2), ""));

        // Assert
        made.Should().Be("Top(b - a In(deep))");
        movedUp.Should().Be("Top(a b - In(deep))");
        movedToTheEnd.Should().Be("Top(b - In(deep) a)");
        added.Should().Be("Top(b new - In(deep) a)");
        Menu.Should().Be("Top(b new In(deep) a)");
    }

    [Theory]
    [InlineData(".dll, .EXE", true)]
    [InlineData("exe", true)]
    [InlineData(".dll .ex", false)]
    public void CommandForSomeExtensions_IsShownForNoOther(string extensions, bool isShown)
    {
        // Arrange
        Add(Command("b"), [MenuPlace.AllFiles]);

        // Act
        Add(new CommandDraft(new CommandSettings { Name = "a", Line = new CommandLine(File, ""), Files = new FileFilter(FileFilterKind.Extensions, extensions) }), [MenuPlace.AllFiles]);

        // Assert
        Menu.Should().Be(isShown ? "a b" : "b");
    }

    [Fact]
    public void CommandWindowsRunsAsAnAdministrator_KeepsItsName_AndIsMovedAllTheSame()
    {
        // Arrange
        Add(new SubmenuDraft(Named("Top"), []), [MenuPlace.AllFiles]);
        foreach (var name in new[] { "a", "runas", "z" })
            _registry.Write(Submenu[0].Location.Child($@"shell\{name}"), ("MUIVerb", name, Microsoft.Win32.RegistryValueKind.String));

        // Act
        Make(Planner.MoveEntry(Submenu, 0, 1, NameAt(0), "a"));

        // Assert
        Menu.Should().Be("Top(runas a z)");
    }

    [Fact]
    public void Limits_AreThoseOfWindows()
    {
        // Arrange
        var (longest, tooLong) = (new string('я', MenuText.Longest), new string('ю', MenuText.Longest + 1));
        MenuDraft[] entries = [.. Enumerable.Range(1, 12).Select(number => Command($"{number}")), new SubmenuDraft(Named("In"), [.. Enumerable.Range(1, 9).Select(number => Command($"i{number}"))]), Command("last")];
        foreach (var draft in new MenuDraft[] { Command(longest), Command(tooLong), new SubmenuDraft(Named("Top"), entries) })
            Add(draft, [MenuPlace.AllFiles]);

        // Act
        var menu = Menu;

        // Assert
        menu.Should().Contain(longest).And.NotContain(tooLong);
        menu.Should().Contain($"In({string.Join(" ", Enumerable.Range(1, CommandReader.MostEntries - 13).Select(number => $"i{number}"))}))", "the entries inside take the room of those after them");
    }

    [Fact]
    public void EntryThatIsOff_IsLeftOut_AndTakesNoRoom()
    {
        // Arrange
        Add(new SubmenuDraft(Named("Top"), [.. Enumerable.Range(1, CommandReader.MostEntries + 1).Select(number => Command($"e{number:00}"))]), [MenuPlace.AllFiles]);
        var full = Menu;

        // Act
        Make(Planner.SwitchEntry(Submenu, 1, NameAt(1), "e02", isOn: false));
        var without = Menu;
        Make(Planner.SwitchEntry(Submenu, 1, NameAt(1), "e02", isOn: true));

        // Assert
        full.Should().EndWith(" e16)");
        without.Should().StartWith("Top(e01 e03 ").And.EndWith(" e16 e17)");
        Menu.Should().Be(full);
    }

    [Theory]
    [InlineData("LegacyDisable")]
    [InlineData("ProgrammaticAccessOnly")]
    public void OtherMarks_HideACommand_ButNoEntryOfASubmenu(string mark)
    {
        // Arrange
        Add(new SubmenuDraft(Named("Top"), [Command("a"), Command("b")]), [MenuPlace.AllFiles]);
        Add(Command("whole"), [MenuPlace.AllFiles]);
        var command = _registry.Read(Verbs)!.SubKeys.Single(name => name.Contains("whole", StringComparison.Ordinal));
        var submenu = _registry.Read(Verbs)!.SubKeys.Single(name => name != command);
        var entry = Verbs.Child(submenu).Child("shell");

        // Act
        foreach (var key in new[] { Verbs.Child(command), entry.Child(_registry.Read(entry)!.SubKeys[0]) })
            _registry.Write(key, (mark, "", Microsoft.Win32.RegistryValueKind.String));

        // Assert
        Menu.Should().Be("Top(a b)");
    }

    /// <summary>Of the two marks with this number Windows heeds one where its processor is x64, and the other where it is ARM64. A copy may bring either.</summary>
    [Theory]
    [InlineData("HideBasedOnVelocityId")]
    [InlineData("ShowBasedOnVelocityId")]
    public void MarkByFeature_HidesOnOneProcessorOnly_InTheMenuAndInTheSubmenu(string mark)
    {
        // Arrange
        Add(new SubmenuDraft(Named("Top"), [Command("a"), Command("b")]), [MenuPlace.AllFiles]);
        Add(Command("whole"), [MenuPlace.AllFiles]);
        var command = _registry.Read(Verbs)!.SubKeys.Single(name => name.Contains("whole", StringComparison.Ordinal));
        var submenu = Verbs.Child(_registry.Read(Verbs)!.SubKeys.Single(name => name != command));
        var entries = submenu.Child("shell");

        // Act
        foreach (var key in new[] { Verbs.Child(command), entries.Child(_registry.Read(entries)!.SubKeys[0]) })
            _registry.Write(key, (mark, Marks.Feature, Microsoft.Win32.RegistryValueKind.DWord));

        // Assert
        var isShown = mark != Marks.OfFeature;
        Menu.Should().Be(isShown ? "Top(a b) whole" : "Top(b)");
        new CommandReader(_registry, new TextResources(), new WindowsFiles()).ReadSubmenu(new CommandKey(MenuPlace.AllFiles, submenu))!.Entries.Select(entry => entry.IsOn).Should().Equal(isShown, true);
        Menus.ReaderOf(_registry).Read().OwnCommands.Single(item => item.Name == "whole").State.Should().Be(isShown ? MenuItemState.Enabled : MenuItemState.Disabled);
    }

    /// <summary>What makes such a command is a class, and Windows asks that one whether it is there. The app has to read of it what the menu shows, and to turn it off for good.</summary>
    [Theory]
    [InlineData(false, "", true)]
    [InlineData(false, "LegacyDisable", false)]
    [InlineData(false, "ProgrammaticAccessOnly", false)]
    [InlineData(false, "by feature", true)]
    [InlineData(false, "CommandFlags", true)]
    [InlineData(true, "", true)]
    [InlineData(true, "by feature", true)]
    public void MarkOfWhatAClassMakes_HidesIt_OnlyWhereTheAppSaysSo(bool isEntry, string mark, bool isShown)
    {
        // Arrange
        var classId = Sharing;
        var submenu = new CommandKey(MenuPlace.AllFiles, Verbs.Child("Top"));
        var key = isEntry ? submenu.Location.Child(@"shell\Made") : Verbs.Child("Made");
        if (isEntry)
        {
            _registry.Write(submenu.Location, ("MUIVerb", "Top", Microsoft.Win32.RegistryValueKind.String), ("SubCommands", "", Microsoft.Win32.RegistryValueKind.String));
            _registry.Write(submenu.Location.Child(@"shell\Z"), ("MUIVerb", "z", Microsoft.Win32.RegistryValueKind.String));
        }

        Add(Command("a"), [MenuPlace.AllFiles]);
        _registry.Write(key, ("ExplorerCommandHandler", $"{classId:B}", Microsoft.Win32.RegistryValueKind.String));
        if (mark.Length > 0)
            _registry.Write(key, mark switch { "by feature" => (Marks.OfFeature, Marks.Feature, Microsoft.Win32.RegistryValueKind.DWord), "CommandFlags" => (mark, 8, Microsoft.Win32.RegistryValueKind.DWord), _ => (mark, "", Microsoft.Win32.RegistryValueKind.String) });

        // Act
        var before = (Menu: Shown(), IsOn: IsOn());
        Switch(isOn: !isShown);
        var switched = (Menu: Shown(), IsOn: IsOn());
        Switch(isOn: isShown);
        var back = (Menu: Shown(), IsOn: IsOn());

        // Assert
        before.Should().Be((TextWhen(isShown), isShown));
        switched.Should().Be((TextWhen(!isShown), !isShown));
        back.Should().Be(before);

        string TextWhen(bool isThere) => (isEntry, isThere) switch { (true, true) => $"Top({StandInCommand.Text} z) a", (true, false) => "Top(z) a", (_, true) => $"{StandInCommand.Text} a", _ => "a" };

        string Shown()
        {
            var text = "";
            Apartment.Run(() => _ = StandInCommand.Of(classId, () => text = ClassicMenu.Read(_registry, File, MenuPlace.AllFiles), isSubmenu: false));
            return text;
        }

        bool IsOn() => isEntry ? new CommandReader(_registry, new TextResources(), new WindowsFiles()).ReadSubmenu(submenu)!.Entries[0].IsOn
            : ItemOf(Menus.ReaderOf(_registry).Read()).State is not MenuItemState.Disabled;

        MenuItem ItemOf(MenuCatalog catalog) => catalog.Items.Single(item => item is ShellVerb { IsOwn: false });

        void Switch(bool isOn)
        {
            var catalog = Menus.ReaderOf(_registry).Read();
            var planner = Menus.PlannerOf(_registry, catalog);
            Make(isEntry ? Planner.SwitchEntry([submenu], 0, "Made", "", isOn) : isOn ? planner.TurnOn([ItemOf(catalog)], "") : planner.TurnOff([ItemOf(catalog)], ""));
        }
    }

    /// <summary>Why the class is not taken out before the entry has its mark, nor the mark before the class is back.</summary>
    [Fact]
    public void EntryWithNeitherAClassNorAMark_IsShownByTheNameOfItsKey()
    {
        // Arrange
        Add(new SubmenuDraft(Named("Top"), [Command("a")]), [MenuPlace.AllFiles]);

        // Act
        _registry.Write(Submenu[0].Location.Child(@"shell\Windows.Made"), ("ExplorerCommandHandler", $"-{Guid.NewGuid():B}", Microsoft.Win32.RegistryValueKind.String));

        // Assert
        Menu.Should().Be("Top(a &Windows.Made)");
    }

    [Fact]
    public void Ampersands_AreShownOrMark()
    {
        // Arrange
        foreach (var name in new[] { "Copy & paste", "&Відкрити", "R&&D" })
            Add(Command(name), [MenuPlace.AllFiles]);

        // Act
        var menu = Menu;

        // Assert
        menu.Should().ContainAll("Copy && paste", "&Відкрити", "R&&D");
    }

    [Fact]
    public void CommandForTwoPlacesOfOneMenu_IsShownOnce()
    {
        // Arrange
        Add(Command("tool"), [MenuPlace.AllFiles, MenuPlace.AllObjects]);

        // Act
        var menu = ClassicMenu.Of(_registry, File, MenuPlace.AllFiles, MenuPlace.AllObjects);

        // Assert
        menu.Should().Be("tool");
    }

    private static CommandSettings Named(string name) => new() { Name = name };

    private static CommandDraft Command(string name) => new(Named(name) with { Line = new CommandLine(File, "\"%V\"") });

    private string NameAt(int index) => new CommandReader(_registry, new TextResources(), new WindowsFiles()).ReadSubmenu(Submenu[0])!.Entries[index].KeyName;

    private void Add(MenuDraft draft, params IReadOnlyList<MenuPlace> places) =>
        Make(Planner.Add(draft, places, Hive.CurrentUser, CommandPlanner.NewKeyName(draft)));

    private void Make(ChangePlan plan) => new ChangeWriter(_registry).Write(plan.Writes);
}
