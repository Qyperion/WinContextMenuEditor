using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Catalog;

public class SystemCommandTests
{
    private const string OtherClass = "{ABCDEF01-2222-3333-4444-555555555555}";

    private readonly FakeSystem _system = new FakeSystem().WithStoreCommands();
    private readonly FakeChangeLog _log = new();

    public SystemCommandTests() => _system.Registry.Add(@"HKCU\Software").Add(@"HKLM\Software\Microsoft\Windows\CurrentVersion\Explorer\CommandStore\shell\Windows.delete");

    private ChangeRunner Runner => new(_system.Registry, _system.Files, new ChangeWriter(_system.Registry, _system.Files), new ChangeWriter(_system.Registry), _log, TimeProvider.System);

    [Fact]
    public void CommandsOfTheStore_AreInTheModernMenuOfFiles()
    {
        // Act
        var items = _system.ReadCatalog().Items.OfType<SystemCommand>().ToList();

        // Assert
        items.Select(item => item.Name).Should().Equal(["Share", "Share with", "Send to My Phone"], "other commands of the store are not known to be in the menu");
        items.Select(item => (item.ClassOfCode, item.NeedsAdministrator, item.CanBeTurnedOffForAll)).Should().Equal(
            (new Guid(StoreScenes.ShareClass), false, true), (new Guid(StoreScenes.ShareWithClass), true, false), (new Guid(StoreScenes.SendToMyPhoneClass), true, false));
        items.Should().AllSatisfy(item =>
        {
            (item.Menu, item.State, item.CanBeSwitched, item.Owner.IsWindows, item.MayBeBlocked).Should().Be((MenuKind.Modern, MenuItemState.Enabled, true, true, false));
            item.Targets.Should().Equal(ClickTarget.Files);
            item.NarrowedPlaces.Should().Equal([MenuPlace.AllFiles], "the extension that brings Share is there for folders too, but only in the classic menu");
        });
    }

    /// <summary>The suggestions speak the language of the app. One of them is about both commands for sharing, and has the name of only one.</summary>
    [Fact]
    public void CommandOfTheStore_IsFoundByItsNameInTheLanguageOfTheApp()
    {
        // Arrange
        _system.TextOf = id => id switch { "Share" => "Поділитися", "SendToMyPhone" => "Надіслати на мій телефон", _ => null };

        // Act
        var items = _system.ReadCatalog().Items.OfType<SystemCommand>();

        // Assert
        items.Select(item => (item.Name, item.OtherName)).Should().Equal(("Share", "Поділитися"), ("Share with", null), ("Send to My Phone", "Надіслати на мій телефон"));
    }

    [Fact]
    public void Share_IsNotInTheModernMenu_WhereNoExtensionBringsIt()
    {
        // Arrange
        _system.Registry.DeleteKey(StoreScenes.Key($@"HKLM\{StoreScenes.Sharing}"));
        _system.Registry.Add($@"HKLM\{RegistryLocation.Classes}\Directory\shellex\ContextMenuHandlers\ModernSharing", ("", StoreScenes.ShareClass))
            .Add($@"HKLM\{RegistryLocation.Classes}\AllFilesystemObjects\shellex\ContextMenuHandlers\Other", ("", OtherClass));

        // Act
        var items = _system.ReadCatalog().Items;

        // Assert
        items.OfType<SystemCommand>().Select(item => item.Name).Should().Equal("Share with", "Send to My Phone");
        items.Where(item => item.IsShare).Should().BeEmpty();
    }

