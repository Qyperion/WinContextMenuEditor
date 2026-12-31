using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Changes;

/// <summary>Every action on a made-up registry: what it writes, that the catalog then shows it done, and that undoing it leaves
/// the registry as it was, to the byte.</summary>
public class ChangeTests
{
    private const string ClassId = "{ABCDEF01-2222-3333-4444-555555555555}";
    private const string Verb = @"Software\Classes\*\shell\Tool";
    private const string Handlers = @"Software\Classes\Directory\shellex\ContextMenuHandlers";
    private const string Aside = @"Software\Classes\Directory\shellex\-ContextMenuHandlers";

    private readonly FakeSystem _system = new();
    private readonly FakeChangeLog _log = new();

    private FakeRegistry Registry => _system.Registry;

    public static TheoryData<string, string> Actions => new()
    {
        { "command", "off" }, { "command of the user", "off" }, { "command turned off by others", "on" }, { "command", "delete" },
        { "command", "off for all" }, { "command of the user", "off for all" }, { "command turned off for the user", "on" }, { "command turned off for the user", "off for all" }, { "command turned off for the user", "delete" },
        { "separator", "on" },
        { "extension", "off" }, { "extension", "delete" }, { "extension", "block" }, { "extension", "block for all" },
        { "extension", "off for all" }, { "extension turned off for the user", "on" }, { "extension turned off for the user", "off for all" }, { "extension turned off for the user", "delete" }, { "extension turned off for both", "on" },
        { "extension named by its class", "off" }, { "extension named by its class", "delete" },
        { "extension in both hives", "off" }, { "extension in both hives", "off for all" }, { "extension in both hives turned off", "on" }, { "extension moved aside", "on" }, { "extension registered again", "on" },
        { "extension registered again", "off" }, { "extension moved aside and blocked", "on" }, { "extension of a package", "off" }, { "extension of a package", "off for all" },
        { "modern command", "off" }, { "modern command blocked by a wrong name", "off" }, { "modern command", "block for all" }, { "blocked modern command", "on" }, { "modern command", "off for all" },
        { "command of Windows", "off" }, { "hidden command of Windows", "on" },
        { "Share of the modern menu", "off" }, { "Share of the modern menu", "off for all" }, { "Share of the modern menu turned off for the user", "on" }, { "Share of the modern menu turned off for all", "on" },
        { "commands with a switch", "off" }, { "commands with a switch", "on" }, { "commands with a switch nobody has moved", "off" }, { "commands with a switch nobody has moved", "on" },
        { "extension for dragging", "off" }, { "extension for dragging", "off for all" }, { "extension for dragging", "delete" }, { "extension for dragging", "block for all" }, { "extension for dragging moved aside", "on" },
        { "command of a type", "off" }, { "command of a type", "off for all" }, { "command of a program", "off" }, { "command of a program turned off for the user", "on" }, { "extension of a program", "off" }, { "command of a type", "delete" }, { "command of a type", "edit" }, { "command of a type turned off", "on" },
        { "extension of a type", "off" }, { "extension of a type", "delete" }, { "extension of a type", "block for all" }, { "extension of a type moved aside", "on" },
        { "command of a kind", "off" }, { "own command of a type", "off" }, { "own command of a type", "delete" }, { "own command of a type", "edit" },
        { "nothing", "add command to a type" }, { "nothing", "add command to a type for all" }, { "own command", "take to a type" },
        { "nothing", "add command" }, { "nothing", "add submenu" }, { "nothing", "add ready-made" },
        { "command", "edit" }, { "command of the user", "edit" }, { "command turned off by others", "edit" },
        { "own command", "edit" }, { "own command", "change places" }, { "own command", "off" }, { "own command", "delete" },
        { "submenu", "edit" }, { "submenu", "delete" }, { "own submenu", "change places" },
        { "submenu", "add entry" }, { "submenu", "add separator" }, { "submenu", "add submenu inside" }, { "submenu", "add command of Windows" },
        { "submenu", "move entry" }, { "submenu", "move separator" }, { "submenu", "edit entry" }, { "submenu", "delete entry" },
        { "submenu", "delete separator" }, { "submenu", "delete submenu inside" }, { "own submenu", "add entry" }, { "own submenu", "move entry" },
        { "nothing", "add to both menus" }, { "nothing", "add submenu to the modern menu" },
        { "command in both menus", "edit" }, { "command in both menus", "change places" }, { "command in both menus", "off" }, { "command in both menus", "delete" },
        { "command in both menus", "take to the classic menu" }, { "command in the modern menu", "off" }, { "command in the modern menu", "delete" },
        { "command in the modern menu", "edit" }, { "command in the modern menu", "take to both menus" }, { "command in the modern menu", "take to the classic menu" },
        { "commands in the modern menu", "move in the modern menu" }, { "commands in the modern menu", "move back in the modern menu" },
        { "own command", "take to both menus" }, { "own command", "take to the modern menu" }, { "own submenu", "take to both menus" }, { "own submenu", "take to the modern menu" },
        { "submenu in both menus", "add entry" }, { "submenu in both menus", "add separator" }, { "submenu in both menus", "move entry" }, { "submenu in both menus", "edit entry" },
        { "submenu in both menus", "delete entry" }, { "submenu in both menus", "take to the classic menu" }, { "submenu in both menus", "delete" },
        { "submenu", "turn entry off" }, { "own submenu", "turn entry off" }, { "submenu in both menus", "turn entry off" }, { "submenu inside", "turn entry off" },
        { "submenu with an entry turned off", "turn entry on" }, { "submenu in both menus with an entry turned off", "turn entry on" },
        { "submenu made by classes", "turn entry off" }, { "submenu inside made by classes", "turn entry off" }, { "submenu made by classes with an entry turned off", "turn entry on" }, { "submenu inside made by classes with an entry turned off", "turn entry on" },
        { "submenu with an administrator's command", "move entry" }, { "submenu inside", "move entry" },
        { "list of Windows", "add separator" }, { "list of Windows", "add command of Windows" }, { "list of Windows", "move entry" }, { "list of Windows", "delete entry" },
    };

