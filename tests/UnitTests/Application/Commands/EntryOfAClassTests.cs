using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Commands;

/// <summary>An entry of a submenu that a class makes: it is off only with a dash before that class and a mark beside it.</summary>
public class EntryOfAClassTests
{
    private const string ClassId = "{ABCDEF01-2222-3333-4444-555555555555}";

    private readonly FakeSystem _system = new FakeSystem().WithFileType(".some", "Some.File").WithFile(@"C:\menu.dll").WithFile("tool.exe");
    private readonly FakeChangeLog _log = new();

    public EntryOfAClassTests() =>
        _system.Registry.Add(@"HKCU\Software\Classes").Add(@"HKLM\Software\Classes\.some", ("", "Some.File")).Add($@"HKLM\Software\Classes\CLSID\{ClassId}\InprocServer32", ("", @"C:\menu.dll"));

    private ChangeRunner Runner => new(_system.Registry, _system.Files, new ChangeWriter(_system.Registry, _system.Files), new ChangeWriter(_system.Registry), _log, TimeProvider.System);

    /// <summary>The class of files that a submenu takes its entries from has them on the page of the type too, and each page turns off and on what the other shows.</summary>
    [Theory]
    [InlineData("HKCU", "HKCU", true)]
    [InlineData("HKLM", "HKLM", true)]
    [InlineData("HKLM", "HKLM", false)]
    [InlineData("HKLM", "HKCU", true)]
    public void EntryThatIsACommandOfFilesAsWell_IsTurnedOffThere_AndOnHere(string hive, string hiveOfSubmenu, bool isSubmenuThere)
    {
        // Arrange
        var submenu = $@"{hiveOfSubmenu}\Software\Classes\*\shell\Tool";
        _system.Registry.Add(submenu, ("MUIVerb", "Tool"), ("ExtendedSubCommandsKey", "Some.File"))
            .Add($@"{hive}\Software\Classes\Some.File\shell\open\command", ("", "tool.exe")).Add($@"{hive}\Software\Classes\Some.File\shell\Made", (StoreScenes.Handler, ClassId), ("MUIVerb", "Made"));
        var before = _system.Registry.Snapshot;
        var on = Made();

        // Act
        var isOffAllowed = Make(SwitchEntry(submenu, "Made", isOn: false));
        var off = Made();
        if (!isSubmenuThere)
            _system.Registry.DeleteKey(StoreScenes.Key(submenu));
        var isOnAllowed = Make(_system.PlannerOf(Catalog()).ForSeveral(ChangeKind.TurnOn, [off]));

        // Assert
        (on.State, off.State, Made().State).Should().Be((MenuItemState.Enabled, MenuItemState.Disabled, MenuItemState.Enabled));
        new[] { on, off, Made() }.Should().AllSatisfy(item => (item.Problems.Count, item.ClassOfCode, Leftovers.ReasonOf(item)).Should().Be((0, new Guid(ClassId), null), "it works, and nothing of it is left by a removed app"));
        (isOffAllowed, isOnAllowed).Should().Be((true, true), "the helper does it, too");
        if (isSubmenuThere)
            _system.Registry.Snapshot.Should().Be(before);

        bool Make(ChangePlan plan)
        {
            var isAllowed = MenuKeys.Allow(_system.Registry, [.. plan.Writes.Where(write => write.IsOfMachine).Cast<RegistryWrite>()]);
            Runner.Make(plan);
            return isAllowed;
        }

        MenuItem Made() => Catalog().AllItems.Single(item => item.RegisteredIn?.Name == "Made");

        MenuCatalog Catalog() => _system.ReadCatalog(new CatalogScope(HasAllTypes: true));
    }