    /// <summary>One extension brings it into both menus, so what turns off the one turns off the other.</summary>
    [Theory]
    [InlineData("nothing", true, true)]
    [InlineData("a mark in the store", true, true)]
    [InlineData("a mark in the store and a dash", true, true)] // nothing of this app does that
    [InlineData("a key of the user", false, false)]
    [InlineData("the key moved aside", false, true)]
    [InlineData("the class blocked for the user", false, false)]
    [InlineData("the class blocked for all", false, true)]
    [InlineData("the key registered again", true, true)]
    public void Share_IsOff_WhereItsExtensionIs(string what, bool isOn, bool needsAdministrator)
    {
        // Arrange
        switch (what)
        {
            case "a mark in the store":
                _system.Registry.Add(StoreScenes.Share, (StoreScenes.Mark, StoreScenes.Hidden));
                break;
            case "a mark in the store and a dash":
                _system.Registry.Add(StoreScenes.Share, (StoreScenes.Mark, StoreScenes.Hidden), (StoreScenes.Handler, $"-{StoreScenes.ShareClass}"));
                break;
            case "a key of the user":
                _system.Registry.Add($@"HKCU\{StoreScenes.Sharing}", ("", $"-{StoreScenes.ShareClass}"));
                break;
            case "the key moved aside":
                _system.Registry.DeleteKey(StoreScenes.Key($@"HKLM\{StoreScenes.Sharing}"));
                _system.Registry.Add($@"HKLM\{StoreScenes.SharingAside}", ("", StoreScenes.ShareClass));
                break;
            case "the key registered again":
                _system.Registry.Add($@"HKLM\{StoreScenes.SharingAside}", ("", StoreScenes.ShareClass));
                break;
            case var blocked when blocked.StartsWith("the class", StringComparison.Ordinal):
                _system.Registry.Add($@"{(blocked.EndsWith("all", StringComparison.Ordinal) ? "HKLM" : "HKCU")}\{RegistryLocation.BlockedClasses}", (StoreScenes.ShareClass.ToUpperInvariant(), ""));
                break;
        }

        // Act
        var items = _system.ReadCatalog().Items.Where(item => item.IsShare).ToList();
        MenuItem[] shown = [items.OfType<SystemCommand>().Single(), items.OfType<ShellExtension>().OrderBy(item => item.State is MenuItemState.Disabled).First()];

        // Assert
        shown.Select(item => item.Menu).Should().Equal(MenuKind.Modern, MenuKind.Classic);
        shown.Should().AllSatisfy(item => (item.State is MenuItemState.Enabled).Should().Be(isOn));
        shown[0].DisableMarks.Should().Equal(shown[1].DisableMarks);
        if (!isOn)
            shown.Should().AllSatisfy(item => item.NeedsAdministrator.Should().Be(needsAdministrator, "to turn it on is to undo that"));
    }

    [Theory]
    [InlineData(ChangeKind.TurnOff, 0)]
    [InlineData(ChangeKind.TurnOff, 1)]
    [InlineData(ChangeKind.TurnOff, 0, 1)]
    [InlineData(ChangeKind.TurnOffForAllUsers, 0)]
    [InlineData(ChangeKind.TurnOffForAllUsers, 1)]
    [InlineData(ChangeKind.TurnOffForAllUsers, 1, 0)]
    public void Share_IsTurnedOffAndOnOnce_FromWhicheverMenu(ChangeKind kind, params int[] rows)
    {
        // Arrange
        var before = _system.Registry.Snapshot;

        // Act
        var off = Runner.Make(Plan(kind));
        var isOff = Rows().ConvertAll(row => row.State);
        var again = Plan(kind);
        var on = Runner.Make(Plan(ChangeKind.TurnOn));
        var isOn = Rows().ConvertAll(row => row.State);

        // Assert
        off.Writes.Select(write => (write.Place, (write as ValueWrite)?.Name)).Should().OnlyHaveUniqueItems();
        off.Writes.Should().AllSatisfy(write => write.IsOfMachine.Should().Be(kind is ChangeKind.TurnOffForAllUsers));
        off.Writes.Concat(on.Writes).Should().NotContain(write => write.Place.Contains("CommandStore", StringComparison.Ordinal), "no mark there hides it");
        isOff.Should().Equal(MenuItemState.Disabled, MenuItemState.Disabled);
        again.Writes.Should().BeEmpty();
        isOn.Should().Equal(MenuItemState.Enabled, MenuItemState.Enabled);
        Runner.Run(Runner.Plan(on));
        Runner.Run(Runner.Plan(off));
        _system.Registry.Snapshot.Should().Be(before);

        ChangePlan Plan(ChangeKind kind) => _system.PlannerOf(_system.ReadCatalog()).ForSeveral(kind, [.. rows.Select(row => Rows()[row])]);

        List<MenuItem> Rows() => [.. _system.ReadCatalog().Items.Where(item => item.IsShare)];
    }

