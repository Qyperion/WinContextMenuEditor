using AwesomeAssertions;

using WinContextMenuEditor.Application.Advice;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Advice;

public class AdviserTests
{
    private const string Classes = RegistryLocation.Classes;
    private const string PlayTo = "{7AD84985-87B4-4A16-BE58-8B72A5B390F7}";

    private static readonly MenuPlace Programs = new("exefile");
    private static readonly MenuFact Copilot = Fact("AskCopilot");
    private static readonly MenuFact ExtractAll = Fact("ExtractAll");
    private static readonly MenuFact WorkFolders = Fact("WorkFolders");

    private readonly FakeClock _clock = new();
    private readonly FakeSeenMenus _seen = new();
    private readonly FakeSystem _system = new();
    private readonly FakeChangeLog _log;

    public AdviserTests()
    {
        _log = new FakeChangeLog { Clock = _clock };
        _system.Registry.Clock = _clock;
        _system.Registry.Add(@"HKCU\Software").Add(@"HKLM\Software").Add($@"HKLM\{Classes}\.mp4").Add($@"HKLM\{Classes}\.mkv");
    }

    /// <summary>One of each kind of items that is suggested, and what a program does to turn it on again.</summary>
    public static TheoryData<string> Kinds => ["AskCopilot", "CastToDevice", "AddToFavorites", "Share", "SendToMyPhone", "NewBitmap", "SendToMail"];

    private ChangeRunner Runner => new(_system.Registry, _system.Files, new ChangeWriter(_system.Registry, _system.Files), new ChangeWriter(_system.Registry), _log, _clock);

    [Fact]
    public void OneLine_StandsForTheItemInBothMenusAndInAllPlaces()
    {
        // Arrange
        _system.WithStoreCommands();
        CastToDevice();

        // Act
        var suggestions = Suggestions();

        // Assert
        suggestions.Select(suggestion => (suggestion.Known.Id, suggestion.Items.Count, suggestion.IsOn)).Should().Equal(("CastToDevice", 2, true), ("Share", 3, true), ("SendToMyPhone", 1, true));
    }

    /// <summary>The first versions of this app wrote a mark that did nothing. What it was written to is still in the menu, and is suggested still.</summary>
    [Fact]
    public void CommandsOfWindows_CountAsOff_OnlyWhereTheyAre_AndOnePressIsEnoughForIt()
    {
        // Arrange
        _system.WithStoreCommands().Registry.Add(StoreScenes.Share, (StoreScenes.Mark, StoreScenes.Hidden)).Add(StoreScenes.ShareWith, (StoreScenes.Mark, StoreScenes.Hidden)).Add(StoreScenes.SendToMyPhone, (StoreScenes.Mark, StoreScenes.Hidden));
        var before = Suggestions();

        // Act
        var plan = Plan(before, isOn: false);
        var change = Runner.Make(plan);
        var after = Suggestions();

        // Assert
        before.Should().AllSatisfy(suggestion => (suggestion.IsOn, suggestion.NeedsAdministrator, suggestion.Locked.Count).Should().Be((true, true, 0)));
        plan.LeftAlone.Should().BeEmpty();
        plan.Writes.Select(write => (write.Place, (write as ValueWrite)?.Name)).Should().OnlyHaveUniqueItems("Share is turned off once for both menus").And.Contain((StoreScenes.ShareWith, StoreScenes.Handler)).And.NotContain((StoreScenes.Share, StoreScenes.Mark));
        after.Should().HaveCount(2).And.AllSatisfy(suggestion => suggestion.IsOn.Should().BeFalse());
        Runner.Make(Plan(after, isOn: true));
        Suggestions().Should().HaveCount(2).And.AllSatisfy(suggestion => suggestion.Items.Should().OnlyContain(item => item.State == MenuItemState.Enabled));
        change.KnownItems.Should().Equal("Share", "SendToMyPhone");
    }

    [Fact]
    public void NothingKnown_NothingIsSuggested()
    {
        // Arrange
        _system.Registry.Add($@"HKLM\{Classes}\*\shell\Tool\command", ("", "tool.exe"));

        // Act
        var suggestions = Suggestions();

        // Assert
        suggestions.Should().BeEmpty();
    }

