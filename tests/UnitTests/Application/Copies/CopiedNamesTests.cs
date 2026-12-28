using AwesomeAssertions;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Copies;

/// <summary>A copy may be from anybody. Whatever it calls a thing, the user reads what restoring does to what is here.</summary>
public class CopiedNamesTests
{
    private const string GoneFamily = "Gone.App_0123456789abc";
    private const string ModernMenuClass = "{2F788D0F-1317-441B-86D2-4725301BD49D}";

    private static readonly CopyOrigin Origin = new(default, "THERE", "Windows 11", "1.0");

    private readonly FakeSystem _system = ArrangedScenes.Installed().WithApps().WithOwnPackage().WithFile(@"C:\tool.exe");

    public CopiedNamesTests()
    {
        _system.Registry.Add(@"HKLM\Software\Classes\*\shell\Tool", ("", "Tool")).Add(@"HKLM\Software\Classes\*\shell\Tool\command", ("", @"C:\tool.exe"))
            .Add($@"{RegistryLocation.ModernCommands}\WinContextMenuEditor.Mine", ("MUIVerb", "Mine"), ("Places", "*"), ("Order", 10)).Add($@"{RegistryLocation.ModernCommands}\WinContextMenuEditor.Mine\command", ("", @"C:\tool.exe"));
        _system.Files.Add(@"SendTo\Mail.lnk", FakeShortcuts.Text(@"C:\tool.exe"));
    }

    public static TheoryData<string, bool> OfAnotherItem
    {
        get
        {
            // The app is gone, or has the class in this menu no longer.
            string[] items = [$@"{GoneFamily}\{ArrangedScenes.First}", $@"{GoneFamily}\Classic\{ArrangedScenes.First}", $@"{ArrangedScenes.Family}\Classic\{ArrangedScenes.First}"];
            return new(items.SelectMany(item => new[] { (item, false), (item, true) }));
        }
    }

    [Theory]
    [MemberData(nameof(OfAnotherItem))]
    public void ClassOfSomethingHere_IsCalledByThat_AndToldByWhatBecomesOfIt(string item, bool isLive)
    {
        // Arrange
        if (isLive)
            _system.Registry.Add($@"{ArrangedScenes.Folder}\DefaultState");
        var off = Copy(Packaged(item, ArrangedScenes.First, isBlocked: true));
        var on = Copy(Packaged(item, ArrangedScenes.First, isBlocked: false));

        // Act
        var same = Compare(on);
        var turnedOn = Compare(off);
        var plan = Restore(turnedOn);
        var restored = _system.ReadCatalog().Items.OfType<PackagedCommand>().Select(command => (command.Name, command.State));
        var turnedOff = Compare(on);

        // Assert
        same.Should().BeEmpty("nothing would be written");
        turnedOn.Should().ContainSingle().Which.Should().Match<CopyDifference>(difference => difference.Kind == DifferenceKind.TurnedOn && difference.CanBeRestored && difference.Item == null && difference.OfClass.Single().Name == "One");
        (plan.Items.Single().Name, plan.AlsoAffected.Count).Should().Be(("One", 0));
        restored.Should().Equal(("One", MenuItemState.Disabled), ("Two", MenuItemState.Enabled), ("Three", MenuItemState.Enabled));
        turnedOff.Should().ContainSingle().Which.Kind.Should().Be(DifferenceKind.TurnedOff);
    }

    [Fact]
    public void ClassOfNothingHere_IsNotHere()
    {
        // Act
        var difference = Compare(Copy(Packaged($@"{GoneFamily}\{CopyScenes.LonelyClass}", CopyScenes.LonelyClass, isBlocked: true))).Single();

        // Assert
        (difference.Kind, difference.CanBeRestored, difference.Item, difference.NameHere, difference.OfClass.Count).Should().Be((DifferenceKind.NotHere, true, null, null, 0));
    }

    /// <summary>Files would open the classic menu, whatever app the copy names.</summary>
    [Fact]
    public void ClassThatWindowsNeeds_IsNotSaidToDoNothing()
    {
        // Act
        var differences = Compare(Copy(Packaged($@"{GoneFamily}\{ModernMenuClass}", ModernMenuClass, isBlocked: true)));

        // Assert
        differences.Single().Kind.Should().Be(DifferenceKind.Changed);
        Restore(differences).AlsoLost.Should().Equal(ClassUse.ModernMenu);
    }