    /// <summary>Windows asks the class for as long as the command names one, whatever mark there is beside it.</summary>
    [Theory]
    [InlineData(StoreScenes.ShareWithClass, null, true)]
    [InlineData(StoreScenes.ShareWithClass, StoreScenes.Hidden, true)]
    [InlineData($"-{StoreScenes.ShareWithClass}", StoreScenes.Hidden, false)]
    [InlineData("", StoreScenes.Hidden, false)]
    [InlineData(null, StoreScenes.Hidden, false)]
    [InlineData($"-{StoreScenes.ShareWithClass}", null, true)] // by the name of its key
    [InlineData($"-{StoreScenes.ShareWithClass}", 5, true)]
    public void CommandOfTheStore_IsOffOnlyWithAMark_AndWithoutAClass_AndIsSwitchedToACleanState(string? handler, int? mark, bool isOn)
    {
        // Arrange
        Store(handler, mark);

        // Act
        var item = ShareWith();
        var plan = isOn ? Planner().TurnOff([item], item.Name) : Planner().TurnOn([item], item.Name);
        var wasNamed = NamesInBetween(plan.Writes);
        var turned = Runner.Make(plan);
        var after = ShareWith();
        var values = Values();
        Runner.Run(Runner.Plan(turned));

        // Assert
        (item.State is MenuItemState.Enabled, item.ClassOfCode, item.CanBeSwitched).Should().Be((isOn, new Guid(StoreScenes.ShareWithClass), true));
        after.State.Should().Be(isOn ? MenuItemState.Disabled : MenuItemState.Enabled);
        values.Handler?.ToUpperInvariant().Should().Be($"{(isOn ? "-" : "")}{StoreScenes.ShareWithClass}".ToUpperInvariant());
        values.Mark.Should().Be(isOn ? StoreScenes.Hidden : null);
        wasNamed.Should().Be(isOn && handler!.StartsWith('-') ? false : true, "it is shown by the name of its key only where it was before");
        MenuKeys.Allow(_system.Registry, [.. plan.Writes.Cast<RegistryWrite>()]).Should().BeTrue();
        ShareWith().State.Should().Be(item.State, "the change is undone");
    }

    /// <summary>What another program had taken away is not brought back that way, but off is off.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ClassThatWasPutBack_IsNotTakenAwayByTheWayBack_ButTurnedOff(string? handler)
    {
        // Arrange
        Store(handler, StoreScenes.Hidden);
        var change = Runner.Make(Planner().TurnOn([ShareWith()], "Share with"));

        // Act
        var replay = Runner.Plan(change);
        var undone = Runner.Run(replay);
        var values = Values();

        // Assert
        MenuKeys.Allow(_system.Registry, [.. Runner.Plan(undone).Writes.Cast<RegistryWrite>()]).Should().BeTrue();
        replay.Conflicts.Should().BeEmpty();
        values.Should().Be(($"-{StoreScenes.ShareWithClass.ToUpperInvariant()}", StoreScenes.Hidden));
        Runner.Run(Runner.Plan(undone));
        Values().Should().Be((StoreScenes.ShareWithClass.ToUpperInvariant(), null));
    }

    /// <summary>The first versions of this app wrote the mark and nothing else, and their changes are in the history.</summary>
    [Theory]
    [InlineData(StoreScenes.Share, StoreScenes.ShareClass, false)]
    [InlineData(StoreScenes.ShareWith, StoreScenes.ShareWithClass, false)]
    [InlineData(StoreScenes.ShareWith, StoreScenes.ShareWithClass, true)]
    public void ChangeThatWroteOnlyTheMark_IsUndone_AlsoOnceTheCommandIsReallyOff(string command, string classId, bool isTurnedOffSince)
    {
        // Arrange
        var old = Runner.Make(new ChangePlan(ChangeKind.TurnOff, "Share", [], [new ValueWrite(StoreScenes.Key(command), StoreScenes.Mark, null, RegistryValue.OfNumber(StoreScenes.Hidden))], []));
        if (isTurnedOffSince)
            Runner.Make(Planner().TurnOff([ShareWith()], "Share with"));

        // Act
        var replay = Runner.Plan(old);
        var isAllowed = MenuKeys.Allow(_system.Registry, [.. replay.Writes.Cast<RegistryWrite>()]);
        var wasNamed = NamesInBetween(replay.Writes, command);
        Runner.Run(replay);

        // Assert
        (isAllowed, wasNamed).Should().Be((true, true));
        Values(command).Should().Be((classId, null));
    }

    /// <summary>Made again it has to do what the history says of it, which the mark alone does not.</summary>
    [Theory]
    [InlineData(StoreScenes.Share, "Share")]
    [InlineData(StoreScenes.ShareWith, "Share with")]
    public void ChangeThatWroteOnlyTheMark_TurnsTheCommandOff_WhenItIsMadeAgain(string command, string name)
    {
        // Arrange
        var old = Runner.Make(new ChangePlan(ChangeKind.TurnOff, name, [], [new ValueWrite(StoreScenes.Key(command), StoreScenes.Mark, null, RegistryValue.OfNumber(StoreScenes.Hidden))], []));
        var undone = Runner.Run(Runner.Plan(old));
        var before = _system.Registry.Snapshot;

        // Act
        var replay = Runner.Plan(undone);
        var isAllowed = MenuKeys.Allow(_system.Registry, [.. replay.Writes.Cast<RegistryWrite>()]);
        var again = Runner.Run(replay);
        var states = _system.ReadCatalog().Items.Where(item => item.Name == name).Select(item => item.State).Distinct().ToList();
        var back = Runner.Run(Runner.Plan(again));

        // Assert
        (isAllowed, again.State, back.State).Should().Be((true, ChangeState.Done, ChangeState.Undone));
        replay.Conflicts.Should().BeEmpty();
        states.Should().Equal(MenuItemState.Disabled);
        _system.Registry.Snapshot.Should().Be(before);
        Runner.Run(Runner.Plan(back)).Writes.Select(write => write.Place).Should().Equal(again.Writes.Select(write => write.Place));
    }