    [Theory]
    [MemberData(nameof(Actions))]
    public void Action_IsShownAsDone_AndUndoneToTheByte(string item, string action)
    {
        // Arrange
        Prepare(item);
        var before = Registry.Snapshot;
        var target = ItemToChange(action);
        var plan = PlanOf(action, target);
        var expected = CommandActions.ExpectedAfter(action, _system);

        // Act
        var change = Runner.Make(plan);
        var after = Registry.Snapshot;
        var shown = ReadCatalog().AllItems.FirstOrDefault(found => found.Name == target.Name && found.GetType() == (target is OwnCommand ? target.Parts[0] : target).GetType() && IsSameState(found));
        var described = CommandActions.Describe(_system);
        var undone = Runner.Run(Runner.Plan(change));

        // Assert
        after.Should().NotBe(before);
        if (expected is null)
            (shown is not null).Should().Be(action is not "delete", "the catalog reads what the action wrote");
        else
            described.Should().Be(expected, "the submenus read what the action wrote");
        Registry.Snapshot.Should().Be(before);
        undone.State.Should().Be(ChangeState.Undone);

        Runner.Run(Runner.Plan(undone)).State.Should().Be(ChangeState.Done);
        Registry.Snapshot.Should().Be(after, "an undone change can be made again");

        bool IsSameState(MenuItem found) => found.State is MenuItemState.Disabled != action is "on" && (action is not "off for all" || !found.CanBeTurnedOffForAll);
    }