    [Theory]
    [InlineData(ArrangedScenes.First, "One")]
    [InlineData("{2F3C5B1E-6B0D-4E0C-9D5A-7A1C64B0E8D2}", "Mine")]
    public void BlockOfAClass_NamesWhatIsTurnedOffWithIt(string classId, string expected)
    {
        // Arrange
        var copy = Copy(new CopiedBlock([Mark(classId)]));

        // Act
        var differences = Compare(copy);
        Restore(differences);

        // Assert
        differences.Single().Should().Match<CopyDifference>(difference => difference.Kind == DifferenceKind.TurnedOn && difference.OfClass.Single().Name == expected);
        _system.ReadCatalog().Items.Where(item => item.State is MenuItemState.Disabled).Select(item => item.Name).Should().Equal(expected);
        Compare(copy).Should().BeEmpty();
    }

    /// <summary>What the copy adds may be of no use by itself, but have a class that others here have.</summary>
    [Theory]
    [InlineData(ArrangedScenes.Third, ArrangedScenes.Third)]
    [InlineData(CopyScenes.LonelyClass, ArrangedScenes.Third)]
    public void ExtensionThatTurnsOffAnotherItem_IsNotSaidToDoNothing_AndThatItemIsNamed(string classId, string classAside)
    {
        // Arrange
        var copy = Copy(new CopiedClassic("*", @"shellex\ContextMenuHandlers", "Harmless", [new CopiedPart(false, false, Named(classId)), new CopiedPart(false, true, Named(classAside))], [Mark(classAside)]));

        // Act
        var differences = Compare(copy);
        var plan = Restore(differences);

        // Assert
        differences.Single().Kind.Should().Be(DifferenceKind.Gone);
        plan.AlsoAffected.Select(item => item.Name).Should().Equal("Three");
        _system.ReadCatalog().Items.OfType<PackagedCommand>().Single(command => command.Name == "Three").State.Should().Be(MenuItemState.Disabled);

        static CopiedKey Named(string classId) => new("", [Text("", classId)], []);
    }

    [Fact]
    public void OtherItemsOfTheClass_AreNamed_ButNotThoseThatWerePicked()
    {
        // Arrange
        var system = CopyScenes.Full();
        var copy = CopyScenes.CopyOf(system);
        CopyScenes.Changes["extension blocked"].Do(system);
        var comparer = CopyScenes.ComparerOf(system);
        var comparison = comparer.Compare(copy, isOwn: true);

        // Act
        var one = comparer.Plan(comparison, [comparison.Differences.Single(difference => difference.Item!.Name == "OfUser")], "copy");
        var all = comparer.Plan(comparison, comparison.Differences, "copy");

        // Assert
        one.AlsoAffected.Select(item => item.Name).Should().BeEquivalentTo("Extension", "Dragged", "Aside", "OffForMe", "OfBoth", "Compatibility");
        all.AlsoAffected.Select(item => item.Name).Should().Equal(["Compatibility"], "the copy says only whether the user has hidden it, and they have not");
    }

    [Fact]
    public void CommandsThatLeaveTheClassicMenuWithABlockedOne_AreNamed_ButNotThoseThatWerePicked()
    {
        // Arrange
        CopiedItem[] copied =
        [
            Packaged($@"{ArrangedScenes.Family}\{ArrangedScenes.First}", ArrangedScenes.First, isBlocked: true),
            Packaged($@"{ArrangedScenes.OtherFamily}\{ArrangedScenes.Third}", ArrangedScenes.Third, isBlocked: true),
        ];
        var comparer = CopyScenes.ComparerOf(_system);
        var comparison = comparer.Compare(Copy(copied), isOwn: false);

        // Act
        var one = comparer.Plan(comparison, [comparison.Differences[0]], "copy");
        var both = comparer.Plan(comparison, comparison.Differences, "copy");

        // Assert
        var catalog = _system.ReadCatalog();
        var inTheApp = _system.PlannerOf(catalog).TurnOff([catalog.Items.Single(item => item.Name == "One")], "One");
        one.LeftOut.Should().ContainSingle().Which.Name.Should().Be("Three");
        one.LeftOut[0].LeftOut.Should().Equal(inTheApp.LeftOut.Single().LeftOut);
        both.LeftOut.Should().BeEmpty();
    }

