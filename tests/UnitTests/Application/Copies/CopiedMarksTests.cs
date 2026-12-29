using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Copies;

/// <summary>What the user has turned off for themselves of the items of all users, also where a copy may bring nothing else.</summary>
public class CopiedMarksTests
{
    private const string Classes = @"Software\Classes";
    private const string Class = "{ABCDEF01-2222-3333-4444-555555555555}";
    private const string Handlers = @"shellex\ContextMenuHandlers";

    private static readonly CopyOrigin Origin = new(default, "THERE", "Windows 11", "1.0");
    private static readonly CopiedKey Off = new("", [Text("LegacyDisable", "")], []);

    /// <summary>Each with what the user has at the key now, and whether the copy may turn the item off there.</summary>
    public static TheoryData<string, string, string, string, bool> Marks => new()
    {
        { "exefile", "shell", "runas", "", true },
        { "exefile", "shell", "runas", "ProgrammaticAccessOnly", true },
        { "exefile", "shell", "runas", "Icon", true },
        { "exefile", "shell", "open", "", false }, // what a double-click does
        { "lnkfile", Handlers, "Tool", "", true },
        { "lnkfile", Handlers, "Tool", Class, false }, // what the user has there would have to be put aside
        { @"SystemFileAssociations\.ps1", "shell", "open", "", true },
        { @"Applications\tool.exe", "shell", "print", "", true },
        { "txtfile", "shell", "print", "Icon", true },
        { "txtfile", Handlers, "Tool", Class, true },
    };

    [Theory]
    [MemberData(nameof(Marks))]
    public void MarkFromSomebodyElse_IsWritten_AndNothingBesideIt(string place, string folder, string name, string now, bool isAllowed)
    {
        // Arrange
        var system = new FakeSystem();
        var key = $@"{Classes}\{place}\{folder}\{name}";
        system.Registry.Add($@"HKCU\{Classes}").Add($@"HKLM\{Classes}\exefile\shell\open\command", ("", "x")).Add($@"HKLM\{Classes}\txtfile\shell\open\command", ("", "x")).Add($@"HKLM\{Classes}\Applications\tool.exe\shell\open\command", ("", "x")).Add($@"HKLM\{key}\command", ("", "x")).Add($@"HKLM\{key}", ("", Class));
        if (now.Length > 0)
            system.Registry.Add($@"HKCU\{key}", (now is Class ? "" : now, now));
        var before = system.Registry.Snapshot;
        var copy = new MenuCopy(Origin, [Classic(place, folder, name, folder is "shell" ? Off : new CopiedKey("", [Text("", $"-{Class}")], []))]);

        // Act
        CopyCheck.Check(copy);
        var comparer = CopyScenes.ComparerOf(system);
        var comparison = comparer.Compare(copy, isOwn: false);
        var difference = comparison.Differences.Single(difference => difference.Copied is not null);

        // Assert
        difference.CanBeRestored.Should().Be(isAllowed);
        difference.Starts.Should().BeEmpty();
        difference.NeedsAdministrator.Should().BeFalse();
        if (!isAllowed)
        {
            ((Action)(() => comparer.Plan(comparison, [difference], "copy"))).Should().Throw<CopyException>();
            return;
        }

        var writes = comparer.Plan(comparison, [difference], "copy").Writes;
        new ChangeWriter(system.Registry).Write(writes);
        var user = system.Registry.Read(new RegistryLocation(Hive.CurrentUser, key))!;
        user.Values.Keys.Should().BeEquivalentTo(folder is not "shell" ? [""] : now is "Icon" ? ["Icon", "LegacyDisable"] : ["LegacyDisable"]);
        if (now is Class)
            system.Registry.Read(new RegistryLocation(Hive.CurrentUser, key.Replace("ContextMenuHandlers", "-ContextMenuHandlers", StringComparison.Ordinal)))!.Values[""].Text.Should().Be(Class, "it is only put aside");
        new ChangeWriter(system.Registry).Write(writes.Reversed);
        system.Registry.Snapshot.Should().Be(before);
    }

    public static TheoryData<string, string, string, string, string> Foreign => new()
    {
        { "exefile", "shell", "runas", "Icon", "" },
        { "exefile", "shell", "runas", "", "Evil" },
        { "exefile", Handlers, "Tool", "", "{ABCDEF01-2222-3333-4444-666666666666}" },
        { "exefile", Handlers, Class, "", "-" }, // the key alone names a class
        { @"exefile\shell\Tool", "shell", "In", "LegacyDisable", "" },
        { @"CLSID\{645FF040-5081-101B-9F08-00AA002F954E}", "shell", "open", "LegacyDisable", "" },
        { "CLSID", "shell", "open", "LegacyDisable", "" },
        { "Folder", "shell", "open", "LegacyDisable", "" },
        { @"exefile\DefaultIcon", "shell", "open", "LegacyDisable", "" },
    };