    [Fact]
    public void ItemThatIsOffInPart_CountsAsOn_AndTheRestIsTurnedOff()
    {
        // Arrange
        CastToDevice();
        var both = Suggestions().Single();
        Make(Plan([both with { Items = [both.Items.Single(item => item.Places.Contains(new MenuPlace(@"SystemFileAssociations\.mp4")))] }], isOn: false).Writes);

        // Act
        var suggestion = Suggestions().Single();
        var plan = Plan([suggestion], isOn: false);
        Make(plan.Writes);

        // Assert
        suggestion.IsOn.Should().BeTrue();
        plan.Items.Should().ContainSingle().Which.Places.Should().Equal(new MenuPlace(@"SystemFileAssociations\.mkv"));
        Suggestions().Single().Should().Match<Suggestion>(after => !after.IsOn && after.Items.Count == 2);
    }

    [Fact]
    public void ItemThatThisAppDoesNotChange_IsNoReasonForALine_ButIsToldOnTheLineOfTheOthers()
    {
        // Arrange
        PinToStart();
        _system.Registry.Add($@"HKLM\{Classes}\exefile\shellex\ContextMenuHandlers\{{1D27F844-3A1F-4410-85AC-14651078412D}}", ("", "Compatibility"));

        // Act
        var suggestion = Suggestions().Should().ContainSingle().Subject;

        // Assert
        Catalog().AllItems.Count(item => item.Lock is ItemLock.RunsPrograms).Should().Be(2);
        PlacesOf(suggestion.Items).Should().Equal(MenuPlace.Folder);
        PlacesOf(suggestion.Locked).Should().Equal(Programs);
        PlacesOf(suggestion.Staying).Should().Equal(Programs);
    }

    [Fact]
    public void ItemThatIsTurnedOffInPart_NamesWhatStays_BeforeAndAfter()
    {
        // Arrange
        PinToStart();

        // Act
        var plan = Plan(Suggestions(), isOn: false);
        Make(plan.Writes);
        var after = Suggestions().Single();

        // Assert
        PlacesOf(plan.Items).Should().Equal(MenuPlace.Folder);
        PlacesOf(plan.LeftAlone).Should().Equal(Programs);
        plan.LeftAlone.Select(plan.NameOf).Should().Equal("<PinToStart>");
        (plan.Subject, plan.ItemCount).Should().Be(("<PinToStart>", 1));
        after.IsOn.Should().BeFalse("nothing is left that could be turned off");
        PlacesOf(after.Staying).Should().Equal(Programs);
        PlacesOf([.. CatalogPage.OfKnown(Catalog(), after.Known, hidesTurnedOff: false).Groups.SelectMany(group => group.Items)]).Should().BeEquivalentTo([MenuPlace.Folder, Programs]);
    }

    [Fact]
    public void LockedItemThatIsOff_DoesNotStayInTheMenus_ButIsNotTurnedOnWithTheOthers()
    {
        // Arrange
        PinToStart();
        _system.Registry.Add($@"HKLM\{RegistryLocation.BlockedClasses}", ("{470C0EBD-5D73-4D58-9CED-E91E22E23282}", ""));
        var off = Suggestions().Single();
        _system.Registry.DeleteValue(new RegistryLocation(Hive.LocalMachine, RegistryLocation.BlockedClasses), "{470C0EBD-5D73-4D58-9CED-E91E22E23282}");
        Make(Plan(Suggestions(), isOn: false).Writes);

        // Act
        var plan = Plan(Suggestions(), isOn: true);

        // Assert
        (off.IsOn, off.Items.Count, off.Locked.Count, off.Staying.Count).Should().Be((false, 2, 0, 0), "to let go of the class brings back both");
        PlacesOf(plan.Items).Should().Equal(MenuPlace.Folder);
        plan.LeftAlone.Should().BeEmpty("it is on already");
    }