    [Theory]
    [MemberData(nameof(Actions))]
    public void Action_IsNoNews_MadeUndoneOrMadeAgain(string item, string action)
    {
        // Arrange
        Prepare(item);
        var news = new MenuNews(_system.Reader, Registry, _system.Files, _log, new FakeSeenMenus(), TimeProvider.System);
        news.Look(waitsForPrograms: false);

        // Act
        var change = Runner.Make(PlanOf(action, ItemToChange(action)));
        var made = news.Look(waitsForPrograms: false);
        var undone = Runner.Run(Runner.Plan(change));
        var back = news.Look(waitsForPrograms: false);
        Runner.Run(Runner.Plan(undone));
        var again = news.Look(waitsForPrograms: false);

        // Assert
        made.News.Concat(back.News).Concat(again.News).Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(Actions))]
    public void WhatTheHelperMakes_ItAlsoUndoes_AndMakesAgain(string item, string action)
    {
        // Arrange
        Registry.Add(new RegistryLocation(Hive.LocalMachine, RegistryLocation.BlockedClasses).Parent!.ToString());
        foreach (var place in MenuPlace.Common.Append(new MenuPlace(FileType.Associations)))
            Registry.Add($@"HKLM\{RegistryLocation.Classes}\{place.ClassKey}"); // Windows has every place
        Prepare(item);
        var plan = PlanOf(action, ItemToChange(action));

        // Act
        var isAllowed = IsAllowed(plan.Writes);
        var undo = Runner.Plan(Runner.Make(plan));
        var isUndoAllowed = IsAllowed(undo.Writes);
        var redo = Runner.Plan(Runner.Run(undo));

        // Assert
        isAllowed.Should().Be(!item.StartsWith("submenu inside", StringComparison.Ordinal) || action.StartsWith("turn entry", StringComparison.Ordinal), "its entries are kept in a key of an app, and may only be shown or not");
        isUndoAllowed.Should().Be(isAllowed);
        IsAllowed(redo.Writes).Should().Be(isAllowed);

        bool IsAllowed(IEnumerable<ChangeWrite> writes) => MenuKeys.Allow(Registry, [.. writes.Where(write => write.IsOfMachine).Cast<RegistryWrite>()]);
    }

    [Theory]
    [MemberData(nameof(Actions))]
    public void Action_ThatFailsAtAnyStep_ChangesNothing(string item, string action)
    {
        // Arrange
        Prepare(item);
        var before = Registry.Snapshot;
        var plan = PlanOf(action, ItemToChange(action));
        var failures = 0;

        // Act
        for (var step = 0; ; step++)
        {
            Registry.FailsAfter = Registry.ChangeCount + step;
            var make = () => Runner.Make(plan);
            if (Record.Exception(make) is not { } exception)
                break;

            // Assert
            failures++;
            exception.Should().BeOfType<UnauthorizedAccessException>();
            Registry.Snapshot.Should().Be(before, "step {0} failed", step);
            _log.Count.Should().Be(0, "nothing was changed");
        }

        failures.Should().BePositive();
    }

    [Theory]
    [MemberData(nameof(Actions))]
    public void Undo_ThatFailsAtAnyStep_LeavesTheChangeMade(string item, string action)
    {
        // Arrange
        Prepare(item);
        var change = Runner.Make(PlanOf(action, ItemToChange(action)));
        var made = Registry.Snapshot;

        // Act
        for (var step = 0; ; step++)
        {
            Registry.FailsAfter = Registry.ChangeCount + step;
            var undo = () => Runner.Run(Runner.Plan(change));
            if (Record.Exception(undo) is null)
                break;

            // Assert
            Registry.Snapshot.Should().Be(made, "step {0} failed", step);
            _log.Only.State.Should().Be(ChangeState.Done);
        }
    }

    [Fact]
    public void ChangeThatCannotBeTakenBack_StaysInTheHistory_AndIsUndoneLater()
    {
        // Arrange
        Prepare("extension in both hives");
        var before = Registry.Snapshot;
        var plan = PlanOf("off", ItemToChange());
        (Registry.FailsAfter, Registry.StaysBroken) = (4, true);

        // Act
        var make = () => Runner.Make(plan);

        // Assert
        make.Should().Throw<IncompleteChangeException>();
        _log.Only.State.Should().Be(ChangeState.Started);
        Registry.Snapshot.Should().NotBe(before);

        Registry.FailsAfter = null;
        Runner.Run(Runner.Plan(_log.Only)).State.Should().Be(ChangeState.Undone);
        Registry.Snapshot.Should().Be(before);
    }

    [Fact]
    public void ChangeThatCannotBeRecorded_IsNotMade()
    {
        // Arrange
        Prepare("command");
        var before = Registry.Snapshot;
        _log.IsBroken = true;

        // Act
        var make = () => Runner.Make(PlanOf("off", ItemToChange()));

        // Assert
        make.Should().Throw<IOException>();
        Registry.Snapshot.Should().Be(before, "it could not be undone");
    }

    [Fact]
    public void FlagsOfACommand_KeepTheirOtherBits()
    {
        // Arrange
        Prepare("separator");

        // Act
        Runner.Make(PlanOf("on", ItemToChange("on")));

        // Assert
        ValueOf($@"HKLM\{Verb}", "CommandFlags").Should().Be(RegistryValue.OfNumber(0x20));
    }

    [Fact]
    public void Rights_AreKept_WhenAKeyIsMovedAndMovedBack()
    {
        // Arrange
        Prepare("extension");
        Registry.WithRights($@"HKLM\{Handlers}\Tool", "O:SY");

        // Act
        var change = Runner.Make(PlanOf("off for all", ItemToChange()));

        // Assert
        Registry.ReadRights(new RegistryLocation(Hive.LocalMachine, $@"{Aside}\Tool")).Should().Be("O:SY");
        Runner.Run(Runner.Plan(change));
        Registry.ReadRights(new RegistryLocation(Hive.LocalMachine, $@"{Handlers}\Tool")).Should().Be("O:SY");
    }

    [Fact]
    public void UndoOverAnotherProgramsChange_NamesTheKey_AndCanBeUndoneItself()
    {
        // Arrange
        Prepare("extension");
        var before = Registry.Snapshot;
        var change = Runner.Make(PlanOf("off for all", ItemToChange()));
        Registry.Add($@"HKLM\{Aside}\Tool", ("Extra", "of another program"));
        var changedByOther = Registry.Snapshot;

        // Act
        var replay = Runner.Plan(change);

        // Assert
        replay.Conflicts.Should().Equal($@"HKLM\{Aside}\Tool");

        var undone = Runner.Run(replay);
        Registry.Snapshot.Should().Be(before);
        Runner.Run(Runner.Plan(undone));
        Registry.Snapshot.Should().Be(changedByOther, "what the undo took away is not lost either");
    }

    [Fact]
    public void UndoOfWhatIsBackAlready_WritesNothing()
    {
        // Arrange
        Prepare("modern command");
        var change = Runner.Make(PlanOf("off", ItemToChange()));
        Registry.DeleteValue(new RegistryLocation(Hive.CurrentUser, RegistryLocation.BlockedClasses), ClassId);

        // Act
        var replay = Runner.Plan(change);

        // Assert
        replay.Conflicts.Should().BeEmpty();
        replay.Writes.OfType<ValueWrite>().Should().BeEmpty();
        Runner.Run(replay).State.Should().Be(ChangeState.Undone);
    }

    [Fact]
    public void UndoOfAnUninstalledItem_LeavesNoKeyBehind()
    {
        // Arrange
        Prepare("command turned off by others");
        var change = Runner.Make(PlanOf("on", ItemToChange("on")));
        foreach (var hive in new[] { Hive.CurrentUser, Hive.LocalMachine })
        {
            foreach (var key in new[] { $@"{Verb}\command", Verb })
                Registry.DeleteKey(new RegistryLocation(hive, key));
        }

        // Act
        var replay = Runner.Plan(change);

        // Assert
        replay.Writes.Should().BeEmpty();
    }

    [Theory]
    [InlineData("command of the user")]
    [InlineData("command in the modern menu")]
    [InlineData("command of Windows")]
    public void ItemThatIsGone_LeavesNoKeyBehind_WhenItIsTurnedOff(string item)
    {
        // Arrange
        Prepare(item);
        var (planner, gone) = (PlannerOf(), ItemToChange());
        Delete(gone.RegisteredIn!);

        // Act
        var plan = planner.TurnOff([gone], gone.Name);

        // Assert
        plan.Writes.Should().BeEmpty();

        void Delete(RegistryLocation key)
        {
            foreach (var name in Registry.Read(key)!.SubKeys)
                Delete(key.Child(name));
            Registry.DeleteKey(key);
        }
    }

    [Theory]
    [InlineData(ChangeKind.TurnOff, true)]
    [InlineData(ChangeKind.TurnOff, false)]
    [InlineData(ChangeKind.TurnOffForAllUsers, true)]
    [InlineData(ChangeKind.TurnOffForAllUsers, false)]
    public void FolderSharedByTwoChanges_StaysUntilTheLastIsUndone(ChangeKind kind, bool isFirstUndoneFirst)
    {
        // Arrange
        Prepare("extension");
        Registry.Add($@"HKLM\{Handlers}\Second", ("", "{ABCDEF01-2222-3333-4444-666666666666}"));
        var before = Registry.Snapshot;
        var items = _system.ReadCatalog().Items;
        var changes = items.Select(item => Runner.Make(PlannerOf().ForSeveral(kind, [item]))).ToList();

        // Act
        if (!isFirstUndoneFirst)
            changes.Reverse();
        foreach (var change in changes)
        {
            var replay = Runner.Plan(change);
            replay.Conflicts.Should().BeEmpty();
            Runner.Run(replay);
        }

        // Assert
        if (isFirstUndoneFirst)
            Registry.Snapshot.Should().Contain(kind is ChangeKind.TurnOff ? $@"HKCU\{Handlers}" : $@"HKLM\{Aside}", "it was made for the first, and nobody can tell that the second no longer needs it");
        else
            Registry.Snapshot.Should().Be(before);
        _system.ReadCatalog().Items.Should().AllSatisfy(item => item.State.Should().Be(MenuItemState.Enabled));
    }

    [Fact]
    public void ItemsOfAnApp_AreChangedAsOne()
    {
        // Arrange
        Prepare("extension");
        Prepare("modern command");
        Prepare("command");
        var before = Registry.Snapshot;
        var items = _system.ReadCatalog().Items;

        // Act
        var change = Runner.Make(PlannerOf().TurnOff(items, "Tool"));

        // Assert
        change.ItemCount.Should().Be(3);
        ReadCatalog().Items.Should().HaveCount(3).And.AllSatisfy(item => item.State.Should().Be(MenuItemState.Disabled));
        PlannerOf().TurnOff(_system.ReadCatalog().Items, "Tool").Writes.Should().BeEmpty("all of them are off");

        Runner.Run(Runner.Plan(change));
        Registry.Snapshot.Should().Be(before);
    }

    [Fact]
    public void BlockedClass_NamesTheOtherItemsItTurnsOff()
    {
        // Arrange
        Prepare("extension");
        Prepare("modern command");
        var command = _system.ReadCatalog().Items.OfType<PackagedCommand>().Single();

        // Act
        var plan = PlannerOf().TurnOff([command], command.Name);

        // Assert
        plan.AlsoAffected.Should().ContainSingle().Which.Should().BeOfType<ShellExtension>();
        plan.NeedsAdministrator.Should().BeFalse();
    }

    [Theory]
    [InlineData("extension", Hive.LocalMachine, ChangeKind.BlockForAllUsers)]
    [InlineData("extension for dragging", Hive.LocalMachine, ChangeKind.BlockForAllUsers)]
    [InlineData("extension of a package", Hive.LocalMachine, ChangeKind.BlockForAllUsers)]
    [InlineData("modern command", Hive.LocalMachine, ChangeKind.BlockForAllUsers)]
    [InlineData("extension", Hive.CurrentUser, ChangeKind.Block)]
    [InlineData("modern command", Hive.CurrentUser, ChangeKind.Block)]
    public void Class_IsBlockedForThoseTheUserSaid_AndNobodyElse(string item, Hive hive, ChangeKind kind)
    {
        // Arrange
        Prepare(item);

        // Act
        var plan = PlannerOf().Block(ItemToChange(), hive);

        // Assert
        (plan.Kind, plan.NeedsAdministrator).Should().Be((kind, hive is Hive.LocalMachine));
        plan.Writes.Cast<RegistryWrite>().Should().AllSatisfy(write => write.Key.Hive.Should().Be(hive));
        var mark = plan.Writes.OfType<ValueWrite>().Should().ContainSingle().Subject;
        (mark.Key.Path, mark.Name).Should().Be((@"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked", ClassId));
    }

    [Theory]
    [InlineData("Other", true)]
    [InlineData("TOOL", false)]
    public void ClassThatTwoAppsShare_IsNotBlockedUnnoticed(string app, bool isOther)
    {
        // Arrange
        Prepare("modern command");
        _system.WithPackage(
            new InstalledPackage { FullName = "Other_1", FamilyName = "Other_abc", DisplayName = app },
            Manifest($"""<FileExplorerContextMenus><ItemType Type="Directory"><Verb Id="Other" Clsid="{ClassId}" /></ItemType></FileExplorerContextMenus>"""));
        var items = _system.ReadCatalog().Items.OfType<PackagedCommand>().ToList();

        // Act
        var one = PlannerOf().TurnOff([items[0]], items[0].Name);
        var both = PlannerOf().TurnOff(items, "Tool");

        // Assert
        one.AlsoAffected.Should().ContainSingle().Which.Owner.Name.Should().Be(app);
        one.ReachesOtherApps.Should().Be(isOther);
        both.ReachesOtherApps.Should().BeFalse("the user has asked for both");
    }

    [Theory]
    [InlineData("modern command", "off", true)]
    [InlineData("modern command", "block for all", true)]
    [InlineData("blocked modern command", "on", true)]
    [InlineData("extension", "block", true)]
    [InlineData("extension", "off", false)]
    [InlineData("command", "off", false)]
    public void ChangeOfTheBlockedClasses_IsSeenOnlyAfterARestartOfExplorer(string item, string action, bool needsRestart)
    {
        // Arrange
        Prepare(item);

        // Act
        var change = Runner.Make(PlanOf(action, ItemToChange(action)));

        // Assert
        change.NeedsExplorerRestart.Should().Be(needsRestart);
        Runner.Run(Runner.Plan(change)).NeedsExplorerRestart.Should().Be(needsRestart, "it takes one to see it undone, too");
    }

    [Fact]
    public void ItemWithAPartNobodyMayRead_IsNotDeleted()
    {
        // Arrange
        Prepare("command");
        _system.WithFile(@"%ProgramFiles%\tool.exe");
        var item = ItemToChange();
        Registry.Deny($@"HKLM\{Verb}\command");

        // Act
        var delete = () => PlannerOf().ForSeveral(ChangeKind.Delete, [item]);

        // Assert
        delete.Should().Throw<UnauthorizedAccessException>("it could not be brought back");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MenuThatOpensFirst_IsSwitchedAndBack(bool hasMarkOfOthers)
    {
        // Arrange
        const string other = @"HKCU\Software\Classes\CLSID\{51668040-5e31-4023-bbe3-149163bd80f1}";
        Registry.Add(@"HKCU\Software\Classes");
        var modern = Registry.Snapshot;
        if (hasMarkOfOthers)
            Registry.Add($@"{other}\InprocServer32", ("", ""));
        var before = Registry.Snapshot;
        var menu = new FirstMenu(Registry);

        // Act
        var change = Runner.Make(menu.Open(MenuKind.Classic));

        // Assert
        menu.Current.Should().Be(MenuKind.Classic);
        Runner.Run(Runner.Plan(change));
        Registry.Snapshot.Should().Be(before);

        Runner.Make(menu.Open(MenuKind.Classic));
        Runner.Make(menu.Open(MenuKind.Modern));
        menu.Current.Should().Be(MenuKind.Modern);
        Registry.Snapshot.Replace("\nHKCU\\Software\\Classes\\CLSID  ", "", StringComparison.Ordinal).Should().Be(modern, "the marks of other programs go too");
    }

    [Theory]
    [InlineData("{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}", null, MenuKind.Classic)]
    [InlineData("{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}", "DefaultState", MenuKind.Modern)]
    [InlineData("{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}", "Preferences", MenuKind.Modern)]
    [InlineData("{51668040-5e31-4023-bbe3-149163bd80f1}", null, MenuKind.Modern)]
    [InlineData("{51668040-5e31-4023-bbe3-149163bd80f1}", "DefaultState", MenuKind.Classic)]
    [InlineData("{51668040-5e31-4023-bbe3-149163bd80f1}", "Preferences", MenuKind.Classic)]
    public void MenuThatOpensFirst_IsReadFromTheClassOfTheMenuThatIsThere(string takenAway, string? writtenByTheNewerMenu, MenuKind expected)
    {
        // Arrange
        const string settings = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\ContextMenu";
        Registry.Add($@"HKCU\Software\Classes\CLSID\{takenAway}\InprocServer32", ("", ""));
        if (writtenByTheNewerMenu is not null)
            Registry.Add($@"{settings}\{writtenByTheNewerMenu}", ("CustomizeMenuTipSessionCount", 1));
        var menu = new FirstMenu(Registry);

        // Act & Assert
        menu.Current.Should().Be(expected);
        Runner.Make(menu.Open(MenuKind.Classic));
        menu.Current.Should().Be(MenuKind.Classic);
        Runner.Make(menu.Open(MenuKind.Modern));
        menu.Current.Should().Be(MenuKind.Modern);
    }

    [Theory]
    [InlineData(true, false, true, false, true)] // as the advice on the net was, until the menu came that can be arranged
    [InlineData(true, false, false, false, false)] // it still works there
    [InlineData(true, true, true, false, false)]
    [InlineData(false, true, true, false, false)]
    [InlineData(false, false, true, false, false)]
    [InlineData(true, false, true, true, false)] // StartAllBack opens the classic menu all the same
    public void ClassicMenu_IsLost_WhenOnlyTheOlderModernMenuIsTakenAway(bool isOlderTakenAway, bool isNewerTakenAway, bool isNewerThere, bool hasStartAllBack, bool isLost)
    {
        // Arrange
        Registry.Add(@"HKCU\Software\Classes");
        if (isOlderTakenAway)
            Registry.Add(@"HKCU\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", ("", ""));
        if (isNewerTakenAway)
            Registry.Add(@"HKCU\Software\Classes\CLSID\{51668040-5e31-4023-bbe3-149163bd80f1}\InprocServer32", ("", ""));
        if (isNewerThere)
            Registry.Add(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\ContextMenu\DefaultState", ("CustomizeMenuTipSessionCount", 1));
        if (hasStartAllBack)
            Registry.Add(@"HKLM\Software\Microsoft\Windows\CurrentVersion\Uninstall\StartAllBack", ("DisplayName", "StartAllBack"));
        var (menu, before) = (new FirstMenu(Registry), Registry.Snapshot);

        // Act & Assert
        menu.IsClassicLost.Should().Be(isLost);
        foreach (var chosen in new[] { MenuKind.Classic, MenuKind.Modern })
        {
            if (menu.Open(chosen) is not { Writes.Count: > 0 } plan)
                continue;

            var made = Runner.Make(plan);
            menu.IsClassicLost.Should().BeFalse("the user has chosen");
            Runner.Run(Runner.Plan(made));
            menu.IsClassicLost.Should().Be(isLost);
            Registry.Snapshot.Should().Be(before);
        }
    }

    [Theory]
    [InlineData("HKLM", null, null, true)] // as it is installed
    [InlineData("HKCU", null, null, true)]
    [InlineData("HKLM", 1, 0, true)]
    [InlineData("HKLM", 0, null, false)]
    [InlineData("HKLM", null, 1, false)]
    [InlineData(null, 1, null, false)] // its settings stay when it is removed
    public void StartAllBack_OpensTheClassicMenu_UntilItIsToldNotTo(string? installedIn, int? classicMenus, int? disabled, bool isClassic)
    {
        // Arrange
        Registry.Add(@"HKCU\Software\Classes").Add(@"HKCU\Software\StartIsBack", ("FrameStyle", 1));
        if (installedIn is not null)
            Registry.Add($@"{installedIn}\Software\Microsoft\Windows\CurrentVersion\Uninstall\StartAllBack", ("DisplayName", "StartAllBack"));
        if (classicMenus is { } menus)
            Registry.Add(@"HKCU\Software\StartIsBack", ("NoXAMLMenus", menus));
        if (disabled is { } off)
            Registry.Add(@"HKCU\Software\StartIsBack", ("Disabled", off));
        var menu = new FirstMenu(Registry);

        // Act
        Runner.Make(menu.Open(MenuKind.Classic));
        var registered = menu.Current;
        Runner.Make(menu.Open(MenuKind.Modern));

        // Assert
        registered.Should().Be(MenuKind.Classic);
        menu.IsSetByStartAllBack.Should().Be(isClassic);
        menu.Current.Should().Be(isClassic ? MenuKind.Classic : MenuKind.Modern, "the registration makes no difference to StartAllBack");
    }

    private ChangeRunner Runner => new(Registry, _system.Files, new ChangeWriter(Registry, _system.Files), new ChangeWriter(Registry), _log, TimeProvider.System);

    private ChangePlanner PlannerOf() => _system.PlannerOf(ReadCatalog());

    private MenuCatalog ReadCatalog() => _system.ReadCatalog(new CatalogScope(new FileType(".txt")));

    /// <summary>The first of the prepared items that is not yet what the action makes of it.</summary>
    private MenuItem ItemToChange(string action = "off")
    {
        var catalog = ReadCatalog();
        var items = catalog.AllItems.Where(item => item.CanBeSwitched).ToList();
        return action is "on" or "off" or "off for all" or "block" or "block for all" or "delete"
            ? catalog.WholeOf(items.Find(item => item.State is MenuItemState.Disabled == action is "on") ?? items[0])
            : items is [var first, ..] ? catalog.WholeOf(first) : TestItems.Verb("None");
    }

    private ChangePlan PlanOf(string action, MenuItem item) => action switch
    {
        "on" => PlannerOf().TurnOn([item], item.Name),
        "off" => PlannerOf().TurnOff([item], item.Name),
        "off for all" => PlannerOf().ForSeveral(ChangeKind.TurnOffForAllUsers, [item]),
        "delete" => PlannerOf().ForSeveral(ChangeKind.Delete, [item]),
        "block" => PlannerOf().Block(item, Hive.CurrentUser),
        "block for all" => PlannerOf().Block(item, Hive.LocalMachine),
        _ => CommandActions.PlanOf(action, PlannerOf().Commands, item, _system),
    };

    private RegistryValue? ValueOf(string key, string name) =>
        Registry.Read(new RegistryLocation(key.StartsWith("HKLM", StringComparison.Ordinal) ? Hive.LocalMachine : Hive.CurrentUser, key[5..]))?.Values.GetValueOrDefault(name);

    private void Prepare(string item)
    {
        var expandable = RegistryValue.OfText(@"%ProgramFiles%\tool.exe ""%1""", RegistryValueType.ExpandableText);
        var odd = new RegistryValue((RegistryValueType)0x20000, [1, 2, 3]);
        Registry.Add(@"HKCU\Software").Add(@"HKLM\Software");
        switch (item)
        {
            case "command":
                Registry.Add($@"HKLM\{Verb}", ("", "Tool"), ("Odd", odd)).Add($@"HKLM\{Verb}\command", ("", expandable));
                break;
            case "command of the user":
                Registry.Add($@"HKCU\{Verb}", ("", "Tool")).Add($@"HKCU\{Verb}\command", ("", expandable));
                break;
            case "command turned off by others":
                Registry.Add($@"HKLM\{Verb}", ("", "Tool"), ("legacydisable", odd), ("ProgrammaticAccessOnly", ""), ("CommandFlags", 0x28))
                    .Add($@"HKLM\{Verb}\command", ("", expandable))
                    .Add($@"HKCU\{Verb}", ("HideBasedOnVelocityId", 0x639bc8), ("LegacyDisable", "")).Add($@"HKCU\{Verb}\command");
                break;
            case "command turned off for the user":
                Prepare("command");
                Registry.Add($@"HKCU\{Verb}", ("ProgrammaticAccessOnly", ""));
                break;
            case "separator":
                Registry.Add($@"HKLM\{Verb}", ("CommandFlags", 0x28)).Add($@"HKLM\{Verb}\command", ("", expandable));
                break;
            case "command of Windows":
                Registry.Add(StoreScenes.ShareWith, (StoreScenes.Handler, StoreScenes.ShareWithClass), ("Odd", odd));
                break;
            case "hidden command of Windows":
                Registry.Add(StoreScenes.ShareWith, (StoreScenes.Handler, $"-{StoreScenes.ShareWithClass}"), (StoreScenes.Mark, StoreScenes.Hidden), ("Odd", odd));
                break;
            case "Share of the modern menu":
                Registry.Add(StoreScenes.Share, (StoreScenes.Handler, StoreScenes.ShareClass)).Add($@"HKLM\{StoreScenes.Sharing}", ("", StoreScenes.ShareClass), ("Odd", odd));
                break;
            case "Share of the modern menu turned off for the user":
                Prepare("Share of the modern menu");
                Registry.Add($@"HKCU\{StoreScenes.Sharing}", ("", $"-{StoreScenes.ShareClass}"));
                break;
            case "Share of the modern menu turned off for all":
                Registry.Add(StoreScenes.Share, (StoreScenes.Handler, StoreScenes.ShareClass)).Add($@"HKLM\{StoreScenes.SharingAside}", ("", StoreScenes.ShareClass), ("Odd", odd)).Add($@"HKLM\{StoreScenes.Key($@"HKLM\{StoreScenes.Sharing}").Parent!.Path}");
                break;
            case "commands with a switch":
                Registry.Add($@"{ArrangedScenes.User}\verbs\sendto", ("Enabled", 0)).Add($@"{ArrangedScenes.User}\verbs\copyaspath", ("Enabled", 2)).Add($@"{ArrangedScenes.Folder}\DefaultState\extensions");
                break;
            case "commands with a switch nobody has moved":
                Registry.Add($@"{ArrangedScenes.Folder}\DefaultState\extensions");
                break;
            case "extension of a package" or "modern command" or "modern command blocked by a wrong name" or "blocked modern command":
                PreparePackage(item, odd);
                break;
            case var type when type.Contains(" of a ", StringComparison.Ordinal):
                PrepareType(type, expandable, odd);
                break;
            case var extension when extension.StartsWith("extension", StringComparison.Ordinal):
                PrepareExtension(extension, expandable, odd);
                break;
            default:
                CommandActions.Prepare(item, Registry);
                break;
        }
    }

    private void PrepareExtension(string item, RegistryValue expandable, RegistryValue odd)
    {
        switch (item)
        {
            case "extension":
                Registry.Add($@"HKLM\{Handlers}\Tool", ("", ClassId), ("Odd", odd)).Add($@"HKLM\{Handlers}\Tool\Inner", ("Path", expandable));
                break;
            case "extension turned off for the user":
                Prepare("extension");
                Registry.Add($@"HKCU\{Handlers}\Tool", ("", $"-{ClassId}"));
                break;
            case "extension turned off for both":
                Prepare("extension moved aside");
                Registry.Add($@"HKCU\{Handlers}\Tool", ("", ""));
                break;
            case "extension named by its class":
                Registry.Add($@"HKLM\{Handlers}\{ClassId}", ("", "Tool"), ("Odd", odd));
                break;
            case "extension in both hives turned off":
                Prepare("extension");
                Registry.Add($@"HKCU\{Handlers}\Tool", ("", $"-{ClassId}")).Add($@"HKCU\{Aside}\Tool", ("", ClassId), ("Mine", 1));
                break;
            case "extension for dragging" or "extension for dragging moved aside":
                Registry.Add($@"HKLM\Software\Classes\Folder\shellex\{(item.EndsWith("aside", StringComparison.Ordinal) ? "-" : "")}DragDropHandlers\Tool", ("", ClassId), ("Odd", odd));
                break;
            case "extension in both hives":
                Registry.Add($@"HKLM\{Handlers}\Tool", ("", ClassId)).Add($@"HKCU\{Handlers}\Tool", ("", ClassId), ("Mine", 1));
                break;
            case "extension moved aside":
                Registry.Add($@"HKLM\{Aside}\Tool", ("", ClassId), ("Odd", odd)).Add($@"HKLM\{Handlers}");
                break;
            case "extension registered again":
                Registry.Add($@"HKLM\{Aside}\Tool", ("", ClassId), ("Version", 1)).Add($@"HKLM\{Handlers}\Tool", ("", ClassId), ("Version", 2));
                break;
            case "extension moved aside and blocked":
                Registry.Add($@"HKLM\{Aside}\Tool", ("", ClassId)).Add($@"HKLM\{RegistryLocation.BlockedClasses}", (ClassId, 1))
                    .Add($@"HKCU\{RegistryLocation.BlockedClasses}", (ClassId.ToLowerInvariant(), "MEGA"));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(item), item, message: null);
        }
    }

    private void PreparePackage(string item, RegistryValue odd)
    {
        switch (item)
        {
            case "extension of a package":
                _system.WithPackage(Package, Manifest($"""<FileExplorerClassicContextMenuHandler><ExtensionHandler Type="*" Clsid="{ClassId}" /></FileExplorerClassicContextMenuHandler>"""));
                break;
            case "modern command":
                _system.WithPackage(Package, Manifest($"""<FileExplorerContextMenus><ItemType Type="*"><Verb Id="Tool" Clsid="{ClassId}" /></ItemType></FileExplorerContextMenus>"""));
                break;
            case "modern command blocked by a wrong name":
                Prepare("modern command");
                Registry.Add($@"HKCU\{RegistryLocation.BlockedClasses}", (ClassId.Trim('{', '}'), ""));
                break;
            case "blocked modern command":
                Prepare("modern command");
                Registry.Add($@"HKLM\{RegistryLocation.BlockedClasses}", (ClassId, odd), ("{ABCDEF01-2222-3333-4444-666666666666}", "")).Add($@"HKCU\{RegistryLocation.BlockedClasses}", (ClassId, ""));
                break;
        }
    }

    private void PrepareType(string item, RegistryValue expandable, RegistryValue odd)
    {
        _system.WithFileType(".txt", "Text", "text");
        switch (item)
        {
            case "command of a type":
                Registry.Add(@"HKLM\Software\Classes\.txt", ("", "Text"));
                Registry.Add(@"HKLM\Software\Classes\Text\shell\open\command", ("", expandable)).Add(@"HKLM\Software\Classes\Text\shell\print", ("", "Tool"), ("Odd", odd)).Add(@"HKLM\Software\Classes\Text\shell\print\command", ("", expandable));
                break;
            case "command of a type turned off":
                PrepareType("command of a type", expandable, odd);
                Registry.Add(@"HKLM\Software\Classes\Text\shell\print", ("LegacyDisable", ""), ("CommandFlags", 0x28));
                break;
            case "command of a kind":
                Registry.Add(@"HKLM\Software\Classes\Text\shell\open").Add(@"HKLM\Software\Classes\SystemFileAssociations\text\shell\edit", ("", "Tool"), ("DelegateExecute", ClassId)).Add(@"HKLM\Software\Classes\SystemFileAssociations\text\shell\edit\command", ("", expandable));
                break;
            case "extension of a type":
                Registry.Add(@"HKLM\Software\Classes\Text\shellex\ContextMenuHandlers\Tool", ("", ClassId), ("Odd", odd));
                break;
            case "extension of a type moved aside":
                Registry.Add(@"HKLM\Software\Classes\SystemFileAssociations\.txt\shellex\-ContextMenuHandlers\Tool", ("", ClassId), ("Odd", odd));
                break;
            case "command of a program" or "command of a program turned off for the user":
                _system.WithFileType(".txt", "batfile");
                Registry.Add(@"HKLM\Software\Classes\.txt", ("", "batfile")).Add(@"HKLM\Software\Classes\batfile\shell\open\command", ("", expandable)).Add(@"HKLM\Software\Classes\batfile\shell\print", ("", "Tool")).Add(@"HKLM\Software\Classes\batfile\shell\print\command", ("", expandable));
                if (item.EndsWith("user", StringComparison.Ordinal))
                    Registry.Add(@"HKCU\Software\Classes\batfile\shell\print", ("LegacyDisable", ""));
                break;
            case "extension of a program":
                _system.WithFileType(".txt", "batfile");
                Registry.Add(@"HKLM\Software\Classes\batfile\shellex\ContextMenuHandlers\Tool", ("", ClassId));
                break;
            case "own command of a type":
                Registry.Add($@"HKLM\Software\Classes\SystemFileAssociations\.txt\shell\{OwnCommand.KeyPrefix}Tool", ("MUIVerb", "Tool"), ("NeverDefault", ""), ("Odd", odd))
                    .Add($@"HKLM\Software\Classes\SystemFileAssociations\.txt\shell\{OwnCommand.KeyPrefix}Tool\command", ("", "\"C:\\Tools\\tool.exe\" \"%1\""));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(item), item, message: null);
        }
    }

    private static InstalledPackage Package { get; } = new() { FullName = "Tool_1", FamilyName = "Tool_abc", DisplayName = "Tool" };

    private static string Manifest(string menu) => $"<Package>{menu}</Package>";
}
