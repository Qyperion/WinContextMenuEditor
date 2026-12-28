using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.FileMenus;

public class FileMenuTests
{
    private readonly FakeSystem _system = new();

    /// <summary>The items in the order of the menu, those that are turned off in parentheses, and a line between the groups.</summary>
    private string SendTo => TextOf(CatalogPage.OfSendTo(_system.ReadCatalog(), hidesTurnedOff: false) is var page
        // In the order of no language: that of the page is the user's.
        ? page with { Groups = [new MenuGroup(MenuKind.SendTo, [.. page.Groups.Single().Items.OrderBy(item => item.Name, StringComparer.Ordinal)])] } : null!);

    private string WinX => TextOf(CatalogPage.OfWinX(_system.ReadCatalog(), hidesTurnedOff: false));

    [Theory]
    [InlineData("send to: turn off", "(Hidden), (Mail), Papers, Tool")]
    [InlineData("send to: turn on", "Hidden, Mail, Papers, Tool")]
    [InlineData("send to: delete", "(Hidden), Mail, Papers")]
    [InlineData("send to: add", "(Hidden), Mail, Papers, Tool, Tool")]
    [InlineData("send to: add with letters no file has", "(Hidden), Mail, Papers, Tool, Куди: сюди?")]
    [InlineData("send to: edit", "(Hidden), Mail, Papers, Renamed")]
    [InlineData("send to: start as administrator", "(Hidden), Mail, Papers, Tool as administrator")]
    [InlineData("send to: rename to another case", "(Hidden), Mail, Papers, TOOL")]
    [InlineData("send to: rename one of Windows", "(Hidden), Papers, Tool, Пошта")]
    [InlineData("send to: bring back", "Archive, Documents, (Hidden), Post, Tool")]
    public void SendTo_IsAsTheUserLeftIt(string action, string expected)
    {
        // Act
        Make(action);

        // Assert
        SendTo.Should().Be(expected);
    }