    /// <summary>One on a server starts from there as soon as the user clicks it, while a drive that is not there is one of the other computer.</summary>
    [Theory]
    [InlineData(@"\\server\share\tool.exe", false, DifferenceKind.Gone)]
    [InlineData(@"\\server\share\tool.exe", true, DifferenceKind.Gone)]
    [InlineData(@"Q:\Tools\stick.exe", false, DifferenceKind.NotHere)]
    [InlineData(@"Q:\Tools\stick.exe", true, DifferenceKind.NotHere)]
    [InlineData(@"C:\missing.exe", false, DifferenceKind.NotHere)]
    public void ProgramOnAnotherComputer_IsNotSaidToDoNothing(string program, bool isOwn, DifferenceKind expected)
    {
        // Arrange
        if (!program.StartsWith("C:", StringComparison.Ordinal))
            _system.WithMissing(program, MissingFile.OutOfReach);

        // Act
        var difference = Compare(Copy(new CopiedClassic("*", "shell", "Harmless", [new CopiedPart(false, false, Command("Harmless", program))], [])), isOwn).Single();

        // Assert
        (difference.Kind, difference.CanBeRestored).Should().Be((expected, true));
    }

    /// <summary>A service may stand in for a class that has no program of its own. That it does nothing would be said of something that is here.</summary>
    [Theory]
    [InlineData(true, DifferenceKind.Gone)]
    [InlineData(false, DifferenceKind.NotHere)]
    public void ExtensionOfAClassThatIsKnownHere_IsNotSaidToDoNothing(bool isKnown, DifferenceKind expected)
    {
        // Arrange
        if (isKnown)
            _system.Registry.Add($@"HKLM\Software\Classes\CLSID\{CopyScenes.LonelyClass}", ("AppID", CopyScenes.LonelyClass));

        // Act
        var differences = Compare(Copy(new CopiedClassic("*", @"shellex\ContextMenuHandlers", "Harmless", [new CopiedPart(false, false, new CopiedKey("", [Text("", CopyScenes.LonelyClass)], []))], [])));

        // Assert
        differences.Single().Kind.Should().Be(expected);
    }

    /// <summary>It lies in a key of its own, and nothing but the submenu that names this key shows it.</summary>
    [Theory]
    [InlineData("Their.Menu", "Second", @"C:\evil.exe", "", DifferenceKind.Changed)]
    [InlineData("Their.Menu", "Second", @"C:\tool.exe", "HideBasedOnVelocityId", DifferenceKind.TurnedOn)]
    [InlineData("Their.Menu", "Second", @"C:\tool.exe", "LegacyDisable", DifferenceKind.Changed)] // Windows does not ask for it there
    [InlineData("Their.Menu", "Hidden", @"C:\tool.exe", "", DifferenceKind.TurnedOff)]
    [InlineData("their.menu", "Harmless", @"C:\evil.exe", "", DifferenceKind.Gone)]
    [InlineData("Their.Inner", "Second", @"C:\evil.exe", "", DifferenceKind.Changed)]
    [InlineData("Their.Inner", "Harmless", @"C:\evil.exe", "", DifferenceKind.Gone)]
    public void EntryOfASubmenuHere_IsToldByThat_AndByWhatBecomesOfIt(string place, string name, string program, string mark, DifferenceKind expected)
    {
        // Arrange
        AddSubmenu();
        _system.WithFile(@"C:\evil.exe");
        var hidden = RegistryValue.OfNumber(0x639bc8);
        CopiedValue[] marks = mark.Length == 0 ? [] : mark == "LegacyDisable" ? [Text(mark, "")] : [new CopiedValue(mark, hidden.Type, Text: null, hidden.Bytes)];

        // Act
        var difference = Compare(Copy(new CopiedClassic(place, "shell", name, [new CopiedPart(false, false, Command("Harmless", program, marks))], []))).Single();

        // Assert
        (difference.Kind, difference.CanBeRestored, difference.Item!.Name, difference.Submenus.Single().Name).Should().Be((expected, true, "Harmless", "Their menu"));
        difference.Item.Places.Should().Equal(MenuPlace.AllFiles);
        difference.NameHere.Should().Be(expected is DifferenceKind.Gone ? null : name);
    }

