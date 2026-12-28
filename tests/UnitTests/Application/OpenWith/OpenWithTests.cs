using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Policies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.OpenWith;

public class OpenWithTests
{
    private readonly FakeSystem _system = new();

    private string Programs => string.Join(", ", _system.ReadCatalog().Items.OfType<OpenWithItem>().OrderBy(item => item.Name, StringComparer.Ordinal)
        .Select(item => item.State is MenuItemState.Disabled ? $"({item.Name})" : item.Name));

    [Theory]
    [InlineData("open with: turn off", "(Editor), (Hidden), Viewer")]
    [InlineData("open with: turn on", "Editor, Hidden, Viewer")]
    [InlineData("open with: add", "(Hidden), Editor, New program, Viewer")]
    [InlineData("open with: delete", "(Hidden), Editor")]
    public void List_IsAsTheUserLeftIt(string action, string expected)
    {
        // Arrange
        var (prepare, plan) = SpecialMenuActions.All[action];
        prepare(_system);

        // Act
        new ChangeWriter(_system.Registry).Write(plan(_system.PlannerOf(_system.ReadCatalog()), _system).Writes);

        // Assert
        Programs.Split(", ").Should().BeEquivalentTo(expected.Split(", "));
    }

    /// <summary>The program opens files by its own key, and its commands are in their menu then: one that is off for the user has a mark there.</summary>
    [Fact]
    public void ProgramOfAllUsers_StaysThat_WhenOneOfItsCommandsIsOffForTheUser()
    {
        // Arrange
        const string key = @"HKLM\Software\Classes\Applications\editor.exe";
        SpecialMenuActions.OpenWith(_system);
        _system.WithFileType(".made", @"Applications\editor.exe").Registry.Add(@"HKCU\Software\Classes").Add(@"HKLM\Software\Classes\.made").Add($@"{key}\shell\print", ("", "Print")).Add($@"{key}\shell\print\command", ("", @"C:\editor.exe /p ""%1"""));
        var before = Editor();

        // Act
        new ChangeWriter(_system.Registry).Write(_system.PlannerOf(Read()).ForSeveral(ChangeKind.TurnOff, [Read().AllItems.Single(item => item.RegisteredIn?.Name == "print")]).Writes);
        var after = Editor();
        _system.Registry.Add(@"HKCU\Software\Classes\Applications\editor.exe", ("FriendlyAppName", "Mine"));
        var ofBoth = Editor();

        // Assert
        _system.Registry.Read(new RegistryLocation(Hive.CurrentUser, @"Software\Classes\Applications\editor.exe\shell\print")).Should().NotBeNull();
        after.Should().BeEquivalentTo(before);
        (after.Key.Hive, after.OtherHiveKey, after.NeedsAdministrator).Should().Be((Hive.LocalMachine, null, true));
        ofBoth.Key.Hive.Should().Be(Hive.CurrentUser, "that key says something of the program");

        MenuCatalog Read() => _system.ReadCatalog(new CatalogScope(HasAllTypes: true));

        OpenWithItem Editor() => Read().Items.OfType<OpenWithItem>().Single(item => item.Key.Name == "editor.exe");
    }

    [Fact]
    public void Programs_AreNamedAsWindowsNamesThem_AndThoseWithoutACommandAreLeftOut()
    {
        // Arrange
        SpecialMenuActions.OpenWith(_system);
        _system.WithFile(@"C:\other.exe", new FileDetails("Other", null, "Other program"))
            .Registry.Add(@"HKLM\Software\Classes\Applications\alias.exe", ("FriendlyAppName", "Not heeded")).Add(@"HKLM\Software\Classes\Applications\alias.exe\shell\open\command", ("", @"C:\other.exe %1"));

        // Act
        var items = _system.ReadCatalog().Items.OfType<OpenWithItem>().ToList();

        // Assert
        items.Select(item => (item.Key.Name, item.Name)).Should().BeEquivalentTo(new[]
        {
            ("editor.exe", "Editor"), ("hidden.exe", "Hidden"), ("viewer.exe", "Viewer"), ("alias.exe", "Other program"),
        });
        items.Where(item => item.CanBeDeleted).Select(item => item.Name).Should().Equal("Viewer");
        _system.PlannerOf(_system.ReadCatalog()).OpenWith.Has(@"D:\Editor.exe").Should().BeTrue();
        _system.PlannerOf(_system.ReadCatalog()).OpenWith.Has(@"D:\empty.exe").Should().BeFalse("nothing would start it");
        CatalogPage.ByApp(_system.ReadCatalog(), hidesTurnedOff: false).Count.Should().Be(0, "to be offered is no item of an app");
    }