    [Theory]
    [InlineData("none", false)]
    [InlineData("extension · * · 7-Zip · {23170F69-40C1-278A-1000-000100020000}", true)]
    [InlineData("extension · * · WinRAR · {B41DB860-64E4-11D2-9906-E49FADC173CA}", true)]
    [InlineData("extension · * · WinRAR32 · {B41DB860-8EE4-11D2-9906-E49FADC173CA}", true)]
    [InlineData("package · WinRAR.ShellExtension_d9ma7nkbkv4rp · {B41DB860-64E4-11D2-9906-E49FADC173CA} · ATopItemWinRAR", true)]
    [InlineData("package · 40174MouriNaruto.NanaZip_gnj4mf6z9tkrc · {469D94E9-6AF4-4395-B396-99B1308F8CE5} · NanaZip", true)]
    [InlineData("package · 40174MouriNaruto.NanaZipPreview_gnj4mf6z9tkrc · {CAE3F1D4-7765-4D98-A060-52CD14D56EAB} · NanaZip", true)]
    [InlineData("extension of dragging · Directory · 7-Zip · {23170F69-40C1-278A-1000-000100020000}", false)]
    [InlineData("extension · * · Bandizip · {5B69A6B4-393B-459C-8EBB-214237A9E7AC}", false)]
    public void ExtractAll_IsSuggestedOnlyBesideAnotherProgramThatUnpacks(string beside, bool isSuggested)
    {
        // Arrange
        ExtractAll.PutInto(_system);
        if (beside.Split(" · ") is [var kind, var one, var two, var three])
            new MenuFact(kind, one, two, three).PutInto(_system);

        // Act
        var suggestions = Suggestions();

        // Assert
        suggestions.Select(suggestion => suggestion.Known.Id).Should().Equal(isSuggested ? ["ExtractAll"] : []);
    }

    /// <summary>It would be the only way left to unpack.</summary>
    [Fact]
    public void ExtractAll_IsNotSuggestedBesideOneThatExplorerCannotLoad()
    {
        // Arrange
        const string library = @"C:\7-Zip\7-zip.dll", classId = "{23170F69-40C1-278A-1000-000100020000}";
        ExtractAll.PutInto(_system);
        new MenuFact("extension", "*", "7-Zip", classId).PutInto(_system);
        _system.WithFile(library).Registry.Add($@"HKLM\Software\Classes\CLSID\{classId}\InprocServer32", ("", library));

        // Act
        var before = Suggestions();
        _system.Fits[library] = LibraryFit.Foreign;
        var after = Suggestions();

        // Assert
        before.Select(suggestion => suggestion.Known.Id).Should().Equal("ExtractAll");
        after.Should().BeEmpty();
    }

    [Fact]
    public void ExtractAll_IsNotSuggestedBesideOneThatIsOff_ButCanBeTurnedOnWithoutAny()
    {
        // Arrange
        ExtractAll.PutInto(_system);
        new MenuFact("extension", "*", "7-Zip", "{23170F69-40C1-278A-1000-000100020000}").PutInto(_system);
        var before = Suggestions();
        Make(_system.PlannerOf(Catalog()).TurnOff([.. Catalog().Items.OfType<ShellExtension>().Where(item => item.Key.Name == "7-Zip")], "7-Zip").Writes);

        // Act
        var beside = Suggestions();
        Make(Plan(before, isOn: false).Writes);
        var after = Suggestions();

        // Assert
        beside.Should().BeEmpty();
        after.Should().ContainSingle("there has to be a way back").Which.IsOn.Should().BeFalse();
    }

    [Fact]
    public void WhatACompanyUses_IsSuggestedAtHomeOnly_ButCanBeTurnedOnAnywhere()
    {
        // Arrange
        WorkFolders.PutInto(_system);
        Fact("AlwaysAvailableOffline").PutInto(_system);

        // Act
        var (atHome, atWork) = (Suggestions(), Suggestions(isAtWork: true));
        Make(Plan(atHome, isOn: false).Writes);

        // Assert
        atHome.Select(suggestion => suggestion.Known.Id).Should().Equal("WorkFolders", "AlwaysAvailableOffline");
        atWork.Should().BeEmpty();
        Suggestions(isAtWork: true).Should().HaveCount(2).And.OnlyContain(suggestion => !suggestion.IsOn);
    }