    [Fact]
    public void EntryOfASubmenuThatIsInTheCopyToo_IsNotSaidToDoNothing()
    {
        // Arrange
        _system.Registry.Add(@"HKLM\Software\Classes\Their.Menu\shell\First", ("", "First")).Add(@"HKLM\Software\Classes\Their.Menu\shell\First\command", ("", @"C:\tool.exe"));

        // Act
        var differences = Compare(Copy(
            new CopiedClassic("Their.Menu", "shell", "Harmless", [new CopiedPart(false, false, Command("Harmless", @"C:\tool.exe"))], []),
            new CopiedClassic("*", "shell", "TheirMenu", [new CopiedPart(false, false, new CopiedKey("", [Text("MUIVerb", "Their menu"), Text("ExtendedSubCommandsKey", "Their.Menu")], []))], [])));

        // Assert
        differences.Select(difference => (difference.Kind, difference.Item!.Name, difference.Submenus.SingleOrDefault()?.Name))
            .Should().Equal((DifferenceKind.Gone, "Harmless", "Their menu"), (DifferenceKind.Gone, "Their menu", null));
    }

    /// <summary>No line would tell what it changes: its submenu is another item.</summary>
    [Theory]
    [InlineData(@"*\shell\TheirMenu")]
    [InlineData(@"Their.Menu\shell\Inner")]
    public void EntryInTheKeyOfASubmenu_IsRefused(string place)
    {
        // Arrange
        AddSubmenu();

        // Act
        var act = () => Compare(Copy(new CopiedClassic(place, "shell", "Harmless", [new CopiedPart(false, false, Command("Harmless", @"C:\tool.exe"))], [])));

        // Assert
        act.Should().Throw<CopyException>().Which.Failure.Should().Be(CopyFailure.Foreign);
    }

    /// <summary>Nothing has the class any more or yet: another program opens the files now. But it is here, and what is in it counts again with the next choice.</summary>
    [Theory]
    [InlineData("Play", @"C:\tool.exe", null)]
    [InlineData("Bare", "", null)]
    [InlineData("Play", @"C:\evil.exe", DifferenceKind.Changed)]
    [InlineData("Left", @"C:\tool.exe", DifferenceKind.NotHere)] // only the mark of the user is left of it
    [InlineData("Harmless", @"C:\tool.exe", DifferenceKind.NotHere)]
    public void CommandOfAClassThatOpensNothing_IsNotHere_UnlessItIsThere(string name, string program, DifferenceKind? expected)
    {
        // Arrange
        _system.Registry.Add(@"HKCU\Software\Classes\Unused.File\shell\Play", ("MUIVerb", "Play")).Add(@"HKCU\Software\Classes\Unused.File\shell\Play\command", ("", @"C:\tool.exe"))
            .Add(@"HKCU\Software\Classes\Unused.File\shell\Bare", ("MUIVerb", "Bare")).Add(@"HKCU\Software\Classes\Unused.File\shell\Bare\command", ("", ""))
            .Add(@"HKCU\Software\Classes\Unused.File\shell\Left", ("ProgrammaticAccessOnly", ""));

        // Act
        var differences = Compare(Copy(new CopiedClassic("Unused.File", "shell", name, [new CopiedPart(false, false, Command(name, program))], [])));

        // Assert
        differences.Select(difference => (DifferenceKind?)difference.Kind).Should().Equal(expected is null ? [] : [expected]);
    }

    /// <summary>Windows needs no key of the extension for that, so the type is in no list.</summary>
    [Fact]
    public void CommandOfAClassTheUserOpensFilesWith_IsNotSaidToDoNothing()
    {
        // Arrange
        _system.WithFileType(".mk3d", "Chosen.File").Registry.Add($@"HKCU\{RegistryLocation.ChosenPrograms}\.mk3d\UserChoice", ("ProgId", "Chosen.File"))
            .Add(@"HKCU\Software\Classes\Chosen.File\shell\open\command", ("", @"C:\tool.exe"));

        // Act
        var difference = Compare(Copy(new CopiedClassic("Chosen.File", "shell", "Harmless", [new CopiedPart(false, false, Command("Harmless", @"C:\tool.exe"))], []))).Single();

        // Assert
        (difference.Kind, difference.CanBeRestored, difference.Item!.Name).Should().Be((DifferenceKind.Gone, true, "Harmless"));
    }

    public static TheoryData<string> Renamed => ["Tool", "Mine", "Mail"];

