using AwesomeAssertions;

using WinContextMenuEditor.Application.Clicked;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Looks;

public class LookerTests
{
    private static readonly string Answer = new LookAnswer(20, 2, Error: null, []).ToText() + "\n";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OneThatCrashesOrDoesNotAnswer_KeepsNoneOfTheOthersFromBeingAsked()
    {
        // Arrange
        var questions = Enumerable.Range(0, 5).Select(_ => Question()).ToList();
        var programs = new FakeLookPrograms(request =>
            request.ClassId == questions[1].ClassId ? new FakeLookProgram([], exitCode: -1)
            : request.ClassId == questions[3].ClassId ? new FakeLookProgram([], exitCode: null)
            : new FakeLookProgram([Answer]));
        using var looker = new Looker(programs, new FakeSamples(), TimeSpan.FromMilliseconds(200));

        // Act
        foreach (var question in questions)
            await looker.AskAsync(question, Cancellation);

        // Assert
        questions.Select(question => looker.Known(question)!.Outcome).Should()
            .Equal(LookOutcome.Answered, LookOutcome.Crashed, LookOutcome.Answered, LookOutcome.TimedOut, LookOutcome.Answered);
        programs.Started.Select(request => request.ClassId).Should().Equal(questions.Select(question => question.ClassId));
        programs.Running.Should().Be(0);
    }

    [Fact]
    public async Task WhatIsKnown_IsNotAskedAgain_WhenOnlyTheRestIsWanted()
    {
        // Arrange
        var questions = Enumerable.Range(0, 4).Select(_ => Question()).ToList();
        var programs = new FakeLookPrograms(_ => new FakeLookProgram([Answer]));
        using var looker = new Looker(programs, new FakeSamples(), TimeSpan.FromSeconds(30));
        await looker.AskAsync(questions[1], Cancellation);
        List<int> places = [];

        // Act
        await looker.AskAllAsync(questions, places.Add, Cancellation, leavesKnown: true);
        var asked = programs.Started.Count;
        await looker.AskAllAsync(questions, _ => { }, Cancellation);

        // Assert
        places.Should().Equal(0, 2, 3);
        (asked, programs.Started.Count).Should().Be((4, 8));
        looker.KnownNow().Select(known => known.Key).Should().BeEquivalentTo(questions);
    }

