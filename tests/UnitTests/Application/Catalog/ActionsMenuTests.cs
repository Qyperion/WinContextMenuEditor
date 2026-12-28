using AwesomeAssertions;

using WinContextMenuEditor.Application.Advice;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.Application.Copies;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Catalog;

public class ActionsMenuTests
{
    private const string PolicyId = "f3a8c2d4-5b7e-4c9a-8f3d-1e2b3c4d5e6f";

    private readonly FakeSystem _system = new() { TextOf = id => id is "Actions" ? "AI actions of the app" : null };

    public ActionsMenuTests() => _system.Registry.Add(@"HKCU\Software").Add(@"HKLM\Software");

    [Fact]
    public void Actions_AreInTheModernMenuOfPictures_WithoutASwitch()
    {
        // Act
        var catalog = _system.WithActions().ReadCatalog();
        var item = catalog.Items.Should().ContainSingle().Subject;

        // Assert
        item.Should().BeOfType<ActionsMenu>();
        (item.Menu, item.State, item.Owner.IsWindows, item.CanBeSwitched, item.CanBeDeleted, item.CanBeTurnedOffForAll, item.NeedsAdministrator).Should().Be((MenuKind.Modern, MenuItemState.Enabled, true, false, false, false, false));
        item.Places.Select(place => place.ClassKey).Should().Equal(".jpg", ".jpeg", ".png");
        item.Targets.Should().Equal(ClickTarget.Files);
        PickedItems.Allows(item).Should().BeFalse();
        new[] { ".png", ".jpg", ".gif" }.Select(type => CatalogPage.OfType(_system.ReadCatalog(new CatalogScope(new FileType(type))), hidesTurnedOff: true).Count).Should().Equal(1, 1, 0);
        CatalogPage.ByApp(catalog, hidesTurnedOff: true).Groups.Cast<AppGroup>().Single().Name.Should().Be(OwnerApp.Windows);
    }

    [Theory]
    [InlineData(null, "AI actions", "AI actions", null)]
    [InlineData(null, "KI-Aktionen", "KI-Aktionen", null)]
    [InlineData("Дії ШІ (&N)", "AI actions", "Дії ШІ", "AI actions")]
    [InlineData("AI アクション(&N)", "AI actions", "AI アクション", "AI actions")]
    [InlineData("Дії ШІ", "KI-Aktionen", "Дії ШІ", "KI-Aktionen")]
    [InlineData("AI actions (&N)", "AI actions", "AI actions", null)]
    public void Name_IsThatOfWindows_OrThatOfTheApp_AndBothAreFound(string? ofWindows, string ofApp, string name, string? other)
    {
        // Arrange
        if (ofWindows is not null)
            _system.WithTextOfActions(ofWindows);
        _system.TextOf = id => id is "Actions" ? ofApp : null;

        // Act
        var item = _system.WithActions().ReadCatalog().Items.Single();

        // Assert
        (item.Name, item.RegisteredName, item.OtherName, item.KnownAs).Should().Be((name, name, other, null), "it is registered by no name that would have to be told");
        SearchQuery.Parse(ofApp)!.Matches(item).Should().BeTrue();
        SearchQuery.Parse(name)!.Matches(item).Should().BeTrue();
    }

    /// <summary>Only on some computers does Windows leave the submenu out once it has no actions.</summary>
    [Fact]
    public void Lock_SaysWhetherTheSettingsOfWindowsTakeItAway()
    {
        // Act
        var kept = _system.WithActions().ReadCatalog().Items.Single();
        _system.FeaturesOn.Add(59193521);
        var hidden = _system.ReadCatalog().Items.Single();

        // Assert
        (kept.Lock, hidden.Lock).Should().Be((ItemLock.KeptByWindows, ItemLock.UntilItsAppsAreOff));
        ItemLinks.Actions.OriginalString.Should().Be("ms-settings:appactions");
    }