    [Theory]
    [InlineData(MenuFolder.SendTo, 0, 5)]
    [InlineData(MenuFolder.WinX, 4, 0)]
    public void FolderThatCannotBeRead_IsAGap_AndHidesNothingElse(MenuFolder folder, int inSendTo, int inWinX)
    {
        // Arrange
        SpecialMenuActions.SendTo(_system);
        SpecialMenuActions.WinX(_system);
        _system.Files.DenyFolder(folder);

        // Act
        var catalog = _system.ReadCatalog();

        // Assert
        catalog.Items.Count(item => item is SendToItem).Should().Be(inSendTo);
        catalog.Items.Count(item => item is WinXItem).Should().Be(inWinX);
        catalog.Gaps.Should().ContainSingle(gap => gap.Kind == ReadProblemKind.FolderUnreadable && gap.Detail.StartsWith(folder.ToString(), StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("win+x: turn off", "Tool, (Off), (Search), Run - Desktop")]
    [InlineData("win+x: turn on", "Tool, Off, Search, Run - Desktop")]
    [InlineData("win+x: delete", "Tool, (Off), Run - Desktop")]
    [InlineData("win+x: add", "Мій, Tool, (Off), Search, Run - Desktop")]
    [InlineData("win+x: add to a new group", "My - Tool, (Off), Search, Run - Desktop")]
    [InlineData("win+x: edit", "Renamed, (Off), Search, Run - Desktop")]
    [InlineData("win+x: add as administrator", "Мій as administrator, Tool, (Off), Search, Run - Desktop")]
    [InlineData("win+x: start without the rights", "Tool, (Off), Search, Run - Desktop")]
    [InlineData("win+x: move up", "Tool, (Off), Run, Search - Desktop")]
    [InlineData("win+x: move over one that is off", "(Off), Search, Tool, Run - Desktop")]
    [InlineData("win+x: move to the next group", "Tool, (Off), Search - Run, Desktop")]
    [InlineData("win+x: bring back", "Tool, (Off), Mine, Search, Run - Desktop")]
    public void WinX_IsAsTheUserLeftIt_AndWindowsTakesAllOfIt(string action, string expected)
    {
        // Act
        var plan = Make(action);

        // Assert
        WinX.Should().Be(expected);
        _system.ReadCatalog().Items.Should().AllSatisfy(item => item.Problems.Should().BeEmpty());
        new Change(Guid.Empty, default, plan.Kind, "", 1, ChangeState.Done, plan.Writes).NeedsExplorerRestart.Should().BeFalse("the menu is made anew each time it opens");
    }

    [Fact]
    public void ItemOfWinX_KeepsItsPlaceAndTheNamesOfTheOthers_WhenItIsMoved()
    {
        // Act
        Make("win+x: move up");

        // Assert
        _system.Files.FilesIn(MenuFolder.WinX, "Group2").Should().BeEquivalentTo("1 - Search.lnk", "2 - Run.lnk", "3 - Off.lnk.off", "4 - Tool.lnk", "desktop.ini");
        _system.Files.TextOf(@"WinX\Group2\desktop.ini").Should().Contain("1 - Search.lnk=@shell32.dll,-2").And.Contain("2 - Run.lnk=@shell32.dll,-1").And.NotContain("1 - Run.lnk");
    }

    [Fact]
    public void GroupWithoutNames_GetsNoFileForThem_WhenAnItemIsDeleted()
    {
        // Arrange
        _system.WithFile(@"C:\tool.exe").Files.Add(@"WinX\Group1\1 - Tool.lnk", FakeShortcuts.Text(@"C:\tool.exe", isForWinX: true));

        // Act
        Run(_system.PlannerOf(_system.ReadCatalog()).ForSeveral(ChangeKind.Delete, [SpecialMenuActions.Named(_system, "Tool")]));

        // Assert
        _system.Files.FilesIn(MenuFolder.WinX, "Group1").Should().BeEmpty();
    }

    [Fact]
    public void Group_IsNumberedAnew_WhenTheNumbersRunOut()
    {
        // Arrange
        for (var number = 1; number <= 9; number++)
            _system.Files.Add($@"WinX\Group1\{number} - Item{number}.lnk", FakeShortcuts.Text(@"C:\tool.exe", $"{number}", isForWinX: true));
        _system.WithFile(@"C:\tool.exe");

        // Act
        Run(_system.PlannerOf(_system.ReadCatalog()).WinX.Add(new ShortcutSettings("Last", @"C:\tool.exe", "", ""), "Group1"));

        // Assert
        WinX.Should().Be("Last, Item9, Item8, Item7, Item6, Item5, Item4, Item3, Item2, Item1");
        _system.Files.FilesIn(MenuFolder.WinX, "Group1").Should().Contain("10 - Last.lnk").And.Contain("01 - Item1.lnk");
    }

    [Fact]
    public void Items_MoveFromTheTopToTheBottomOfTheWholeMenu()
    {
        // Arrange
        SpecialMenuActions.WinX(_system);
        var planner = _system.PlannerOf(_system.ReadCatalog()).WinX;

        // Act & Assert
        planner.CanMove(Item("Tool"), -1).Should().BeFalse("it is the first of the menu");
        planner.CanMove(Item("Tool"), 1).Should().BeTrue();
        planner.CanMove(Item("Run"), 1).Should().BeTrue("there is another group below");
        planner.CanMove(Item("Desktop"), 1).Should().BeFalse();
        planner.CanMove(Item("Off"), 1).Should().BeFalse("it is not in the menu");
        planner.Groups.Should().Equal("Group2", "Group1");

        WinXItem Item(string name) => (WinXItem)SpecialMenuActions.Named(_system, name);
    }

    [Fact]
    public void Item_TellsWhatItLeadsTo_AndWhatIsWrongWithIt()
    {
        // Arrange
        SpecialMenuActions.WinX(_system);
        _system.Files.Add(@"WinX\Group1\2 - Copied.lnk", FakeShortcuts.Text(@"C:\gone.exe", "-x")).Deny(@"SendTo\Big.exe").Add(@"SendTo\Desktop.ini", "").Add(@"SendTo\Plain.txt", "text");

        // Act
        var items = _system.ReadCatalog().Items;

        // Assert
        var copied = items.OfType<WinXItem>().Single(item => item.Name == "Copied");
        (copied.Target, copied.Arguments, copied.IsOfWindows).Should().Be((@"C:\gone.exe", "-x", false));
        copied.Problems.Select(problem => problem.Kind).Should().Equal(ReadProblemKind.FileMissing, ReadProblemKind.NotForWinX);
        items.OfType<WinXItem>().Where(item => item.IsOfWindows).Select(item => item.Name).Should().Equal("Search", "Run", "Desktop");
        items.OfType<SendToItem>().Select(item => (item.Name, item.Lock)).Should().BeEquivalentTo(new[] { ("Big", ItemLock.TooLarge), ("Plain", (ItemLock?)null) });
        items.OfType<SendToItem>().Should().AllSatisfy(item => item.IsShortcutToFile.Should().BeFalse());
    }

    [Theory]
    [InlineData("My search", true, false)]
    [InlineData("My search", false, true)]
    [InlineData("Search", true, true)]
    public void ToolOfWindows_ThatIsAddedOnceMore_IsTheUsersOwn(string name, bool asAdministrator, bool asAdministratorAfter)
    {
        // Arrange
        SpecialMenuActions.WinX(_system);
        Run(Planner().Add(new ShortcutSettings(name, @"C:\explorer.exe", "search", "") { AsAdministrator = asAdministrator }, "Group2"));
        var added = Own();

        // Act
        Run(Planner().Edit(added, ShortcutSettings.Of(added) with { Name = "Mine", AsAdministrator = asAdministratorAfter }));
        Run(Planner().BringBackDefaults());

        // Assert
        (added.Name, added.AsAdministrator).Should().Be((name, asAdministrator));
        WinX.Should().Be($"Mine{(asAdministratorAfter ? " as administrator" : "")}, Tool, (Off), Search, Run - Desktop");

        WinXPlanner Planner() => _system.PlannerOf(_system.ReadCatalog()).WinX;
        WinXItem Own() => _system.ReadCatalog().Items.OfType<WinXItem>().Single(item => item is { IsOfWindows: false, Target: @"C:\explorer.exe" });
    }

    [Fact]
    public void Shortcut_KeepsStartingAsAdministrator_WhateverElseIsChanged()
    {
        // Arrange
        SpecialMenuActions.WinXAsAdministrator(_system);
        var before = Settings();

        // Act
        Edit(before with { Name = "Renamed", Arguments = "--new", Icon = @"C:\a.ico,1" });

        // Assert
        before.AsAdministrator.Should().BeTrue();
        Settings().Should().Be(new ShortcutSettings("Renamed", @"C:\tool.exe", "--new", @"C:\a.ico,1") { AsAdministrator = true });

        // Act & Assert
        Edit(Settings() with { File = @"C:\notes.txt" });
        Settings().AsAdministrator.Should().BeFalse("a document is opened without these rights");
        _system.Files.TextOf(@"WinX\Group2\4 - Tool.lnk").Should().Be(FakeShortcuts.Text(@"C:\notes.txt", "--new", @"C:\a.ico,1", isForWinX: true), "a program that takes its place later would get them");

        ShortcutSettings Settings() => ShortcutSettings.Of(Item());
        void Edit(ShortcutSettings after) => Run(_system.PlannerOf(_system.ReadCatalog()).WinX.Edit(Item(), after));
        WinXItem Item() => _system.ReadCatalog().Items.OfType<WinXItem>().Single(item => item.File.Name == "4 - Tool.lnk");
    }

    [Theory]
    [InlineData(@"C:\tool.exe", true)]
    [InlineData(@"C:\Мої файли\TOOL.CMD", true)]
    [InlineData("compmgmt.msc", true)]
    [InlineData(@"C:\notes.txt", false)]
    [InlineData(@"C:\tool.exe\", false)]
    [InlineData(@"C:\setup.msi", false)]
    [InlineData("Some.App!Id", false)]
    [InlineData("", false)]
    public void OnlyWhatWindowsCanStartSo_IsOfferedAsAdministrator(string file, bool expected)
    {
        // Arrange
        _system.Files.Add(@"SendTo\Any.lnk", FakeShortcuts.Text(file, asAdministrator: true));

        // Act & Assert
        ShortcutSettings.CanStartAsAdministrator(file).Should().Be(expected);
        if (file.Contains('\\', StringComparison.Ordinal))
            _system.ReadCatalog().Items.OfType<SendToItem>().Single().AsAdministrator.Should().Be(expected, "Windows passes over the wish of any other shortcut");
    }

    /// <summary>With the names of files Windows gives a batch file to cmd in such a way that a part of a name is run.</summary>
    [Fact]
    public void BatchFile_IsNotSentFilesAsAnAdministrator_UnlessItWasSoBefore()
    {
        // Arrange
        var script = new ShortcutSettings("Script", @"C:\Tools\run.bat", "", "") { AsAdministrator = true };
        _system.Files.Add(@"SendTo\Old.lnk", FakeShortcuts.Text(@"C:\Tools\old.cmd", asAdministrator: true));

        // Act
        Run(_system.PlannerOf(_system.ReadCatalog()).SendTo.Add(script));
        Run(_system.PlannerOf(_system.ReadCatalog()).SendTo.Add(script with { Name = "Program", File = @"C:\Tools\run.exe" }));
        Edit("Old", settings => settings with { Arguments = "-x" });
        var old = Item("Old").AsAdministrator;
        Edit("Old", settings => settings with { File = script.File });

        // Assert
        Item("Script").AsAdministrator.Should().BeFalse();
        Item("Program").AsAdministrator.Should().BeTrue();
        old.Should().BeTrue("nobody takes away silently what the user has set");
        Item("Old").AsAdministrator.Should().BeFalse();

        SendToItem Item(string name) => _system.ReadCatalog().Items.OfType<SendToItem>().Single(item => item.Name == name);
        void Edit(string name, Func<ShortcutSettings, ShortcutSettings> change) => Run(_system.PlannerOf(_system.ReadCatalog()).SendTo.Edit(Item(name), change(ShortcutSettings.Of(Item(name)))));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AppOfTheStore_StartsAsItsShortcutAsks(bool asAdministrator)
    {
        // Arrange
        _system.Files.Add(@"WinX\Group1\1 - Terminal.lnk", FakeShortcuts.Text("Some.Terminal!App", isForWinX: true, asAdministrator: asAdministrator));

        // Act & Assert
        _system.ReadCatalog().Items.OfType<WinXItem>().Single().Should().Match<WinXItem>(item => item.AsAdministrator == asAdministrator && !item.IsShortcutToFile);
    }

    [Theory]
    [InlineData("%1", @"C:\Windows\mmc.exe")]
    [InlineData(@"C:\icons.dll,3", @"C:\icons.dll")]
    public void FileWithoutAnIconOfItsOwn_HasThatOfItsTypeOrOfTheProgramThatOpensIt(string iconOfType, string expected)
    {
        // Arrange
        _system.WithFile(@"C:\disks.msc").WithFile(@"C:\Windows\mmc.exe").WithFile(@"C:\icons.dll");
        _system.Registry.Add(@"HKLM\Software\Classes\.msc", ("", "mscfile"))
            .Add(@"HKLM\Software\Classes\mscfile\DefaultIcon", ("", iconOfType))
            .Add(@"HKLM\Software\Classes\mscfile\shell\open\command", ("", @"C:\Windows\mmc.exe ""%1"" %*"));
        _system.Files.Add(@"WinX\Group1\1 - Disks.lnk", FakeShortcuts.Text(@"C:\disks.msc", isForWinX: true));

        // Act
        var item = _system.ReadCatalog().Items.OfType<WinXItem>().Single();

        // Assert
        item.Icon!.File.Should().Be(expected);
    }

    private static string TextOf(CatalogPage page) => string.Join(" - ", page.Groups.Select(group =>
        string.Join(", ", group.Items.Select(item => item.State is MenuItemState.Disabled ? $"({item.Name})" : item is FileItem { AsAdministrator: true } ? $"{item.Name} as administrator" : item.Name))));

    private ChangePlan Make(string action)
    {
        var (prepare, plan) = SpecialMenuActions.All[action];
        prepare(_system);
        var made = plan(_system.PlannerOf(_system.ReadCatalog()), _system);
        Run(made);
        return made;
    }

    private void Run(ChangePlan plan) => new ChangeWriter(_system.Registry, _system.Files).Write(plan.Writes);
}
