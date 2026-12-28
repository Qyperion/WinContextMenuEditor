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

/// <summary>The same done to many items at once: one change, one record, one way back.</summary>
public class SeveralItemsTests
{
    private const string OfAll = @"HKLM\Software\Classes";
    private const string OfUser = @"HKCU\Software\Classes";
    private const string ClassId = "{ABCDEF01-2222-3333-4444-555555555555}";

    private readonly FakeSystem _system = new();
    private readonly FakeChangeLog _log = new();

    public SeveralItemsTests() => _system.WithFile(@"C:\tool.exe", new FileDetails("Tool", null, null)).Registry.Add(@"HKCU\Software").Add(@"HKLM\Software");

    private FakeRegistry Registry => _system.Registry;

    private ChangeRunner Runner => new(Registry, _system.Files, new ChangeWriter(Registry, _system.Files), new ChangeWriter(Registry), _log, TimeProvider.System);

    public static TheoryData<ChangeKind> Kinds => [ChangeKind.TurnOff, ChangeKind.TurnOffForAllUsers, ChangeKind.TurnOn, ChangeKind.Delete];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void ItemsOfEveryMenu_AreChangedAsOne_AndUndoneToTheByte(ChangeKind kind)
    {
        // Arrange
        AddItemsOfEveryMenu();
        var (before, items) = (Snapshot(), Items());

        // Act
        var plan = Planner().ForSeveral(kind, items);
        var change = Runner.Make(plan);
        var after = Snapshot();
        var left = Items();

        // Assert
        plan.LeftAlone.Should().BeEmpty();
        plan.Items.Should().HaveCount(items.Count(item => kind is ChangeKind.Delete || item.State is MenuItemState.Disabled == kind is ChangeKind.TurnOn)).And.HaveCountGreaterThan(5);
        plan.NeedsAdministrator.Should().Be(kind is not ChangeKind.TurnOff, "nothing of that is only for this user");
        _log.Only.ItemCount.Should().Be(plan.Items.Count);
        if (kind is ChangeKind.Delete)
            left.Should().BeEmpty();
        else
            left.Should().HaveSameCount(items).And.AllSatisfy(item => item.State.Should().Be(kind is ChangeKind.TurnOn ? MenuItemState.Enabled : MenuItemState.Disabled));

        Runner.Run(Runner.Plan(change));
        Snapshot().Should().Be(before);
        Runner.Run(Runner.Plan(_log.Only));
        Snapshot().Should().Be(after, "it can be made again");
        _log.Count.Should().Be(1);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void WhatTheUserDidToSeveral_IsNoNews(ChangeKind kind)
    {
        // Arrange
        AddItemsOfEveryMenu();
        var news = new MenuNews(_system.Reader, Registry, _system.Files, _log, new FakeSeenMenus(), TimeProvider.System);
        news.Look(waitsForPrograms: false);

        // Act
        var change = Runner.Make(Planner().ForSeveral(kind, Items()));
        var made = news.Look(waitsForPrograms: false);
        Runner.Run(Runner.Plan(change));
        var undone = news.Look(waitsForPrograms: false);

        // Assert
        made.News.Concat(undone.News).Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void ChangeThatFailsAtAnyStep_LeavesAllOfThemAsTheyWere(ChangeKind kind)
    {
        // Arrange
        AddItemsOfEveryMenu();
        var (before, plan) = (Snapshot(), Planner().ForSeveral(kind, Items()));
        var failures = 0;

        // Act
        for (var step = 0; ; step++)
        {
            Registry.FailsAfter = Registry.ChangeCount + step;
            if (Record.Exception(() => Runner.Make(plan)) is null)
                break;

            // Assert
            failures++;
            Snapshot().Should().Be(before, "step {0} failed", step);
            _log.Count.Should().Be(0);
        }

        failures.Should().BeGreaterThan(5);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void HelperTakesAllOfThem_InOneRequest(ChangeKind kind)
    {
        // Arrange
        Registry.Add($@"HKLM\{RegistryLocation.BlockedClasses}");
        AddItemsOfEveryMenu();

        // Act
        var writes = Planner().ForSeveral(kind, Items()).Writes.Where(write => write.IsOfMachine).Cast<RegistryWrite>().ToList();

        // Assert
        (writes.Count > 0).Should().Be(kind is not ChangeKind.TurnOff, "it is not asked for what is turned off for the user alone");
        MenuKeys.Allow(Registry, writes).Should().BeTrue();
    }

    [Fact]
    public void ItemThatCannotBeChanged_IsNamed_AndKeepsNoOtherFromIt()
    {
        // Arrange
        AddVerb($@"{OfAll}\*", "Good");
        AddVerb($@"{OfAll}\*", "Second");
        AddVerb($@"{OfAll}\*", "Unreadable");
        AddVerb($@"{OfAll}\Text", "open");
        AddVerb($@"{OfAll}\Text", "Deep");
        Registry.Add($@"{OfAll}\Text\shell\Deep\shell\In\command", ("DelegateExecute", ClassId)); // the helper would not put it back
        _system.WithFileType(".txt", "Text").Registry.Add($@"{OfAll}\.txt");
        _system.WithPackage(new InstalledPackage { FullName = "P_1", FamilyName = "P", DisplayName = "Packaged" }, PackageWith("<Verb Id=\"Modern\" Clsid=\"" + ClassId + "\" />"));
        var catalog = Read();
        Registry.Deny($@"{OfAll}\*\shell\Unreadable\command");

        // Act
        var plan = _system.PlannerOf(catalog).ForSeveral(ChangeKind.Delete, [.. catalog.AllItems]);

        // Assert
        plan.Items.Select(item => item.Name).Should().Equal("Good", "Second");
        plan.LeftAlone.Select(item => item.Name).Should().BeEquivalentTo("Unreadable", "open", "Deep", "Modern");
        plan.ItemCount.Should().Be(2, "the history tells of what was done");
        plan.Writes.Should().HaveCount(2);
    }

    [Fact]
    public void LockedItemsOfAnApp_AreNeitherChangedNorCounted()
    {
        // Arrange
        foreach (var name in new[] { "open", "play", "enqueue" })
            AddVerb($@"{OfAll}\Film", name);
        _system.WithFileType(".mp4", "Film").Registry.Add($@"{OfAll}\.mp4");
        var catalog = Read();

        // Act
        var app = CatalogPage.OfSameApp(catalog, catalog.ItemsOfTypes[0], hasTypes: true);
        var plan = _system.PlannerOf(catalog).ForSeveral(ChangeKind.TurnOff, app, "Tool");

        // Assert
        app.Should().HaveCount(3);
        CatalogPage.OfSameApp(catalog, catalog.ItemsOfTypes[0], hasTypes: false).Should().BeEmpty();
        (plan.Subject, plan.ItemCount).Should().Be(("Tool", 2));
        plan.LeftAlone.Should().ContainSingle().Which.Name.Should().Be("open");
    }

    [Fact]
    public void ItemsThatShareAKeyOrAClass_AreWrittenOnce()
    {
        // Arrange
        Registry.Add($@"HKLM\{RegistryLocation.BlockedClasses}");
        AddVerb($@"{OfAll}\*", "Both");
        AddVerb($@"{OfUser}\*", "Both");
        foreach (var hive in new[] { OfAll, OfUser })
            Registry.Add($@"{hive}\*\shellex\ContextMenuHandlers\Menu", ("", ClassId));
        foreach (var package in new[] { "P", "Q" })
            _system.WithPackage(new InstalledPackage { FullName = $"{package}_1", FamilyName = package, DisplayName = package }, PackageWith("<Verb Id=\"Modern\" Clsid=\"" + ClassId + "\" />"));

        // Act
        var (plan, forAll) = (Planner().ForSeveral(ChangeKind.TurnOff, Items()), Planner().ForSeveral(ChangeKind.TurnOffForAllUsers, Items()));

        // Assert
        plan.Items.Should().HaveCount(6);
        plan.Writes.OfType<ValueWrite>().Select(write => write.Name).Should().BeEquivalentTo("ProgrammaticAccessOnly", ClassId, "");
        plan.Writes.OfType<KeyWrite>().Where(write => write.After is { IsEmpty: false }).Should().ContainSingle("what the user has of the extension is put aside, and a mark takes its place");
        forAll.Items.Should().HaveCount(6);
        forAll.Writes.OfType<ValueWrite>().Select(write => (write.Name, write.IsOfMachine)).Should().BeEquivalentTo([("ProgrammaticAccessOnly", true), (ClassId, true)]);
        forAll.Writes.OfType<KeyWrite>().Where(write => write.After is { IsEmpty: false }).Should().HaveCount(2, "each half of an extension moves");
    }

    [Fact]
    public void ProgramAndItsOwnCommands_AreDeletedOnce_ThoughOneKeyHoldsBoth()
    {
        // The user has chosen it for these files, and nobody but them can take that back.
        Registry.Add(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.pic\UserChoice", ("ProgId", @"Applications\gone.exe"));
        // Arrange
        AddVerb($@"{OfUser}\Applications\gone.exe", "view", @"C:\gone.exe");
        AddVerb($@"{OfUser}\Applications\gone.exe", "edit", @"C:\gone.exe");
        _system.WithFileType(".pic", @"Applications\gone.exe").Registry.Add($@"{OfAll}\.pic");
        var before = Snapshot();
        var catalog = Read();
        var leftovers = CatalogPage.OfLeftovers(catalog, hasTypes: true).Groups.Single().Items;

        foreach (var items in new[] { leftovers, [.. leftovers.Reverse()] })
        {
            // Act
            var plan = _system.PlannerOf(catalog).ForSeveral(ChangeKind.Delete, items);
            var change = Runner.Make(plan);

            // Assert
            plan.LeftAlone.Should().BeEmpty("what opens the files is in the key of the program");
            plan.ItemCount.Should().Be(3);
            CatalogPage.OfLeftovers(Read(), hasTypes: true).Count.Should().Be(0);
            Runner.Run(Runner.Plan(change));
            Snapshot().Should().Be(before);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ProgramThatADoubleClickNeeds_IsNotDeleted_ThoughItMayBeTurnedOff(bool isRegistered)
    {
        // Arrange
        foreach (var name in new[] { "tool.exe", "other.exe" })
            AddVerb($@"{OfUser}\Applications\{name}", "open");
        _system.WithFileType(".pic", @"Applications\TOOL.exe").Registry
            .Add(isRegistered ? $@"{OfAll}\.pic" : @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.pic\UserChoice");
        List<MenuItem> programs = [.. Items().Where(item => item is OpenWithItem)];

        // Act
        var (all, one, off) = (Planner().ForSeveral(ChangeKind.Delete, programs), Planner().ForSeveral(ChangeKind.Delete, [programs[0]]), Planner().ForSeveral(ChangeKind.TurnOff, programs));

        // Assert
        all.Items.Should().ContainSingle().Which.Should().BeOfType<OpenWithItem>().Which.Key.Name.Should().Be("other.exe");
        all.Writes.Should().ContainSingle();
        all.LeftAlone.Should().Equal(programs[0]);
        one.LeftAlone.Should().Equal(programs[0]);
        one.Writes.Should().BeEmpty();
        (all.KeepsDoubleClick, one.KeepsDoubleClick, off.KeepsDoubleClick).Should().Be((true, true, false));
        off.Items.Should().HaveCount(2);
    }

    [Fact]
    public void ItemWithoutWhichADoubleClickWouldDoSomethingElse_IsLeftAlone()
    {
        // Arrange
        AddVerb($@"{OfUser}\*", "Tool");
        AddVerb($@"{OfUser}\picfile", "add");
        AddVerb($@"{OfUser}\picfile", "view");
        AddVerb($@"{OfUser}\SystemFileAssociations\.pic", "zoom"); // what a double-click does now
        _system.WithFileType(".pic", "picfile").Registry.Add($@"{OfUser}\picfile\shell\add", ("NeverDefault", "")).Add($@"{OfUser}\.pic", ("", "picfile"));
        List<MenuItem> items = [.. Items().Where(item => item.RegisteredIn is { Name: "Tool" or "add" })];
        items.Should().HaveCount(2);

        // Act
        var plan = Planner().ForSeveral(ChangeKind.TurnOff, items);

        // Assert
        plan.Items.Should().ContainSingle().Which.RegisteredIn!.Name.Should().Be("Tool");
        plan.LeftAlone.Should().ContainSingle();
        plan.KeepsDoubleClick.Should().BeTrue();
        Runner.Make(plan);
        var alone = () => Runner.Make(Planner().ForSeveral(ChangeKind.TurnOff, [items.Single(item => item.RegisteredIn!.Name == "add")]));
        alone.Should().Throw<DoubleClickException>("Windows would run the other command of the type then");
    }

    /// <summary>Another program has turned off what a double-click did. As long as it is there Windows goes by the names of the class, and without it by others.</summary>
    [Theory]
    [InlineData("zoom", "zoom! view", "zoom", false)] // the class would have no command to open its files by
    [InlineData("zoom, view", "zoom! view", "zoom", true)]
    [InlineData("", "open! view", "open", true)]
    [InlineData("", "add view", "add", false)] // which is told never to be it, and Windows looks for no other
    [InlineData("", "open add", "add", true)]
    public void CommandThatIsOff_IsDeleted_OnlyWhereADoubleClickStaysTheSame(string named, string commands, string deleted, bool isDeleted)
    {
        // Arrange
        AddVerb($@"{OfUser}\*", "Tool");
        AddVerb($@"{OfUser}\SystemFileAssociations\.pic", "show"); // what a double-click does where the class has nothing for it
        AddPictures(named, commands);
        var before = Snapshot();
        List<MenuItem> items = [.. Items().Where(item => item.RegisteredIn!.Name is var name && (name == "Tool" || name == deleted))];
        items.Should().HaveCount(2).And.AllSatisfy(item => item.CanBeDeleted.Should().BeTrue());

        // Act
        var (several, one) = (Planner().ForSeveral(ChangeKind.Delete, items), Planner().ForSeveral(ChangeKind.Delete, [items[1]]));
        var writes = new WriteList(Registry);
        writes.Delete(items[1].RegisteredIn!);
        var byForce = () => Runner.Make(new ChangePlan(ChangeKind.Delete, "", [items[1]], writes.Writes, AlsoAffected: []));

        // Assert
        several.Items.Select(item => item.RegisteredIn!.Name).Should().Equal(isDeleted ? ["Tool", deleted] : ["Tool"]);
        several.LeftAlone.Should().Equal(isDeleted ? [] : [items[1]]);
        one.Items.Should().HaveCount(isDeleted ? 1 : 0);
        one.Writes.Should().HaveCount(isDeleted ? 1 : 0, "nobody is asked first about what is not done");
        (several.KeepsDoubleClick, one.KeepsDoubleClick).Should().Be((!isDeleted, !isDeleted));
        if (isDeleted)
        {
            byForce.Should().NotThrow();
            return;
        }

        byForce.Should().Throw<DoubleClickException>();
        Snapshot().Should().Be(before);
    }

    [Fact]
    public void CommandsThatCanEachBeDeletedAlone_AreNotAllDeletedTogether_WhenADoubleClickWouldChange()
    {
        // Arrange
        AddVerb($@"{OfUser}\*", "Tool");
        AddPictures("zoom, turn", "zoom! turn! view");
        List<MenuItem> items = [.. Items().Where(item => item.RegisteredIn!.Name is "Tool" or "zoom" or "turn")];

        // Act
        var alone = items.Select(item => Planner().ForSeveral(ChangeKind.Delete, [item]).Items.Count);
        var plan = Planner().ForSeveral(ChangeKind.Delete, items);

        // Assert
        alone.Should().Equal(1, 1, 1);
        plan.Items.Select(item => item.RegisteredIn!.Name).Should().HaveCount(2).And.Contain("Tool");
        plan.LeftAlone.Should().ContainSingle();
        plan.KeepsDoubleClick.Should().BeTrue();
        Runner.Invoking(runner => runner.Make(plan)).Should().NotThrow();
    }

    [Fact]
    public void WhatWorksAgain_IsNotDeletedWithTheLeftovers()
    {
        // Arrange
        AddVerb($@"{OfAll}\*", "Gone", @"C:\gone.exe");
        foreach (var name in new[] { "Play", "Enqueue" })
            AddVerb($@"{OfAll}\Directory", name, @"C:\player.exe");
        AddVerb($@"{OfUser}\*", "Away", @"D:\away.exe");
        AddVerb($@"{OfUser}\*", "Denied", @"C:\denied.exe");
        AddVerb($@"{OfUser}\*", "Deleted", @"C:\deleted.exe");
        AddVerb($@"{OfUser}\*", $"{OwnCommand.KeyPrefix}Mine", @"C:\mine.exe");
        var leftovers = CatalogPage.OfLeftovers(Read(), hasTypes: true).Groups.SelectMany(group => group.Items).ToList();

        // Act
        _system.WithFile(@"C:\player.exe").WithFile(@"C:\mine.exe").WithMissing(@"D:\away.exe", MissingFile.OutOfReach);
        Registry.Deny($@"{OfUser}\*\shell\Denied\command");
        DeleteVerb($@"{OfUser}\*", "Deleted");
        var plan = Planner().ForSeveral(ChangeKind.Delete, leftovers);

        // Assert
        leftovers.Should().HaveCount(7);
        plan.Items.Select(item => item.Name).Should().Equal("Gone");
        plan.Writes.Should().ContainSingle();
        plan.CameBack.Select(item => item.Name).Should().BeEquivalentTo("Play", "Enqueue", $"{OwnCommand.KeyPrefix}Mine");
        plan.LeftAlone.Select(item => item.Name).Should().BeEquivalentTo(["Away", "Denied"], "nobody can tell of these now");
    }

    [Fact]
    public void WhatWorksAgain_IsDeletedWhenTheUserAsksForItAsItIs()
    {
        // Arrange
        AddVerb($@"{OfUser}\*", "Play", @"C:\player.exe");
        var leftover = Items().Single();
        _system.WithFile(@"C:\player.exe");

        // Act
        var (first, second) = (Planner().ForSeveral(ChangeKind.Delete, [leftover]), Planner().ForSeveral(ChangeKind.Delete, Items()));

        // Assert
        first.Writes.Should().BeEmpty();
        first.CameBack.Should().Equal(leftover);
        second.Writes.Should().ContainSingle();
    }

    [Fact]
    public void HalfForAllUsersThatWorks_StaysWhenTheDeadOneOfTheUserGoes()
    {
        // Arrange
        AddVerb($@"{OfAll}\Directory", "Shared");
        AddVerb($@"{OfUser}\Directory", "Shared", @"C:\gone.exe");
        var leftovers = CatalogPage.OfLeftovers(Read(), hasTypes: false).Groups.SelectMany(group => group.Items).ToList();

        // Act
        Runner.Make(Planner().ForSeveral(ChangeKind.Delete, leftovers));

        // Assert
        var left = Items().Should().ContainSingle().Which.Should().BeOfType<ShellVerb>().Which;
        (left.Key.Hive, left.Problems.Count).Should().Be((Hive.LocalMachine, 0));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void ItemThatIsGoneOrChangedByNow_IsNotCounted(ChangeKind kind)
    {
        // Arrange
        foreach (var name in new[] { "Alpha", "Beta", "Gamma" })
        {
            AddVerb($@"{OfUser}\*", name);
            if (kind is ChangeKind.TurnOn)
                Registry.Add($@"{OfUser}\*\shell\{name}", ("LegacyDisable", ""));
        }

        var catalog = Read();
        DeleteVerb($@"{OfUser}\*", "Beta");

        // Act
        var several = _system.PlannerOf(catalog).ForSeveral(kind, catalog.Items);
        var one = _system.PlannerOf(catalog).ForSeveral(kind, [catalog.Items.Single(item => item.Name == "Beta")]);

        // Assert
        several.Items.Select(item => item.Name).Should().Equal("Alpha", "Gamma");
        several.ItemCount.Should().Be(2);
        several.LeftAlone.Should().BeEmpty("it is as it was wanted");
        one.Writes.Should().BeEmpty();
    }

    /// <summary>What decides whether the user is asked about the items or about the keys of one.</summary>
    [Theory]
    [InlineData(ChangeKind.TurnOff, true)]
    [InlineData(ChangeKind.TurnOffForAllUsers, true)]
    [InlineData(ChangeKind.TurnOffAgain, true)]
    [InlineData(ChangeKind.Delete, true)]
    [InlineData(ChangeKind.Restore, false)] // a file says what is written
    public void ChangeOfSeveralItems_IsKnownForOne(ChangeKind kind, bool isOfSeveral)
    {
        // Arrange
        AddVerb($@"{OfAll}\*", "OfAll");
        AddVerb($@"{OfUser}\*", "OfUser");
        var plan = kind is ChangeKind.TurnOffAgain ? Planner().TurnOffAgain(Items()) : Planner().ForSeveral(kind is ChangeKind.Restore ? ChangeKind.TurnOff : kind, Items());

        // Act & Assert
        plan.IsForAllInPart.Should().Be(kind is ChangeKind.TurnOffForAllUsers or ChangeKind.Delete, "one of them is only this user's");
        (plan with { Kind = kind }).IsOfSeveral.Should().Be(isOfSeveral);
        (plan with { Kind = kind, Items = [plan.Items[0]] }).IsOfSeveral.Should().BeFalse();
    }

    [Fact]
    public void ChangeForAllUsersInPart_SaysSo()
    {
        // Arrange
        AddVerb($@"{OfAll}\*", "OfAll");
        AddVerb($@"{OfUser}\*", "OfUser");
        var items = Items();

        // Act
        var (both, ofAll, ofUser) = (PlanFor(items), PlanFor([.. items.Where(item => item.Name == "OfAll")]), PlanFor([.. items.Where(item => item.Name == "OfUser")]));

        // Assert
        (both.NeedsAdministrator, both.IsForAllInPart).Should().Be((true, true));
        (ofAll.NeedsAdministrator, ofAll.IsForAllInPart).Should().Be((true, false));
        (ofUser.NeedsAdministrator, ofUser.IsForAllInPart).Should().Be((false, false));

        ChangePlan PlanFor(IReadOnlyList<MenuItem> some) => Planner().ForSeveral(ChangeKind.Delete, some);
    }

    [Fact]
    public void WhatIsOffAlready_IsLeftOut_AndASingleItemKeepsItsName()
    {
        // Arrange
        AddVerb($@"{OfUser}\*", "On");
        AddVerb($@"{OfUser}\*", "Off");
        Registry.Add($@"{OfUser}\*\shell\Off", ("LegacyDisable", ""));

        // Act
        var off = Planner().ForSeveral(ChangeKind.TurnOff, Items(), "Tool");
        var on = Planner().ForSeveral(ChangeKind.TurnOn, Items());
        var none = Planner().ForSeveral(ChangeKind.TurnOn, [.. Items().Where(item => item.Name == "On")]);

        // Assert
        (off.Subject, off.ItemCount, off.ToKeep(Guid.Empty, default).ItemNames).Should().Be(("On", 1, null));
        on.Subject.Should().Be("Off");
        none.Writes.Should().BeEmpty();
        none.LeftAlone.Should().BeEmpty("it is what it should be");
    }

    [Fact]
    public void PickedItems_HaveNamesInTheHistory_EachOnce()
    {
        // Arrange
        AddVerb($@"{OfUser}\*", "Play");
        AddVerb($@"{OfUser}\Directory", "Play");
        AddVerb($@"{OfUser}\Directory", "Scan");

        // Act
        Runner.Make(Planner().ForSeveral(ChangeKind.TurnOff, Items()));

        // Assert
        (_log.Only.Subject, _log.Only.ItemCount).Should().Be(("", 3));
        _log.Only.ItemNames.Should().Equal("Play", "Scan");
    }

    [Fact]
    public void CommandOfTheUser_IsChangedAsAWhole_WhicheverPartsArePicked()
    {
        // Arrange
        foreach (var place in new[] { "*", "Directory" })
            Registry.Add($@"{OfUser}\{place}\shell\{OwnCommand.KeyPrefix}Mine", ("MUIVerb", "Mine")).Add($@"{OfUser}\{place}\shell\{OwnCommand.KeyPrefix}Mine\command", ("", @"C:\tool.exe"));
        AddVerb($@"{OfUser}\*", "Other");
        var catalog = Read();
        List<MenuItem> parts = [.. catalog.Items.Where(item => item.Places.Contains(MenuPlace.AllFiles))];

        // Act
        var plan = _system.PlannerOf(catalog).ForSeveral(ChangeKind.Delete, parts);

        // Assert
        plan.ItemCount.Should().Be(2);
        Runner.Make(plan);
        Items().Should().BeEmpty();
    }

    [Fact]
    public void ItemsOfNew_AreTakenOutOfAKeptOrder_AndPutBackWhereTheyWere()
    {
        // Arrange
        SpecialMenuActions.KeptOrder(_system);
        var before = Snapshot();
        var items = Read().Items.Where(item => item is NewFileItem { Extension: ".txt" or ".rar" }).ToList();

        // Act
        var change = Runner.Make(Planner().ForSeveral(ChangeKind.TurnOff, items));
        var order = Read().NewFiles;
        Runner.Run(Runner.Plan(change));

        // Assert
        order.IsKept.Should().BeTrue();
        order.Extensions.Should().Equal(".zip", "Folder");
        Snapshot().Should().Be(before);
    }

    private static string PackageWith(string verbs) => $"""<Package><FileExplorerContextMenus><ItemType Type="*">{verbs}</ItemType></FileExplorerContextMenus></Package>""";

    /// <summary>Items that are on and items that are off, of all menus that can be changed whole.</summary>
    private void AddItemsOfEveryMenu()
    {
        foreach (var hive in new[] { OfAll, OfUser })
        {
            foreach (var isOff in new[] { false, true })
            {
                var name = isOff ? "Off" : "On";
                AddVerb($@"{hive}\*", name + hive[..4]);
                AddVerb($@"{hive}\SystemFileAssociations\.txt", name);
                Registry.Add($@"{hive}\Directory\shellex\{(isOff ? "-" : "")}ContextMenuHandlers\{name}", ("", ClassId));
                if (isOff)
                {
                    Registry.Add($@"{hive}\*\shell\{name}{hive[..4]}", ("LegacyDisable", ""));
                    Registry.Add($@"{hive}\SystemFileAssociations\.txt\shell\{name}", ("ProgrammaticAccessOnly", ""));
                }
            }
        }

        Registry.Add($@"{OfUser}\.new", ("", "New")).Add($@"{OfUser}\.new\ShellNew", ("NullFile", "")).Add($@"{OfUser}\.old", ("", "New")).Add($@"{OfUser}\.old\-ShellNew", ("NullFile", "")).Add($@"{OfUser}\New", ("", "Paper"));
        _system.Files.Add(@"SendTo\Shown.lnk", FakeShortcuts.Text(@"C:\tool.exe")).Add(@"SendTo\Hidden.lnk", FakeShortcuts.Text(@"C:\tool.exe"), FileAttributes.Hidden | FileAttributes.Archive)
            .Add(@"WinX\Group1\1 - Shown.lnk", FakeShortcuts.Text(@"C:\tool.exe", isForWinX: true)).Add(@"WinX\Group1\2 - Next.lnk", FakeShortcuts.Text(@"C:\tool.exe", "2", isForWinX: true))
            .Add(@"WinX\Group1\3 - Aside.lnk.off", FakeShortcuts.Text(@"C:\tool.exe", "3", isForWinX: true));
        AddVerb($@"{OfUser}\Applications\tool.exe", "view");
        _system.WithFileType(".txt", "Text");
    }

    /// <summary>A class of files, and what it names as the command of a double-click.</summary>
    /// <param name="commands">With an exclamation mark for one that is off. One called "add" is told never to be that command.</param>
    private void AddPictures(string named, string commands)
    {
        _system.WithFileType(".pic", "picfile").Registry.Add($@"{OfUser}\.pic", ("", "picfile")).Add($@"{OfUser}\picfile\shell", named.Length > 0 ? [("", named)] : []);
        foreach (var command in commands.Split(' '))
        {
            var name = command.TrimEnd('!');
            AddVerb($@"{OfUser}\picfile", name);
            Registry.Add($@"{OfUser}\picfile\shell\{name}", [.. command == name ? Array.Empty<(string, object)>() : [("LegacyDisable", "")], .. name == "add" ? [("NeverDefault", "")] : Array.Empty<(string, object)>()]);
        }
    }

    private void AddVerb(string place, string name, string program = @"C:\tool.exe") => Registry.Add($@"{place}\shell\{name}\command", ("", $"\"{program}\" \"%1\""));

    private void DeleteVerb(string place, string name)
    {
        var writes = new WriteList(Registry);
        writes.Delete(new RegistryLocation(place.StartsWith("HKLM", StringComparison.Ordinal) ? Hive.LocalMachine : Hive.CurrentUser, $@"{place[5..]}\shell\{name}"));
        new ChangeWriter(Registry).Write(writes.Writes);
    }

    private MenuCatalog Read() => _system.ReadCatalog(new CatalogScope(HasAllTypes: true));

    private List<MenuItem> Items() => [.. Read().AllItems];

    private ChangePlanner Planner() => _system.PlannerOf(Read());

    private string Snapshot() => $"{Registry.Snapshot}\n{_system.Files.Snapshot}";
}