    /// <summary>Nothing in the registry tells of it. What this app cannot tell for certain it does not claim.</summary>
    [Theory]
    [InlineData("a region where it is off", false)]
    [InlineData("a region that Windows does not know", false)]
    [InlineData("a computer without a region", false)]
    [InlineData("no program for actions", false)]
    [InlineData("a package that is none of Windows", false)]
    [InlineData("no list of packages", false)]
    [InlineData("no file of policies", false)]
    [InlineData("a file that is something else", false)]
    [InlineData("a list that is none", false)]
    [InlineData("no such policy", false)]
    [InlineData("a policy that is on for no more than some regions", true)]
    [InlineData("a policy that is on for other regions", false)]
    [InlineData("a policy without conditions", true)]
    [InlineData("a policy that is off", false)]
    [InlineData("a policy with another condition", false)]
    [InlineData("a policy that names both", false)]
    [InlineData("a policy that says nothing", false)]
    [InlineData("the menu that can be arranged", false)]
    public void Actions_AreToldOf_OnlyWhereWindowsHasThemForCertain(string what, bool isThere)
    {
        // Arrange
        var policy = what switch
        {
            "a policy that is on for no more than some regions" => """ "defaultState": "disabled", "conditions": { "region": { "enabled": ["ua", "us"] } }""",
            "a policy that is on for other regions" => """ "defaultState": "disabled", "conditions": { "region": { "enabled": ["UA"] } }""",
            "a policy without conditions" => """ "defaultState": "enabled" """,
            "a policy that is off" => """ "defaultState": "disabled" """,
            "a policy with another condition" => """ "defaultState": "enabled", "conditions": { "region": { "disabled": ["AT"] }, "edition": { "disabled": ["Home"] } }""",
            "a policy that names both" => """ "defaultState": "enabled", "conditions": { "region": { "disabled": ["AT"], "enabled": ["PL"] } }""",
            "a policy that says nothing" => """ "conditions": { "region": { "disabled": ["AT"] } }""",
            _ => null,
        };
        var policies = policy is not null ? $$"""{ "policies": [ { "guid": "{{{PolicyId}}}", {{policy}} } ] }"""
            : what switch
            {
                "a file that is something else" => "no such thing",
                "a list that is none" => """{ "policies": { "guid": 1 } }""",
                "no such policy" => ActionsScenes.Policies.Replace(PolicyId, "00000000-0000-0000-0000-000000000001", StringComparison.Ordinal),
                _ => ActionsScenes.Policies,
            };
        var system = what is "the menu that can be arranged" ? ArrangedScenes.Live() : _system;
        system.WithActions(
            what is "a region where it is off" ? "PL" : "US", policies,
            what is "no program for actions" ? "<Package />" : ActionsScenes.Manifest, what is "a package that is none of Windows" ? "Vendor.Tool_8wekyb3d8bbwe" : ActionsScenes.Family);
        switch (what)
        {
            case "a region that Windows does not know":
                system.Regions.Clear();
                break;
            case "a computer without a region":
                system.Registry.DeleteValue(StoreScenes.Key(ActionsScenes.Region), "DeviceRegion");
                break;
            case "no list of packages":
                system.HasNoPackageList = true;
                break;
            case "no file of policies":
                system.WithoutOnDisk(ActionsScenes.PoliciesFile);
                break;
        }

        // Act
        var catalog = system.ReadCatalog();

        // Assert
        catalog.Items.OfType<ActionsMenu>().Should().HaveCount(isThere ? 1 : 0);
    }

    [Fact]
    public void Actions_AreInNoSuggestion_NoChange_NoCopy_AndNoNews()
    {
        // Arrange
        var news = new MenuNews(_system.Reader, _system.Registry, _system.Files, new FakeChangeLog(), new FakeSeenMenus(), TimeProvider.System);
        news.Look(waitsForPrograms: false);
        var before = CopyScenes.CopyOf(_system);

        // Act
        var catalog = _system.WithActions().ReadCatalog();
        var item = catalog.Items.OfType<ActionsMenu>().Single();
        var plans = new[] { ChangeKind.TurnOff, ChangeKind.TurnOffForAllUsers, ChangeKind.Delete, ChangeKind.TurnOn }.Select(kind => _system.PlannerOf(catalog).ForSeveral(kind, [item, item])).ToList();
        var copy = CopyScenes.MadeOf(_system);

        // Assert
        Adviser.In(catalog, isAtWork: false).Should().BeEmpty();
        plans.Should().AllSatisfy(plan => plan.Writes.Should().BeEmpty());
        copy.LeftOut.Should().BeEmpty();
        copy.Copy.Items.Should().HaveCount(before.Items.Count);
        CopyScenes.ComparerOf(_system).Compare(before, isOwn: true).Differences.Should().BeEmpty("nobody has added it");
        news.Look(waitsForPrograms: false).News.Should().BeEmpty("an update of Windows or of this app brings it, and no program");
    }
}