    [Fact]
    public void SeveralSuggestions_AreOneChange_ThatIsCountedAndNamedAsTheUserReadThem_AndUndoneWhole()
    {
        // Arrange
        CastToDevice();
        Copilot.PutInto(_system);
        Fact("SendToMail").PutInto(_system);
        var before = $"{_system.Registry.Snapshot}\n{_system.Files.Snapshot}";

        // Act
        var plan = Plan(Suggestions(), isOn: false);
        var change = Runner.Make(plan);

        // Assert
        (plan.Kind, plan.Subject, plan.Items.Count, plan.ItemCount, plan.NeedsAdministrator).Should().Be((ChangeKind.TurnOff, "", 4, 3, false));
        change.ItemNames.Should().BeEquivalentTo("<AskCopilot>", "<CastToDevice>", "<SendToMail>");
        change.KnownItems.Should().BeEquivalentTo(["AskCopilot", "CastToDevice", "SendToMail"], "the names are texts of the app, which may speak another language later");
        change.ItemCount.Should().Be(3);
        Suggestions().Should().HaveCount(3).And.OnlyContain(suggestion => !suggestion.IsOn);
        Runner.Run(Runner.Plan(change));
        $"{_system.Registry.Snapshot}\n{_system.Files.Snapshot}".Should().Be(before);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SingleSuggestion_IsTheSubject_HoweverManyItemsItIs(bool isOn)
    {
        // Arrange
        CastToDevice();
        if (isOn)
            Make(Plan(Suggestions(), isOn: false).Writes);

        // Act
        var plan = Plan(Suggestions(), isOn);

        // Assert
        (plan.Kind, plan.Subject, plan.Items.Count, plan.ItemCount).Should().Be((isOn ? ChangeKind.TurnOn : ChangeKind.TurnOff, "<CastToDevice>", 2, 1));
        plan.ToKeep(Guid.Empty, default).ItemNames.Should().BeNull("the subject says it");
        plan.KnownItems.Should().Equal("CastToDevice");
    }

    [Fact]
    public void SuggestionThatIsOffByNow_IsNotCounted()
    {
        // Arrange
        CastToDevice();
        Copilot.PutInto(_system);
        var read = Suggestions();
        Make(Plan(read.Where(suggestion => suggestion.Known.Id == "AskCopilot").ToList(), isOn: false).Writes);

        // Act
        var plan = Plan(read, isOn: false);

        // Assert
        (plan.Subject, plan.ItemCount).Should().Be(("<CastToDevice>", 1));
    }

    [Fact]
    public void WhatDisappearsWithIt_IsToldBefore_AndByTheNameTheUserKnows()
    {
        // Arrange
        Copilot.PutInto(_system);
        Fact("EditInNotepad").PutInto(_system);
        new MenuFact("package", "NotepadPlusPlus_2247w0b46hfww", "{E6950302-61F0-4FEB-97DB-855E30D4A991}", "EditWithNotepadPlusPlus").PutInto(_system);

        // Act
        var plan = Plan(Suggestions().Where(suggestion => suggestion.Known.Id == "AskCopilot").ToList(), isOn: false);

        // Assert
        plan.LeftOut.Select(plan.NameOf).Should().BeEquivalentTo("<EditInNotepad>", "EditWithNotepadPlusPlus");
        plan.LeftOut.Should().AllSatisfy(command => command.LeftOut.Should().ContainSingle().Which.Place.Should().Be(MenuPlace.AllFiles));
    }

    [Fact]
    public void AdministratorIsNeeded_OnlyForWhatIsSwitched()
    {
        // Arrange
        PinToStart();
        _system.Registry.Add($@"HKCU\{Classes}\Drive\shellex\ContextMenuHandlers\Pin", ("", "{470C0EBD-5D73-4D58-9CED-E91E22E23282}"));
        var ofAll = Suggestions().Single();
        Make(Plan([ofAll with { Items = [.. ofAll.Items.Where(item => item is ClassicMenuItem { Key.Hive: Hive.LocalMachine })] }], isOn: false).Writes);

        // Act
        var ofUser = Suggestions().Single();
        Make(Plan([ofUser], isOn: false).Writes);
        var off = Suggestions().Single();

        // Assert
        (ofAll.NeedsAdministrator, ofUser.IsOn, ofUser.NeedsAdministrator).Should().Be((true, true, false));
        (off.IsOn, off.NeedsAdministrator).Should().Be((false, true), "all of it would be turned on");
    }

    [Fact]
    public void ItemOfAllUsers_NeedsNoAdministrator_UnlessItIsOffForAllOfThem()
    {
        // Arrange
        CastToDevice();
        var on = Suggestions().Single();
        Make(Plan([on], isOn: false).Writes);
        var off = Suggestions().Single();
        Make(_system.PlannerOf(Catalog()).ForSeveral(ChangeKind.TurnOffForAllUsers, [off.Items[0]]).Writes);

        // Act
        var offForAll = Suggestions().Single();

        // Assert
        (on.NeedsAdministrator, off.IsOn, off.NeedsAdministrator, offForAll.NeedsAdministrator).Should().Be((false, false, false, true));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void SuggestionThatAProgramTurnsOnAgain_IsToldAsTurnedOffByTheUser(string known)
    {
        // Arrange
        Fact(known).PutInto(_system);
        Look();
        Runner.Make(Plan(Suggestions(), isOn: false));
        Look().News.Should().BeEmpty("the user has done that");
        _clock.Pass(TimeSpan.FromHours(1));

        // Act
        TurnOnFromOutside(known);
        var news = Look().News;

        // Assert
        news.Should().ContainSingle().Which.Should().Match<NewsEntry>(entry => entry.Kind == NewsKind.TurnedOn && entry.WasOffByUser);
    }

    private NewsLook Look() => new MenuNews(_system.Reader, _system.Registry, _system.Files, _log, _seen, _clock).Look(waitsForPrograms: false);

    private void TurnOnFromOutside(string known)
    {
        var user = new RegistryLocation(Hive.CurrentUser, Classes);
        switch (known)
        {
            case "AskCopilot":
                _system.Registry.DeleteValue(new RegistryLocation(Hive.CurrentUser, RegistryLocation.BlockedClasses), Copilot.Two);
                break;
            case "AddToFavorites":
                _system.Registry.DeleteValue(user.Child(@"*\shell\pintohomefile"), "ProgrammaticAccessOnly");
                break;
            case "Share":
                _system.Registry.DeleteValue(user.Child(StoreScenes.Sharing[(Classes.Length + 1)..]), "");
                break;
            case "SendToMyPhone":
                _system.Registry.Add(StoreScenes.SendToMyPhone, (StoreScenes.Handler, StoreScenes.SendToMyPhoneClass)); // an update of Windows writes its value anew
                break;
            case "SendToMail":
                _system.Files.Remove(@"SendTo\Mail Recipient.MAPIMail");
                Fact(known).PutInto(_system);
                break;
            default:
                Fact(known).PutInto(_system);
                break;
        }
    }

    /// <summary>Named by its class, as Windows has it for shortcuts: nothing turns that off for one user in one place.</summary>
    private void PinToStart()
    {
        _system.WithFileType(".exe", "exefile").Registry.Add($@"HKLM\{Classes}\.exe", ("", "exefile"));
        foreach (var place in new[] { MenuPlace.Folder, Programs })
            _system.Registry.Add($@"HKLM\{Classes}\{place.ClassKey}\shellex\ContextMenuHandlers\{{470C0EBD-5D73-4D58-9CED-E91E22E23282}}", ("", "Start Menu Pin"));
    }

    private static IEnumerable<MenuPlace> PlacesOf(IReadOnlyList<MenuItem> items) => items.SelectMany(item => item.Places);

    private void CastToDevice()
    {
        foreach (var type in new[] { ".mp4", ".mkv" })
            _system.Registry.Add($@"HKLM\{Classes}\SystemFileAssociations\{type}\shellex\ContextMenuHandlers\PlayTo", ("", PlayTo));
    }

    private static MenuFact Fact(string known) => MenuFact.Suggested.First(entry => entry.Known == known).Fact;

    private MenuCatalog Catalog() => _system.ReadCatalog(new CatalogScope(HasAllTypes: true));

    private IReadOnlyList<Suggestion> Suggestions(bool isAtWork = false) => Adviser.In(Catalog(), isAtWork);

    private ChangePlan Plan(IReadOnlyList<Suggestion> suggestions, bool isOn) => Adviser.Switch(_system.PlannerOf(Catalog()), suggestions, isOn, known => $"<{known.Id}>");

    private void Make(IReadOnlyList<ChangeWrite> writes) => new ChangeWriter(_system.Registry, _system.Files).Write(writes);
}
