using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Clicked;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Looks;

public class LookQuestionTests
{
    private static readonly Guid Class = Guid.Parse("{11111111-2222-3333-4444-555555555555}");

    [Theory]
    [InlineData("*", "File.txt")]
    [InlineData("AllFilesystemObjects", "File.txt")]
    [InlineData("Directory", "Folder")]
    [InlineData("Folder", "Folder")]
    [InlineData(@"Directory\Background", "Folder")]
    [InlineData("DesktopBackground", "Desktop")]
    [InlineData("Drive", "Drive")]
    [InlineData(@"CLSID\{20D04FE0-3AEA-1069-A2D8-08002B30309D}", "ThisPC")]
    [InlineData(@"CLSID\{645FF040-5081-101B-9F08-00AA002F954E}", "RecycleBin")]
    [InlineData("LibraryFolder", "Library")]
    [InlineData(@"LibraryFolder\Background", "Library")]
    [InlineData(".PDF", "File.pdf")]
    [InlineData(@"SystemFileAssociations\.zip", "File.zip")]
    [InlineData(@"SystemFileAssociations\image", "File.png")]
    [InlineData(@"SystemFileAssociations\Directory.Image", "Folder")]
    [InlineData("Unknown", "File")]
    [InlineData("lnkfile", "Shortcut")]
    [InlineData(@"SystemFileAssociations\.exe", "Program")]
    [InlineData("exefile", "Program")]
    [InlineData("Some.Class", null)]
    [InlineData(@"SystemFileAssociations\.x/../../victim/thesis.docx", null)] // the name of a key, but no name of a file
    [InlineData(".x/../thesis.docx", null)]
    public void EveryPlace_HasASampleOfItsOwn(string place, string? expected)
    {
        // Act
        var question = LookQuestion.For(Extension(new MenuPlace(place)));

        // Assert
        (question?.Sample is { } sample ? $"{sample.Kind}{sample.Extension}" : null).Should().Be(expected);
        question?.Path.Should().BeNull();
    }

    [Theory]
    [InlineData("Some.Class")]
    [InlineData(@"SystemFileAssociations\.jpg")]
    [InlineData(@"SystemFileAssociations\image")]
    [InlineData(".JPG")]
    [InlineData("Directory", ".bmp", ".jpg", ".png")]
    public void ItemOfAType_IsAskedAboutThatType_WhateverElseItIsFor(params string[] places)
    {
        // Arrange
        var type = Type(".jpg", "Some.Class", @"SystemFileAssociations\.jpg", @"SystemFileAssociations\image");
        var item = TestItems.Packaged("Tool", places: places.Select(place => new MenuPlace(place)));

        // Act
        var question = LookQuestion.For(item, type)!;

        // Assert
        question.Sample.Should().Be(new LookSample(LookSampleKind.File, ".jpg"));
        question.Place.Should().Be(new MenuPlace(places is [var only] ? only : ".jpg"));
    }

    [Fact]
    public void KindOfFolders_AndAPlaceThatIsNotOfTheType_HaveTheirOwnSamples()
    {
        // Act and assert
        LookQuestion.For(Extension(new MenuPlace(@"SystemFileAssociations\Directory.Image")), Type("Directory.Image", @"SystemFileAssociations\Directory.Image"))!
            .Sample.Should().Be(new LookSample(LookSampleKind.Folder));
        LookQuestion.For(Extension(MenuPlace.Drive), Type(".jpg"))!.Sample.Should().Be(new LookSample(LookSampleKind.Drive));
    }

    [Fact]
    public void ItemOfSeveralPlaces_IsAskedAboutWhatIsClickedOnThePage()
    {
        // Arrange
        var command = TestItems.Packaged("Tool", places: [MenuPlace.AllFiles, MenuPlace.Directory, MenuPlace.DirectoryBackground, MenuPlace.Folder]);

        // Act and assert
        On(ClickTarget.Files).Should().Be((MenuPlace.AllFiles, LookSampleKind.File));
        On(ClickTarget.Folders).Should().Be((MenuPlace.Directory, LookSampleKind.Folder));
        On(ClickTarget.FolderBackground).Should().Be((MenuPlace.DirectoryBackground, LookSampleKind.Folder));
        On(ClickTarget.Desktop).Should().Be((MenuPlace.DirectoryBackground, LookSampleKind.Desktop), "the desktop has what the space in every folder has, but it is no folder");
        On(ClickTarget.Drives).Should().Be((MenuPlace.Folder, LookSampleKind.Drive), "a drive has what all folders have");

        (MenuPlace Place, LookSampleKind Kind)? On(ClickTarget target) => LookQuestion.For(command, target) is { Sample: { } sample } question ? (question.Place, sample.Kind) : null;
    }

    [Fact]
    public void ItemsThatNeedNoCodeToTell_AndThoseForDragging_AreNotAsked()
    {
        // Act and assert
        LookQuestion.For(TestItems.Verb("open")).Should().BeNull();
        LookQuestion.For(TestItems.Verb("open") with { HandlerClassId = Class }).Should().BeNull("the class only does the work");
        LookQuestion.For(Extension(MenuPlace.Directory) with { IsForDragging = true }).Should().BeNull();
        LookQuestion.For(Extension(MenuPlace.Directory) with { ClassId = null }).Should().BeNull();
    }