    [Fact]
    public async Task Questions_AreAskedOneAtATime()
    {
        // Arrange
        var programs = new FakeLookPrograms(_ => new FakeLookProgram(Enumerable.Repeat("noise\n", 2000).Append(Answer)));
        using var looker = new Looker(programs, new FakeSamples(), TimeSpan.FromSeconds(30));

        // Act
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => looker.AskAsync(Question(), Cancellation)));

        // Assert
        programs.Started.Should().HaveCount(8);
        programs.MostAtOnce.Should().Be(1, "one would be measured while another keeps the computer busy");
    }

    [Fact]
    public async Task Sample_IsThereForTheLook_AndGoneAfterTheProcess()
    {
        // Arrange
        var samples = new FakeSamples();
        var programs = new FakeLookPrograms(request =>
        {
            samples.Log.Add($"asked about {request.Path}");
            return new FakeLookProgram([Answer]);
        });
        using var looker = new Looker(programs, samples, TimeSpan.FromSeconds(30));

        // Act
        await looker.AskAsync(Question(LookSample.Text), Cancellation);

        // Assert
        samples.Log.Should().Equal("made File.txt", @"asked about C:\sample", "gone");
    }

    [Fact]
    public async Task WithoutASample_NothingIsStarted()
    {
        // Arrange
        var programs = new FakeLookPrograms(_ => new FakeLookProgram([Answer]));
        using var looker = new Looker(programs, new FakeSamples { HasNone = true }, TimeSpan.FromSeconds(30));

        // Act
        var look = await looker.AskAsync(Question(new LookSample(LookSampleKind.Library)), Cancellation);

        // Assert
        look.Outcome.Should().Be(LookOutcome.NothingThere);
        programs.Started.Should().BeEmpty();
    }

    [Fact]
    public async Task ClosedWindow_LeavesNeitherAProcessNorASample()
    {
        // Arrange
        var samples = new FakeSamples();
        var programs = new FakeLookPrograms(_ => new FakeLookProgram([], exitCode: null));
        var looker = new Looker(programs, samples, TimeSpan.FromMinutes(5));
        var asking = looker.AskAsync(Question(LookSample.Text), Cancellation);
        while (programs.Running == 0)
            await Task.Delay(1, Cancellation);

        // Act
        looker.Dispose();

        // Assert
        programs.Running.Should().Be(0);
        samples.Log.Should().EndWith("gone");
        await asking.Invoking(task => task).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task WholeMenu_IsAskedInItsOrder_AndNothingTwiceAboutAThingThatIsGone()
    {
        // Arrange
        const string target = @"C:\gone.txt";
        var (one, other) = (Command(), Command());
        var ofTarget = Enumerable.Range(0, 3).Select(_ => Command()).ToList();
        var menu = Menu(@"C:\a.lnk", [one, other], new ClickedThing(target, ClickedKind.File, new FileType(".txt")), ofTarget);
        var programs = new FakeLookPrograms(request => request.Path == target ? new FakeLookProgram([], LookRunner.NothingThere) : new FakeLookProgram([Answer]));
        using var looker = new Looker(programs, new FakeSamples(), TimeSpan.FromSeconds(30));
        List<int> places = [];

        // Act
        await looker.AskAllAsync(menu, places.Add, Cancellation);

        // Assert
        programs.Started.Select(request => request.ClassId).Should().Equal(new[] { one, other, ofTarget[0] }.Select(item => item.ClassId), "each time a server may take long to say so");
        places.Should().Equal(0, 1, 2, 3, 4);
        var totals = LookTotals.Of(menu, looker.Known)!;
        totals.Gone.Should().Be(menu.Thing.LeadsTo);
        totals.Failed.Should().BeEmpty();
    }

    [Fact]
    public async Task TargetKnownToBeGone_IsNotLookedForAtAll()
    {
        // Arrange
        var menu = Menu(@"C:\a.lnk", [Command()], new ClickedThing(@"\\server\gone.txt", ClickedKind.File, new FileType(".txt"), IsGuessed: true), [Command()]);
        var programs = new FakeLookPrograms(_ => new FakeLookProgram([Answer]));
        using var looker = new Looker(programs, new FakeSamples(), TimeSpan.FromSeconds(30));

        // Act
        await looker.AskAllAsync(menu, _ => { }, Cancellation);

        // Assert
        programs.Started.Select(request => request.Path).Should().Equal(@"C:\a.lnk");
        LookTotals.Of(menu, looker.Known)!.Gone.Should().Be(menu.Thing.LeadsTo);
    }

    [Fact]
    public async Task ForgottenAnswers_AreNotKnownAnyMore()
    {
        // Arrange
        using var looker = new Looker(new FakeLookPrograms(_ => new FakeLookProgram([Answer])), new FakeSamples(), TimeSpan.FromSeconds(30));
        var question = Question();
        await looker.AskAsync(question, Cancellation);

        // Act
        var before = looker.Known(question);
        looker.Forget();

        // Assert
        before.Should().NotBeNull();
        looker.Known(question).Should().BeNull();
    }

    [Fact]
    public async Task AnswersOfSomeClasses_AreForgotten_AndTheOthersKept()
    {
        // Arrange
        using var looker = new Looker(new FakeLookPrograms(_ => new FakeLookProgram([Answer])), new FakeSamples(), TimeSpan.FromSeconds(30));
        var question = Question();
        var other = question with { ClassId = Guid.NewGuid() };
        await looker.AskAsync(question, Cancellation);
        await looker.AskAsync(other, Cancellation);

        // Act
        looker.Forget([question.ClassId]);

        // Assert
        looker.Known(question).Should().BeNull();
        looker.Known(other).Should().NotBeNull();
    }

    private static PackagedCommand Command() => TestItems.Packaged("Tool", places: MenuPlace.AllFiles) with { ClassId = Guid.NewGuid() };

    private static ClickedMenu Menu(string path, IEnumerable<MenuItem> items, ClickedThing leadsTo, IEnumerable<MenuItem> ofTarget)
    {
        return new ClickedMenu(new ClickedThing(path, ClickedKind.File, new FileType(".lnk"), leadsTo), Places: [], Of(items), Of(ofTarget), Gaps: []);

        static List<ClickedItem> Of(IEnumerable<MenuItem> items) => [.. items.Select(item => new ClickedItem(item, new ClickedPlace(item.Places[0], Role: null)))];
    }

    private static LookQuestion Question(LookSample? sample = null) =>
        new(Guid.NewGuid(), LookedCode.Extension, MenuPlace.AllFiles, sample is null ? @"C:\a.txt" : null, sample);
}