    [Theory]
    [MemberData(nameof(Foreign))]
    public void AnythingElseOfWhatRuns_IsRefused(string place, string folder, string name, string value, string text)
    {
        // Act
        var check = () => CopyCheck.Check(new MenuCopy(Origin, [Classic(place, folder, name, new CopiedKey("", [Text(value, text)], []))]));

        // Assert
        check.Should().Throw<CopyException>().Which.Failure.Should().Be(CopyFailure.Foreign);
    }

    [Theory]
    [InlineData("LegacyDisable", "", null, true)]
    [InlineData("LegacyDisable", null, "", true)]
    [InlineData("HideBasedOnVelocityId", null, 0x639bc8, true)]
    [InlineData("HideBasedOnVelocityId", null, 0, false)] // it would show what is hidden for all users
    [InlineData("CommandFlags", 0x20, null, false)]
    [InlineData("Extended", null, "", true)]
    [InlineData("Extended", "", null, true)]
    [InlineData("Icon", null, "", false)]
    [InlineData("", null, "Evil", false)]
    public void ValueOfACommandOfPrograms_IsWritten_OnlyWhenItHidesIt(string name, object? before, object? after, bool isAllowed)
    {
        // Arrange
        const string key = $@"{Classes}\exefile\shell\runas";
        var registry = new FakeRegistry().Add($@"HKLM\{key}").Add($@"HKLM\{Classes}\exefile\shell\open\command", ("", "x")).Add($@"HKCU\{key}", before is null ? [] : [(name, before)]);

        // Act
        var allows = (Hive hive) => CopyKeys.Allow(registry, [new ValueWrite(new RegistryLocation(hive, key), name, hive is Hive.CurrentUser ? Value(before) : null, Value(after))]);

        // Assert
        allows(Hive.CurrentUser).Should().Be(isAllowed);
        allows(Hive.LocalMachine).Should().BeFalse("nothing of that is changed for all users");

        static RegistryValue? Value(object? value) => value switch { null => null, int number => RegistryValue.OfNumber(number), _ => RegistryValue.OfText((string)value) };
    }

    [Fact]
    public void LockedItems_AreInTheCopy_WithWhatTheUserHasOfThem()
    {
        // Arrange
        var system = CopyScenes.Full();

        // Act
        var copy = CopyScenes.CopyOf(system);

        // Assert
        copy.HasItemsLockedForAll.Should().BeTrue();
        copy.Items.OfType<CopiedClassic>().Where(item => item.IsOnlyMark).Select(item => item.Name).Should().Equal("pin");
        copy.Items.OfType<CopiedClassic>().Where(item => item.Place == "exefile").Select(item => (item.Name, item.Parts.Count, item.Parts[0].IsForAll, string.Join(", ", item.Parts[0].Key.Values.Select(value => value.Name))))
            .Should().BeEquivalentTo([("runas", 1, false, ""), ("pin", 1, false, "LegacyDisable"), ("Compatibility", 1, false, "")]);
        copy.Items.OfType<CopiedClassic>().Single(item => item.Name == "OffForMe").Parts.Select(part => (part.IsForAll, part.IsAside)).Should().BeEquivalentTo([(true, false), (false, true), (false, false)]);
    }

    /// <summary>One made before this app turned anything off for the user alone where it is locked for all.</summary>
    [Fact]
    public void OlderCopy_SaysNothingOfLockedItems_AndNothingFollowsFromThat()
    {
        // Arrange
        var system = CopyScenes.Full();
        var copy = CopyScenes.CopyOf(system);
        var older = copy with { HasItemsLockedForAll = false, Items = [.. copy.Items.Where(item => item is not CopiedClassic { Place: "exefile" })] };
        system.Registry.Add($@"HKLM\{Classes}\exefile\shell\new", ("", "New one")).Add($@"HKLM\{Classes}\exefile\shell\new\command", ("", "x"));

        // Act
        var comparer = CopyScenes.ComparerOf(system);
        var (withOlder, withNewer) = (comparer.Compare(older, isOwn: true), comparer.Compare(copy, isOwn: true));

        // Assert
        withOlder.Differences.Should().BeEmpty();
        var added = withNewer.Differences.Should().ContainSingle().Subject;
        (added.Kind, added.Item!.Name, added.CanBeRestored).Should().Be((DifferenceKind.New, "New one", true));
        comparer.Plan(withNewer, [added], "copy").Writes.Should().NotBeEmpty().And.OnlyContain(write => ((RegistryWrite)write).Key.Hive == Hive.CurrentUser);
    }