    [Fact]
    public void CommandNamedByCode_IsAskedForWhatItIsCalled_EachOfItsClassByItself()
    {
        // Arrange
        var (one, other) = (Named("one"), Named("other"));
        var (shifted, covered) = (Named("shifted") with { NeedsShift = true }, Named("covered"));
        var menu = Menu([one, other, shifted]);
        menu = menu with { Items = [.. menu.Items, Clicked(covered) with { CoveredBy = one }] };

        // Act
        var questions = LookTotals.QuestionsOf(menu);

        // Assert
        questions.Select(asked => (asked.Question.Code, asked.Question.Verb, asked.Question.Place)).Should().Equal(
            [(LookedCode.Verb, "one", MenuPlace.AllFiles), (LookedCode.Verb, "other", MenuPlace.AllFiles)], "the menu does not ask those it does not show");
        LookQuestion.For(shifted, menu)!.Verb.Should().Be("shifted", "it can be looked at all the same");
        LookQuestion.For(one)!.Sample.Should().Be(LookSample.Text);

        static ShellVerb Named(string name) => TestItems.Verb(name) with { HandlerClassId = Class, IsNamedByCode = true };
    }

    [Fact]
    public void ItemsOfAChosenFile_AreAskedAboutIt_AndAClassInTwoPlacesOnce()
    {
        // Arrange
        var (ofFiles, ofAll, off) = (Extension(MenuPlace.AllFiles), Extension(MenuPlace.AllObjects), Extension(MenuPlace.AllFiles, Guid.NewGuid()) with { DisableMarks = [new DisableMark(DisableMarkKind.Blocked, new RegistryLocation(Hive.CurrentUser, "x"), "y")] });
        var command = TestItems.Packaged("Tool", places: MenuPlace.AllFiles) with { ClassId = Class };
        var ofTarget = Extension(MenuPlace.Directory, Guid.NewGuid());
        var menu = Menu([command, ofFiles, ofAll, off, TestItems.Verb("open")], [ofTarget]);

        // Act
        var questions = LookTotals.QuestionsOf(menu);

        // Assert
        questions.Select(asked => asked.Item).Should().Equal(command, ofFiles, ofTarget);
        questions.Select(asked => (asked.Question.Code, asked.Question.Place, asked.Question.Path)).Should().Equal(
            (LookedCode.Command, MenuPlace.AllFiles, @"C:\a.lnk"), (LookedCode.Extension, MenuPlace.AllFiles, @"C:\a.lnk"), (LookedCode.Extension, MenuPlace.Directory, @"C:\target"));
        LookQuestion.For(ofAll, menu).Should().Be(questions[1].Question, "Windows makes the class once");
        LookQuestion.For(off, menu).Should().NotBeNull("what is turned off can be looked at all the same");
        LookQuestion.For(Extension(MenuPlace.Drive, Guid.NewGuid()), menu).Should().BeNull();
    }

    [Fact]
    public void Totals_AreOfWhatIsOn_AndNameTheSlowest()
    {
        // Arrange
        var command = TestItems.Packaged("App", places: MenuPlace.AllFiles);
        var (slow, crashing, missing) = (Extension(MenuPlace.AllFiles), Extension(MenuPlace.AllFiles, Guid.NewGuid()), Extension(MenuPlace.AllObjects, Guid.NewGuid()));
        var menu = Menu([command, slow, crashing, missing]);
        var known = new Dictionary<Guid, Look>
        {
            [command.ClassId] = Answered(first: 300, again: 4),
            [slow.ClassId!.Value] = Answered(first: 90, again: 50),
            [crashing.ClassId!.Value] = new Look(LookOutcome.Crashed, new LookAnswer(1000, 1000, Error: null, [])),
            [missing.ClassId!.Value] = new Look(LookOutcome.NotLoaded, new LookAnswer(1, Again: null, "no", [])),
        };

        // Act
        var totals = LookTotals.Of(menu, question => known.GetValueOrDefault(question.ClassId))!;

        // Assert
        totals.Modern.Should().Be(new MenuWait(4, 300));
        totals.Classic.Should().Be(new MenuWait(55, 391), "the classic menu has the commands of apps too");
        totals.Slowest.Should().Be(new SlowItem(slow, 50));
        totals.SlowestFirst.Should().Be(new SlowItem(command, 300));
        totals.Failed.Should().Equal(crashing);
    }

    [Fact]
    public void Totals_WaitForAllAnswers_AndCallNothingSlowThatIsNot()
    {
        // Arrange
        var (one, other) = (Extension(MenuPlace.AllFiles), Extension(MenuPlace.AllFiles, Guid.NewGuid()));
        var menu = Menu([one, other]);

        // Act
        var part = LookTotals.Of(menu, question => question.ClassId == Class ? Answered(5, 5) : null);
        var all = LookTotals.Of(menu, _ => Answered(first: LookTotals.Long - 1, again: 1))!;

        // Assert
        part.Should().BeNull();
        (all.Slowest, all.SlowestFirst, all.Modern).Should().Be((null, null, null));
        LookTotals.Of(Menu([TestItems.Verb("open")]), _ => null).Should().BeNull("there is nobody to ask");
    }

