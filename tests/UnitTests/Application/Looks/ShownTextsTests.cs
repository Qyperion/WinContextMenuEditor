using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Looks;

/// <summary>A search by what stands in the menus, when no name in the registry has the words.</summary>
public class ShownTextsTests
{
    private const string Classes = @"Software\Classes";
    private const string Zip = "{ABCDEF01-2222-3333-4444-111111111111}";
    private const string OfPhotos = "{ABCDEF01-2222-3333-4444-222222222222}";

    private readonly FakeSystem _system = new();

    public ShownTextsTests()
    {
        _system.WithFile(@"C:\tool.dll", new FileDetails("Tool", "Tool Makers", "Tool")).WithFileType(".jpg", "Photo").WithFileType(".zip", "Archive");
        _system.Registry.Add($@"HKCU\{Classes}").Add($@"HKLM\{Classes}\.jpg", ("", "Photo"));
        foreach (var classId in new[] { Zip, OfPhotos })
            _system.Registry.Add($@"HKLM\{Classes}\CLSID\{classId}\InprocServer32", ("", @"C:\tool.dll"));
        foreach (var (place, name, classId) in new[] { ("*", "PEShellExt", Zip), ("Directory", "PEShellExt", Zip), ("Folder", "PEShellExt2", Zip), (@"SystemFileAssociations\.jpg", "Pictures", OfPhotos) })
            _system.Registry.Add($@"HKLM\{Classes}\{place}\shellex\ContextMenuHandlers\{name}", ("", classId));
    }

    private MenuCatalog Common => _system.ReadCatalog();

    private MenuCatalog All => _system.ReadCatalog(new CatalogScope(HasAllTypes: true));

    [Theory]
    [InlineData("extract", @"Tools › Extract here")]
    [InlineData("tools extract", @"Tools › Extract here")]
    [InlineData("Extract here...", @"Tools › Extract here")]
    [InlineData("pack", "Pack…")]
    [InlineData("Pack…", "Pack…")]
    [InlineData("tool pack", "Pack…")] // the name of the app, and the line
    [InlineData("pack extract", null)] // words of two lines
    [InlineData("send", null)]
    public void Item_IsFoundByALine_WithTheSubmenusItIsIn(string typed, string? expected)
    {
        // Arrange
        var texts = Known((Archive(Zip), [Line("Tools", Line("Extract here"), Separator), Line("Pack…"), Line("")]));

        // Act
        var page = CatalogPage.Of(Common, SearchQuery.Parse(typed)!, ShownItems.All, texts);

        // Assert
        var found = page.Groups.Cast<MenuGroup>().SelectMany(group => group.Items.Select(item => (Item: item, Line: group.Lines.GetValueOrDefault(item.Id)))).ToList();
        if (expected is null)
        {
            found.Should().BeEmpty();
            return;
        }

        var only = found.Should().ContainSingle("the answer is of a file").Subject;
        only.Item.Places.Should().Equal(MenuPlace.AllFiles);
        string.Join(" › ", only.Line!.Path).Should().Be(expected);
    }

    [Fact]
    public void ClassThatIsThereTwiceForAFolder_IsFoundTwice_SinceTheLineStaysUntilBothAreOff()
    {
        // Arrange
        var folder = LookQuestion.For(Common.Items.First(item => item.Places.Contains(MenuPlace.Directory)), ClickTarget.Folders)!;
        var texts = Known((folder, [Line("Pack the folder")]));

        // Act & Assert
        CatalogPage.Of(Common, SearchQuery.Parse("pack folder")!, ShownItems.All, texts).Groups.SelectMany(group => group.Items).SelectMany(item => item.Places)
            .Should().BeEquivalentTo([MenuPlace.Directory, MenuPlace.Folder]);
    }

    [Fact]
    public void ItemThatWasTurnedOffSince_IsStillFound_ToBeTurnedOnAgain()
    {
        // Arrange
        var texts = Known((Archive(Zip), [Line("Extract here")]));
        var item = Common.Items.Single(item => item.Places.Contains(MenuPlace.AllFiles));
        new ChangeWriter(_system.Registry, _system.Files).Write(_system.PlannerOf(Common).TurnOff([item], item.Name).Writes);

        // Act & Assert
        CatalogPage.Of(Common, SearchQuery.Parse("extract")!, ShownItems.Off, texts).Count.Should().Be(1);
    }

    [Fact]
    public void LineOfAnExtensionForOneType_AsksForTheItemsOfTypes_UntilTheyAreRead()
    {
        // Arrange
        var query = SearchQuery.Parse("rotate")!;
        var texts = Known((new LookQuestion(new Guid(OfPhotos), LookedCode.Extension, new MenuPlace(@"SystemFileAssociations\.jpg"), Path: null, new LookSample(LookSampleKind.File, ".jpg")), [Line("Rotate right")]));

        // Act & Assert
        texts.HasLineOfNone(query, Common.AllItems).Should().BeTrue();
        texts.HasLineOfNone(query, All.AllItems).Should().BeFalse();
        texts.HasLineOfNone(SearchQuery.Parse("rotate left")!, Common.AllItems).Should().BeFalse();
        CatalogPage.Of(All, query, ShownItems.All, texts).Count.Should().Be(1);
        ShownTexts.None.HasLineOfNone(query, Common.AllItems).Should().BeFalse();
    }

    [Fact]
    public void WhyTheWordsMayBeMissing_IsToldForEachClassOnce()
    {
        // Arrange
        var reader = _system.Reader;
        var asked = MenuSurvey.QuestionsIn(Common, reader);
        IReadOnlyList<LookedLine> drawn = [Line("Tools", Line(""))];

        // Act
        var silence = MenuSurvey.SilenceOf(asked, question => IsOf(question, Zip) ? Answered(question.Sample!.Kind is LookSampleKind.Folder ? drawn : []) : new Look(LookOutcome.Crashed, Answer: null), Common)!;
        var nothing = MenuSurvey.SilenceOf(asked, _ => Answered([Separator]), Common)!;

        // Assert
        (silence.NothingCount, silence.OffCount).Should().Be((0, 0));
        silence.WithoutText.Should().ContainSingle().Which.ClassOfCode.Should().Be(new Guid(Zip));
        silence.Failed.Should().ContainSingle().Which.ClassOfCode.Should().Be(new Guid(OfPhotos));
        (nothing.NothingCount, nothing.WithoutText.Count, nothing.Failed.Count).Should().Be((2, 0, 0));
        MenuSurvey.SilenceOf(asked, _ => null, Common).Should().BeNull();
    }

    private static LookQuestion Archive(string classId) => new(new Guid(classId), LookedCode.Extension, MenuPlace.AllFiles, Path: null, new LookSample(LookSampleKind.File, ".zip"));

    private static bool IsOf(LookQuestion question, string classId) => question.ClassId == new Guid(classId);

    private static readonly LookedLine Separator = new("", IsSeparator: true, IsGray: false, Icon: null, []);

    private static LookedLine Line(string text, params LookedLine[] entries) => new(text, IsSeparator: false, IsGray: false, Icon: null, entries);

    private static Look Answered(IReadOnlyList<LookedLine> lines) => new(LookOutcome.Answered, new LookAnswer(1, 1, Error: null, lines));

    private static ShownTexts Known(params (LookQuestion Question, IReadOnlyList<LookedLine> Lines)[] answers) => new(answers.Select(answer => KeyValuePair.Create(answer.Question, Answered(answer.Lines))));
}