    /// <summary>Whatever an installer or an update has left behind the class is there again once the change is undone, or the helper would refuse the way back.</summary>
    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 0, 0, 0, 0 })]
    public void ClassWithAnotherEnd_IsPutBackAsItWas(byte[] end)
    {
        // Arrange
        _system.Registry.Add(StoreScenes.ShareWith, (StoreScenes.Handler, new RegistryValue(RegistryValueType.Text, [.. System.Text.Encoding.Unicode.GetBytes(StoreScenes.ShareWithClass), .. end])));
        var before = _system.Registry.Snapshot;

        // Act
        var change = Runner.Make(Planner().TurnOff([ShareWith()], "Share with"));
        var state = ShareWith().State;
        var replay = Runner.Plan(change);
        var isAllowed = MenuKeys.Allow(_system.Registry, [.. replay.Writes.Cast<RegistryWrite>()]);
        Runner.Run(replay);

        // Assert
        (state, isAllowed).Should().Be((MenuItemState.Disabled, true));
        _system.Registry.Snapshot.Should().Be(before);
    }

    [Fact]
    public void WhatTheUserHasInAStoreOfTheirOwn_CountsForNothing_SinceWindowsDoesNotLookThere()
    {
        // Arrange
        _system.Registry.Add(StoreScenes.ShareWith.Replace("HKLM", "HKCU", StringComparison.Ordinal), (StoreScenes.Handler, ""), (StoreScenes.Mark, StoreScenes.Hidden));

        // Act & Assert
        ShareWith().State.Should().Be(MenuItemState.Enabled);
    }

    [Theory]
    [InlineData(OtherClass, null, OtherClass, true)]
    [InlineData($"-{OtherClass}", StoreScenes.Hidden, OtherClass, false)]
    [InlineData("something", StoreScenes.Hidden, StoreScenes.ShareWithClass, false)]
    [InlineData($"--{StoreScenes.ShareWithClass}", StoreScenes.Hidden, StoreScenes.ShareWithClass, false)]
    public void CommandThatAnotherProgramHasGivenSomethingElse_IsLeftToIt(string handler, int? mark, string classId, bool isOn)
    {
        // Arrange
        Store(handler, mark);

        // Act
        var item = ShareWith();
        var plans = new[] { Planner().TurnOff([item], item.Name), Planner().TurnOn([item], item.Name) };

        // Assert
        (item.Lock, item.ClassOfCode, item.State is MenuItemState.Enabled).Should().Be((ItemLock.OfAllUsers, new Guid(classId), isOn));
        plans.Should().AllSatisfy(plan => plan.Writes.Should().BeEmpty());
    }

    private void Store(string? handler, int? mark)
    {
        _system.Registry.DeleteValue(StoreScenes.Key(StoreScenes.ShareWith), StoreScenes.Handler);
        if (handler is not null)
            _system.Registry.Add(StoreScenes.ShareWith, (StoreScenes.Handler, handler));
        if (mark is { } number)
            _system.Registry.Add(StoreScenes.ShareWith, (StoreScenes.Mark, number));
    }

    /// <returns>False when the command has neither a class nor the mark at some time: then the menu shows it by the name of its key.</returns>
    private bool NamesInBetween(IReadOnlyList<ChangeWrite> writes, string command = StoreScenes.ShareWith)
    {
        var draft = new RegistryDraft(_system.Registry);
        var isNamed = IsNamed();
        foreach (var write in writes)
        {
            new ChangeWriter(draft).Write([write]);
            isNamed &= IsNamed();
        }

        return isNamed;

        bool IsNamed() => draft.Read(StoreScenes.Key(command))!.Values is var values
            && (Guid.TryParse(values.GetValueOrDefault(StoreScenes.Handler)?.Text, out _) || values.GetValueOrDefault(StoreScenes.Mark)?.Number == StoreScenes.Hidden);
    }

    private (string? Handler, int? Mark) Values(string command = StoreScenes.ShareWith)
    {
        var values = _system.Registry.Read(StoreScenes.Key(command))!.Values;
        return (values.GetValueOrDefault(StoreScenes.Handler)?.Text, values.GetValueOrDefault(StoreScenes.Mark)?.Number);
    }

    private ChangePlanner Planner() => _system.PlannerOf(_system.ReadCatalog());

    private SystemCommand ShareWith() => _system.ReadCatalog().Items.OfType<SystemCommand>().Single(item => item.Name == "Share with");
}