    [Fact]
    public void TotalsOfAThingThatIsGone_AccuseNobody()
    {
        // Arrange
        var (one, other, ofTarget) = (Extension(MenuPlace.AllFiles), Extension(MenuPlace.AllFiles, Guid.NewGuid()), Extension(MenuPlace.Directory, Guid.NewGuid()));
        var menu = Menu([one, other], [ofTarget]);

        // Act
        var ofThing = LookTotals.Of(menu, question => question.ClassId == Class ? Answered(500, 500) : NothingThere)!;
        var targetOnly = LookTotals.Of(menu, question => question.Path == @"C:\target" ? NothingThere : question.ClassId == Class ? Answered(5, 4) : new Look(LookOutcome.TimedOut, Answer: null))!;

        // Assert
        ofThing.Should().BeEquivalentTo(new LookTotals(Modern: null, Classic: null, Slowest: null, SlowestFirst: null, Failed: [], menu.Thing, WithTarget: null));
        targetOnly.Should().BeEquivalentTo(new LookTotals(Modern: null, new MenuWait(4, 5), Slowest: null, SlowestFirst: null, Failed: [other], menu.Thing.LeadsTo, WithTarget: null));
    }

    [Fact]
    public void ExtensionThatAsksThoseOfTheTarget_IsNotCountedTwice_NorTakenForTheSlowest()
    {
        // Arrange
        var shortcut = Extension(new MenuPlace("lnkfile"), Guid.Parse("{00021401-0000-0000-C000-000000000046}"));
        var (own, slow) = (Extension(MenuPlace.AllObjects), Extension(MenuPlace.Directory, Guid.NewGuid()));
        var command = TestItems.Packaged("App", places: MenuPlace.Directory);
        var times = new Dictionary<Guid, Look>
        {
            [shortcut.ClassId!.Value] = Answered(first: 900, again: 126),
            [own.ClassId!.Value] = Answered(first: 10, again: 3),
            [slow.ClassId!.Value] = Answered(first: 200, again: 57),
            [command.ClassId] = Answered(first: 300, again: 40),
        };

        // Act
        var totals = LookTotals.Of(Menu([shortcut, own], [command, slow]), question => times[question.ClassId])!;
        var ofGone = LookTotals.Of(Menu([shortcut, own], [command, slow]), question => question.Path == @"C:\target" ? NothingThere : times[question.ClassId])!;
        var withoutTarget = LookTotals.Of(Menu([shortcut, own]), question => times[question.ClassId])!;

        // Assert
        totals.Classic.Should().Be(new MenuWait(129, 910));
        totals.Modern.Should().Be(new MenuWait(40, 300), "the modern menu asks the commands of the target itself");
        totals.Slowest.Should().Be(new SlowItem(slow, 57));
        totals.SlowestFirst.Should().Be(new SlowItem(command, 300));
        totals.WithTarget.Should().Be(shortcut);
        (ofGone.Classic, ofGone.Slowest, ofGone.WithTarget).Should().Be((new MenuWait(129, 910), null, shortcut), "Windows goes by the name of what is gone");
        withoutTarget.Slowest.Should().Be(new SlowItem(shortcut, 126));
        withoutTarget.WithTarget.Should().BeNull();
    }

    private static Look NothingThere => new(LookOutcome.NothingThere, Answer: null);

    private static Look Answered(double first, double again) => new(LookOutcome.Answered, new LookAnswer(first, again, Error: null, []));

    private static FileTypeMenu Type(string key, params string[] places) =>
        new(new FileType(key), [.. places.Select(place => new TypeKey(new MenuPlace(place), TypeKeyRole.Type))], Items: [], Gaps: []);

    private static ClickedMenu Menu(IReadOnlyList<MenuItem> items, IReadOnlyList<MenuItem>? ofTarget = null) => new(
        new ClickedThing(@"C:\a.lnk", ClickedKind.File, new FileType(".lnk"), ofTarget is null ? null : new ClickedThing(@"C:\target", ClickedKind.Folder, Type: null)),
        Places: [],
        [.. items.Select(Clicked)],
        [.. (ofTarget ?? []).Select(Clicked)],
        Gaps: []);

    private static ClickedItem Clicked(MenuItem item) => new(item, new ClickedPlace(item.Places[0], Role: null));

    private static ShellExtension Extension(MenuPlace place, Guid? classId = null)
    {
        var id = classId ?? Class;
        return new ShellExtension
        {
            Name = $"{id}",
            Owner = OwnerApp.Unknown,
            Place = place,
            Key = new RegistryLocation(Hive.LocalMachine, $@"{RegistryLocation.Classes}\{place.ClassKey}\shellex\ContextMenuHandlers\{id}"),
            ClassId = id,
        };
    }
}