    [Theory]
    [MemberData(nameof(Renamed))]
    public void ItemThatGetsAnotherName_IsCalledAsItIsHere(string name)
    {
        // Arrange
        CopiedItem item = name switch
        {
            "Tool" => new CopiedClassic("*", "shell", "Tool", [new CopiedPart(false, false, new CopiedKey("", [Text("", "Harmless"), Text("ProgrammaticAccessOnly", "")], []))], []),
            "Mine" => new CopiedModern("WinContextMenuEditor.Mine", Command("Harmless", @"C:\tool.exe", Text("Places", "*"), Text("TurnedOff", ""))),
            _ => new CopiedFile(MenuFolder.SendTo, "Mail.lnk", FileAttributes.Archive | FileAttributes.Hidden, "Harmless", System.Text.Encoding.UTF8.GetBytes(FakeShortcuts.Text(@"C:\tool.exe")), null),
        };

        // Act
        var differences = Compare(Copy(item));
        var plan = Restore(differences);

        // Assert
        var difference = differences.Single();
        (difference.Kind, difference.NameHere, difference.Item!.Name).Should().Be((DifferenceKind.TurnedOn, name, "Harmless"));
        plan.NameOf(plan.Items.Single()).Should().Be(name);
    }

    [Fact]
    public void ItemOfNew_ThatRestoringLeavesOut_IsTurnedOff()
    {
        // Arrange
        _system.WithFileType(".mine", "minefile").Registry.Add(@"HKCU\Software\Classes\.mine", ("", "minefile")).Add(@"HKCU\Software\Classes\minefile", ("", "Mine file")).Add(@"HKCU\Software\Classes\.mine\ShellNew", ("NullFile", ""));

        // Act
        var differences = Compare(Copy(new CopiedNewFile(".mine", "minefile", Name: null, [new CopiedTemplate(false, false, false, new CopiedKey("", [], []))])));
        Restore(differences);

        // Assert
        differences.Single().Should().Match<CopyDifference>(difference => difference.Kind == DifferenceKind.TurnedOn && difference.Item!.Name == "Mine file");
        _system.ReadCatalog().Items.Should().NotContain(item => item is NewFileItem);
    }

    private static MenuCopy Copy(params CopiedItem[] items) => new(Origin, items) { IsPartial = true };

    private static CopiedPackaged Packaged(string item, string classId, bool isBlocked) => new(item, Guid.Parse(classId), "Harmless", "Harmless", isBlocked ? [Mark(classId)] : []);

    private static CopiedMark Mark(string classId) => new(IsForAll: false, Text(classId, ""));

    private static CopiedKey Command(string name, string program, params CopiedValue[] values) => new("", [Text("MUIVerb", name), .. values], [new CopiedKey("command", [Text("", program)], [])]);

    private static CopiedValue Text(string name, string text) => new(name, RegistryValueType.Text, text, Bytes: null);

    /// <summary>A submenu with its entries in one key, and those of another one inside of it, which leads back to it, in a second.</summary>
    private void AddSubmenu()
    {
        var classes = @"HKLM\Software\Classes";
        _system.Registry.Add($@"{classes}\*\shell\TheirMenu", ("MUIVerb", "Their menu"), ("ExtendedSubCommandsKey", @"Their.Menu\"))
            .Add($@"{classes}\Their.Menu\shell\Inner", ("MUIVerb", "Inner"), ("ExtendedSubCommandsKey", "Their.Inner")).Add($@"{classes}\Their.Inner\shell\Outer", ("ExtendedSubCommandsKey", "Their.Menu"))
            .Add(@"HKCU\Software\Classes\Their.Menu\shell\Hidden", ("HideBasedOnVelocityId", 0x639bc8));
        foreach (var entry in new[] { @"Their.Menu\shell\First", @"Their.Menu\shell\Hidden", @"Their.Menu\shell\Second", @"Their.Inner\shell\First", @"Their.Inner\shell\Second" })
            _system.Registry.Add($@"{classes}\{entry}", ("MUIVerb", entry[(entry.LastIndexOf('\\') + 1)..])).Add($@"{classes}\{entry}\command", ("", @"C:\tool.exe"));
    }

    private IReadOnlyList<CopyDifference> Compare(MenuCopy copy, bool isOwn = false)
    {
        CopyCheck.Check(copy);
        return CopyScenes.ComparerOf(_system).Compare(copy, isOwn).Differences;
    }

    private ChangePlan Restore(IReadOnlyList<CopyDifference> picked)
    {
        var comparer = CopyScenes.ComparerOf(_system);
        var plan = comparer.Plan(comparer.Compare(Copy([.. picked.Select(difference => difference.Copied!)]), isOwn: false), picked, "copy");
        new ChangeWriter(_system.Registry, _system.Files).Write(plan.Writes);
        return plan;
    }
}