    /// <summary>The first versions of this app wrote the mark and nothing else, which hides no such entry. Their changes are in the history.</summary>
    [Theory]
    [InlineData("HKCU", false)]
    [InlineData("HKCU", true)]
    [InlineData("HKLM", false)]
    [InlineData("HKLM", true)]
    public void ChangeThatWroteOnlyTheMark_IsUndone_AndDoesWhatItSaysWhenItIsMadeAgain(string hive, bool isTurnedOffSince)
    {
        // Arrange
        var (submenu, entry) = ($@"{hive}\Software\Classes\*\shell\Tool", StoreScenes.Key($@"{hive}\Software\Classes\*\shell\Tool\shell\a"));
        _system.Registry.Add(submenu, ("MUIVerb", "Tool"), ("SubCommands", "")).Add(entry.ToString(), (StoreScenes.Handler, ClassId));
        var before = _system.Registry.Snapshot;
        var old = Runner.Make(new ChangePlan(ChangeKind.TurnOff, "a", [], [new ValueWrite(entry, StoreScenes.Mark, null, RegistryValue.OfNumber(StoreScenes.Hidden))], []));
        if (isTurnedOffSince)
            Runner.Make(SwitchEntry(submenu, "a", isOn: false));
        var wasOn = IsOn();

        // Act
        var undone = Runner.Run(Runner.Plan(old));
        var after = _system.Registry.Snapshot;
        Runner.Run(Runner.Plan(undone));

        // Assert
        wasOn.Should().Be(!isTurnedOffSince);
        after.Should().Be(before);
        IsOn().Should().BeFalse();

        bool IsOn() => new CommandReader(_system.Registry, _system, _system).ReadSubmenu(new CommandKey(MenuPlace.AllFiles, StoreScenes.Key(submenu)))!.Entries.Single().IsOn;
    }

    /// <summary>With such a mark there already, turning the entry off writes only the dash. By then that mark may have gone, with the change that made it.</summary>
    [Theory]
    [InlineData("HKCU", true)]
    [InlineData("HKCU", false)]
    [InlineData("HKLM", true)]
    [InlineData("HKLM", false)]
    public void ChangeThatFoundTheMarkThere_TurnsTheEntryOff_WhenItIsMadeAgainWithoutIt(string hive, bool isLastUndoneFirst)
    {
        // Arrange
        var (submenu, entry) = ($@"{hive}\Software\Classes\*\shell\Tool", StoreScenes.Key($@"{hive}\Software\Classes\*\shell\Tool\shell\a"));
        _system.Registry.Add(submenu, ("MUIVerb", "Tool"), ("SubCommands", "")).Add(entry.ToString(), (StoreScenes.Handler, ClassId));
        var before = _system.Registry.Snapshot;
        var old = Runner.Make(new ChangePlan(ChangeKind.TurnOff, "a", [], [new ValueWrite(entry, StoreScenes.Mark, null, RegistryValue.OfNumber(StoreScenes.Hidden))], []));
        var change = Runner.Make(SwitchEntry(submenu, "a", isOn: false));
        if (!isLastUndoneFirst)
            Runner.Run(Runner.Plan(old));
        var undone = Runner.Run(Runner.Plan(change));
        if (isLastUndoneFirst)
            Runner.Run(Runner.Plan(old));
        var between = _system.Registry.Snapshot;

        // Act
        var again = Runner.Run(Runner.Plan(undone));
        var (named, mark) = (ValueOf(StoreScenes.Handler)?.Text, ValueOf(StoreScenes.Mark)?.Number);
        Runner.Run(Runner.Plan(again));

        // Assert
        (named, mark).Should().Be(($"-{ClassId}", StoreScenes.Hidden));
        _system.Registry.Snapshot.Should().Be(between).And.Be(before);

        RegistryValue? ValueOf(string name) => _system.Registry.Read(entry)!.Values.GetValueOrDefault(name);
    }

    private ChangePlan SwitchEntry(string submenu, string name, bool isOn) =>
        new CommandPlanner(_system.Registry).SwitchEntry([new CommandKey(MenuPlace.AllFiles, StoreScenes.Key(submenu))], 0, name, name, isOn);
}
