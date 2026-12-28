using AwesomeAssertions;

using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Looks;

public class LookRunnerTests
{
    private const int AccessViolation = unchecked((int)0xC0000005);

    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(60);
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(30);

    private static readonly LookRequest Request = new(Guid.NewGuid(), LookedCode.Extension, MenuPlace.AllFiles, @"C:\a.txt");
    private static readonly LookAnswer First = new(20, Again: null, Error: null, [new LookedLine("Tool", IsSeparator: false, IsGray: false, Icon: null, Entries: [])]);
    private static readonly LookAnswer Whole = First with { Again = 2 };

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task LastAnswer_Counts_AndWhatIsNoneIsPassedOver()
    {
        // Act
        var look = await LookAsync(["Loading", "...\nnull\n", First.ToText() + "\nnoise\n", Whole.ToText() + "\n"]);

        // Assert
        look.Should().BeEquivalentTo(new Look(LookOutcome.Answered, Whole));
        look.Time.Should().Be(new MenuWait(2, 20));
    }

    [Fact]
    public async Task AnswerInPieces_IsPutTogether()
    {
        // Act
        var look = await LookAsync((First.ToText() + "\n" + Whole.ToText() + "\n").Chunk(7).Select(piece => new string(piece)));

        // Assert
        look.Should().BeEquivalentTo(new Look(LookOutcome.Answered, Whole));
    }

    [Theory]
    [InlineData(AccessViolation)]
    [InlineData(0)] // the code of somebody else ended the process as if all was well
    [InlineData(3)] // abort() of an old library of C
    public async Task ProcessThatEndsWithoutAnAnswer_HasCrashed(int exitCode)
    {
        // Act
        var look = await LookAsync(["{\"First\":"], exitCode);

        // Assert
        look.Should().Be(new Look(LookOutcome.Crashed, Answer: null));
        look.Time.Should().BeNull("nobody knows it");
    }

    [Fact]
    public async Task ProcessThatCrashesAfterItsAnswer_HasCrashed_ButWhatItSaidStays()
    {
        // Act
        var between = await LookAsync([First.ToText() + "\nnoise\n"], AccessViolation);
        var atTheEnd = await LookAsync([Whole.ToText() + "\n"], AccessViolation);

        // Assert
        between.Should().BeEquivalentTo(new Look(LookOutcome.Crashed, First));
        atTheEnd.Should().BeEquivalentTo(new Look(LookOutcome.Crashed, Whole));
    }

    [Fact]
    public async Task ClassThatCannotBeLoaded_IsNoCrash()
    {
        // Arrange
        var answer = new LookAnswer(1, Again: null, "Class not registered", []);

        // Act
        var look = await LookAsync([answer.ToText() + "\n"]);

        // Assert
        look.Should().BeEquivalentTo(new Look(LookOutcome.NotLoaded, answer));
    }

    [Fact]
    public async Task ThingThatIsGone_IsToldApart()
    {
        // Act and assert
        (await LookAsync([], LookRunner.NothingThere)).Outcome.Should().Be(LookOutcome.NothingThere);
        (await LookAsync([Whole.ToText() + "\n"], LookRunner.NothingThere)).Outcome.Should().Be(LookOutcome.Crashed, "it was there, and the code ended by chance with this number");
    }

    [Fact]
    public async Task ProcessThatDoesNotAnswer_IsEnded_AndWhatItSaidStays()
    {
        // Arrange
        var (silent, halfway, staying) = (new FakeLookProgram([], exitCode: null), new FakeLookProgram([First.ToText() + "\n"], exitCode: null), new FakeLookProgram([Whole.ToText() + "\n"], exitCode: null));

        // Act
        var looks = new[] { await LookAsync(silent, Short), await LookAsync(halfway, Short), await LookAsync(staying, Short) };

        // Assert
        looks.Should().BeEquivalentTo([new Look(LookOutcome.TimedOut, Answer: null), new Look(LookOutcome.TimedOut, First), new Look(LookOutcome.TimedOut, Whole)]);
        new[] { silent, halfway, staying }.Should().AllSatisfy(program => program.IsEnded.Should().BeTrue());
    }

    [Fact]
    public async Task ProcessThatWritesWithoutAnEnd_IsNotListenedToForever()
    {
        // Arrange
        var piece = new string('x', 1024 * 1024);
        var program = new FakeLookProgram(Enumerable.Repeat(piece, int.MaxValue), exitCode: null);

        // Act
        var look = await LookAsync(program, TimeSpan.FromSeconds(2));

        // Assert
        look.Should().Be(new Look(LookOutcome.TimedOut, Answer: null));
        program.IsEnded.Should().BeTrue();
    }

    [Fact]
    public async Task LookNobodyWants_EndsTheProcess()
    {
        // Arrange
        var program = new FakeLookProgram([First.ToText() + "\n"], exitCode: null);
        using var stop = new CancellationTokenSource();

        // Act
        var looking = new LookRunner(new FakeLookPrograms(_ => program), Long).LookAsync(Request, stop.Token);
        await stop.CancelAsync();

        // Assert
        await looking.Invoking(task => task).Should().ThrowAsync<OperationCanceledException>();
        program.IsEnded.Should().BeTrue();
    }

    private static Task<Look> LookAsync(IEnumerable<string> output, int exitCode = 0) => LookAsync(new FakeLookProgram(output, exitCode), Long);

    private static Task<Look> LookAsync(FakeLookProgram program, TimeSpan timeToAnswer) =>
        new LookRunner(new FakeLookPrograms(_ => program), timeToAnswer).LookAsync(Request, Cancellation);
}
