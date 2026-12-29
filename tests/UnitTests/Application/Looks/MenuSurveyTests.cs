using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Looks;

public class MenuSurveyTests
{
    private const string Classes = @"Software\Classes";
    private const string Everywhere = "{ABCDEF01-2222-3333-4444-111111111111}";
    private const string OfPhotos = "{ABCDEF01-2222-3333-4444-222222222222}";
    private const string OfSpace = "{ABCDEF01-2222-3333-4444-333333333333}";
    private const string OfDesktop = "{ABCDEF01-2222-3333-4444-444444444444}";
    private const string TurnedOff = "{ABCDEF01-2222-3333-4444-555555555555}";

    private readonly FakeSystem _system = new();

    public MenuSurveyTests()
    {
        _system.WithFile(@"C:\tool.dll", new FileDetails("Tool", "Tool Makers", "Tool")).WithFileType(".jpg", "Photo").WithFileType(".docx", "Document").WithFileType(".zip", "Archive");
        foreach (var classId in new[] { Everywhere, OfPhotos, OfSpace, OfDesktop, TurnedOff })
            _system.Registry.Add($@"HKLM\{Classes}\CLSID\{classId}\InprocServer32", ("", @"C:\tool.dll"));
        foreach (var (place, name, classId) in new[]
        {
            ("*", "Everywhere", Everywhere), ("Directory", "Everywhere", Everywhere), (@"SystemFileAssociations\.jpg", "Photos", OfPhotos), (@"Directory\Background", "Space", OfSpace), ("DesktopBackground", "Desktop", OfDesktop),
        })
        {
            _system.Registry.Add($@"HKLM\{Classes}\{place}\shellex\ContextMenuHandlers\{name}", ("", classId));
        }

        _system.Registry.Add($@"HKLM\{Classes}\*\shellex\-ContextMenuHandlers\Off", ("", TurnedOff));
    }

    [Fact]
    public void EachThing_IsAskedAboutWhatIsInItsMenu_BySamples()
    {
        // Act
        var asked = Asked();

        // Assert
        asked.Select(entry => (entry.Thing, entry.Question.ClassId.ToString("B").ToUpperInvariant())).Should().BeEquivalentTo([
            (SurveyedThing.Photo, OfPhotos), (SurveyedThing.Photo, Everywhere), (SurveyedThing.Document, Everywhere), (SurveyedThing.Archive, Everywhere), (SurveyedThing.Folder, Everywhere),
            (SurveyedThing.FolderSpace, OfSpace), (SurveyedThing.Desktop, OfDesktop), (SurveyedThing.Desktop, OfSpace),
        ]);
        asked.Should().OnlyContain(entry => entry.Question.Path == null && entry.Question.Sample != null, "nothing the user has is touched");
        asked.Where(entry => entry.Thing is SurveyedThing.Photo).Should().OnlyContain(entry => entry.Question.Sample == new LookSample(LookSampleKind.File, ".jpg"));
    }

    [Fact]
    public void Times_AreAddedUpForEachMenu_AndASlowClassIsNamedOnce_WithAllItsItems()
    {
        // Arrange
        var asked = Asked();

        // Act
        var survey = MenuSurvey.Of(asked, question => Answered(again: IsOf(question, Everywhere) ? question.Sample!.Kind is LookSampleKind.Folder ? 25 : 30 : 1, first: IsOf(question, OfPhotos) ? 90 : IsOf(question, Everywhere) ? 40 : 2))!;

        // Assert
        survey.Menus.Select(menu => (menu.Thing, menu.Modern, menu.Classic!.Again, menu.Classic.First)).Should().Equal(
            (SurveyedThing.Photo, null, 31, 130), (SurveyedThing.Document, null, 30, 40), (SurveyedThing.Archive, null, 30, 40), (SurveyedThing.Folder, null, 25, 40),
            (SurveyedThing.FolderSpace, null, 1, 2), (SurveyedThing.Desktop, null, 2, 4));
        survey.Slow.Select(item => (item.Items.Count, item.Wait)).Should().Equal([(2, new MenuWait(30, 40)), (1, new MenuWait(1, 90))], "what is slow each time comes first");
        survey.Slow[0].Things.Should().Equal(SurveyedThing.Photo, SurveyedThing.Document, SurveyedThing.Archive, SurveyedThing.Folder);
    }

    [Fact]
    public void OneThatDoesNotAnswer_IsNamed_AndCountsForNothing()
    {
        // Arrange
        var asked = Asked();

        // Act
        var survey = MenuSurvey.Of(asked, question => IsOf(question, Everywhere) ? new Look(LookOutcome.TimedOut, Answer: null) : Answered(again: 1, first: 2))!;

        // Assert
        survey.Failed.Should().ContainSingle().Which.ClassOfCode.Should().Be(new Guid(Everywhere));
        survey.Slow.Should().BeEmpty();
        survey.Menus.Select(menu => menu.Thing).Should().Equal(SurveyedThing.Photo, SurveyedThing.FolderSpace, SurveyedThing.Desktop);
    }

    [Fact]
    public void WhileAnAnswerIsMissing_NothingIsTold()
    {
        // Arrange
        var asked = Asked();

        // Act & Assert
        MenuSurvey.Of(asked, question => IsOf(question, OfDesktop) ? null : Answered(again: 1, first: 2)).Should().BeNull();
        MenuSurvey.Of([], _ => null).Should().BeNull();
    }

    private IReadOnlyList<SurveyQuestion> Asked()
    {
        var reader = _system.Reader;
        return MenuSurvey.QuestionsIn(reader.Read(new CatalogScope()), reader);
    }

    private static bool IsOf(LookQuestion question, string classId) => question.ClassId == new Guid(classId);

    private static Look Answered(double again, double first) => new(LookOutcome.Answered, new LookAnswer(first, again, Error: null, []));
}