    [Theory]
    [InlineData("")]
    [InlineData(@"\editor.exe")]
    [InlineData(@"\editor.exe\shell")]
    public void KeyThatMayNotBeRead_IsAGap_AndTheOthersAreListed(string denied)
    {
        // Arrange
        const string programs = @"HKLM\Software\Classes\Applications";
        SpecialMenuActions.OpenWith(_system);
        _system.Registry.Deny(programs + denied);

        // Act
        var catalog = _system.ReadCatalog();

        // Assert
        catalog.Gaps.Should().Equal(new ReadProblem(ReadProblemKind.KeyUnreadable, programs + denied));
        catalog.Items.OfType<OpenWithItem>().Select(item => item.Name).Should().Contain("Viewer").And.NotContain("Editor");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ProgramThatIsUninstalledMeanwhile_KeepsNoOtherFromBeingListed(int reads)
    {
        // Arrange
        SpecialMenuActions.OpenWith(_system);
        _system.Registry.LoseAfter(reads, @"HKLM\Software\Classes\Applications\editor.exe");

        // Act
        var items = _system.ReadCatalog().Items;

        // Assert
        items.Select(item => item.Name).Should().Contain("Viewer");
    }

    [Theory]
    [InlineData(null, null, false)]
    [InlineData(1, null, true)]
    [InlineData(null, 1, true)]
    [InlineData(0, 1, false)] // what is set for all comes first
    public void Policy_IsReadAsWindowsReadsIt(int? ofAll, int? ofUser, bool isSet)
    {
        // Arrange
        foreach (var (hive, number) in new[] { ("HKLM", ofAll), ("HKCU", ofUser) })
        {
            if (number is { } value)
                _system.Registry.Add($@"{hive}\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", ("NoDrivesInSendToMenu", value));
        }

        // Act & Assert
        _system.ReadCatalog().Policies.Contains(MenuPolicy.NoDrivesInSendTo).Should().Be(isSet);
        _system.ReadCatalog().Policies.Should().NotContain(MenuPolicy.NoStoreInOpenWith);
    }

    [Fact]
    public void PolicyThatMayNotBeRead_IsAGap_AndTheItemsAreListed()
    {
        // Arrange
        SpecialMenuActions.OpenWith(_system);
        _system.Registry.Deny(@"HKLM\Software\Policies\Microsoft\Windows\Explorer");

        // Act
        var catalog = _system.ReadCatalog();

        // Assert
        catalog.Gaps.Should().ContainSingle().Which.Kind.Should().Be(ReadProblemKind.KeyUnreadable);
        catalog.Items.Should().NotBeEmpty();
    }

    [Theory]
    [InlineData(1, null, null)]
    [InlineData(1, 0, null)]
    [InlineData(null, 1, 0)] // the user may not write to the policies of their own
    [InlineData(1, 1, 0)]
    public void Policy_IsTakenAwayForAllUsers_AndOutdoesThatOfTheUser(int? ofAll, int? ofUser, int? expected)
    {
        // Arrange
        const string key = @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";
        foreach (var (hive, number) in new[] { ("HKLM", ofAll), ("HKCU", ofUser) })
            _system.Registry.Add($@"{hive}\{key}", number is { } value ? [("NoDrivesInSendToMenu", value)] : []);

        // Act
        var plan = _system.PlannerOf(_system.ReadCatalog()).Set(MenuPolicy.NoDrivesInSendTo, isSet: false);
        new ChangeWriter(_system.Registry).Write(plan.Writes);

        // Assert
        plan.Writes.Should().ContainSingle().Which.IsOfMachine.Should().BeTrue();
        _system.Registry.Read(new RegistryLocation(Hive.LocalMachine, key))!.Values.GetValueOrDefault("NoDrivesInSendToMenu")?.Number.Should().Be(expected);
        _system.ReadCatalog().Policies.Should().BeEmpty();
    }
}