    /// <summary>An older copy has the key of the user as a part, as a newer one does: it was an item of its own then.</summary>
    [Theory]
    [InlineData("*", null)]
    [InlineData("txtfile", "Text Document")]
    public void MarkOfAnItemThatIsNotHere_IsRestored_ForWhenItComes(string place, string? nameHere)
    {
        // Arrange
        var system = CopyScenes.Full();
        system.Registry.Add($@"HKLM\{Classes}\txtfile", ("FriendlyTypeName", "Text Document"));
        var copy = new MenuCopy(Origin, [Classic(place, "shell", "Away", Off)]);

        // Act
        var comparer = CopyScenes.ComparerOf(system);
        var comparison = comparer.Compare(copy, isOwn: true);
        var difference = comparison.Differences.Single(difference => difference.Copied is not null);
        new ChangeWriter(system.Registry).Write(comparer.Plan(comparison, [difference], "copy").Writes);

        // Assert
        (difference.Kind, difference.Item).Should().Be((DifferenceKind.NotHere, null));
        (difference.Place!.ClassKey, difference.Place.Name).Should().Be((place, nameHere));
        comparer.Compare(copy, isOwn: true).Differences.Should().NotContain(other => other.Copied != null);
        system.ReadCatalog().Items.Should().NotContain(item => item.Name == "Away");
    }

    /// <summary>Two programs may write the name of one key in their own way, and to Windows it is one.</summary>
    [Theory]
    [InlineData("shell", "Tool", "tool")]
    [InlineData(Handlers, "Tool", "tool")]
    public void ItemOfBothHives_WhoseKeysAreWrittenInOtherLetters_IsWholeInTheCopy(string folder, string ofUser, string ofAll)
    {
        // Arrange
        var system = CopyScenes.Full();
        foreach (var key in new[] { $@"HKCU\{Classes}\Drive\{folder}\{ofUser}", $@"HKLM\{Classes}\Drive\{folder}\{ofAll}" })
            system.Registry.Add(key, ("", folder is "shell" ? "Tool" : Class)).Add($@"{key}\command", ("", @"C:\tool.exe"));
        new ChangeWriter(system.Registry).Write(system.PlannerOf(system.ReadCatalog()).ForSeveral(ChangeKind.TurnOff, [.. system.ReadCatalog().Items.Where(item => item.RegisteredIn?.Name is "Tool" or "tool" && item.Places.Contains(MenuPlace.Drive))]).Writes);

        // Act
        var made = CopyScenes.MadeOf(system);

        // Assert
        made.LeftOut.Should().BeEmpty();
        CopyCheck.Check(made.Copy);
        CopyScenes.ComparerOf(system).Compare(made.Copy, isOwn: true).Differences.Should().BeEmpty();
    }

    /// <summary>A command that somebody has made for programs with another editor is the user's own, and in no copy.</summary>
    [Fact]
    public void ItemThatACopyCannotHold_IsNotNew_ButAnotherThatComesLaterIs()
    {
        // Arrange
        var system = CopyScenes.Full();
        Add("Mine");
        var made = CopyScenes.MadeOf(system);

        // Act
        CopyCheck.Check(made.Copy);
        var before = CopyScenes.ComparerOf(system).Compare(made.Copy, isOwn: true);
        Add("Theirs");
        var after = CopyScenes.ComparerOf(system).Compare(made.Copy, isOwn: true);

        // Assert
        made.LeftOut.Should().Equal("Mine");
        before.Differences.Should().BeEmpty();
        after.Differences.Select(difference => (difference.Kind, difference.Item!.Name)).Should().Equal((DifferenceKind.New, "Theirs"));
        CopyScenes.CopyOf(CopyScenes.Full()).LeftOut.Should().BeNull("then an older version of the app reads the file as well");

        void Add(string name) => system.Registry.Add($@"HKCU\{Classes}\exefile\shell\{name}", ("", name)).Add($@"HKCU\{Classes}\exefile\shell\{name}\command", ("", @"C:\tool.exe"));
    }

    private static CopiedClassic Classic(string place, string folder, string name, CopiedKey key) => new(place, folder, name, [new CopiedPart(IsForAll: false, IsAside: false, key)], []);

    private static CopiedValue Text(string name, string text) => new(name, RegistryValueType.Text, text, Bytes: null);
}
