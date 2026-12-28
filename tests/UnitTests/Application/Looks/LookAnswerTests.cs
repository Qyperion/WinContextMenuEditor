using AwesomeAssertions;

using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Looks;

public class LookAnswerTests
{
    [Fact]
    public void Answer_ComesThroughAsText()
    {
        // Arrange
        var icon = new IconPixels(2, 1, [1, 2, 3, 4, 5, 6, 7, 8]);
        var answer = new LookAnswer(12.5, 3, Error: null, [new LookedLine("Відкрити\n& \"так\"", IsSeparator: false, IsGray: true, icon, [Line("In it")]), Line("", isSeparator: true)]);

        // Act
        var text = answer.ToText();
        var read = LookAnswer.Parse(text);

        // Assert
        text.Should().NotContain("\n", "an answer is one line");
        read.Should().BeEquivalentTo(answer);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("hello")]
    [InlineData("[]")]
    [InlineData("""{"First":1,"Again":null,"Error":null}""")] // without lines
    [InlineData("""{"First":1,"Again":null,"Error":null,"Lines":null}""")]
    [InlineData("""{"First":1,"Again":null,"Error":null,"Lines":[null]}""")]
    [InlineData("""{"First":-1,"Again":null,"Error":null,"Lines":[]}""")]
    [InlineData("""{"First":1,"Again":-1,"Error":null,"Lines":[]}""")]
    [InlineData("""{"First":1e999,"Again":null,"Error":null,"Lines":[]}""")]
    [InlineData("""{"First":1,"First":1,"Again":null,"Error":null,"Lines":[]}""")]
    [InlineData("""{"First":1,"Again":null,"Error":null,"Lines":[],"More":1}""")]
    [InlineData("""{"First":1,"Again":null,"Error":null,"Lines":[{"Text":null,"IsSeparator":false,"IsGray":false,"Icon":null,"Entries":[]}]}""")]
    [InlineData("""{"First":1,"Again":null,"Error":null,"Lines":[{"Text":"x","IsSeparator":false,"IsGray":false,"Icon":{"Width":1,"Height":1,"Bgra":"AAAA"},"Entries":[]}]}""")] // three bytes of four
    [InlineData("""{"First":1,"Again":null,"Error":null,"Lines":[{"Text":"x","IsSeparator":false,"IsGray":false,"Icon":{"Width":-1,"Height":-1,"Bgra":"AAAAAA=="},"Entries":[]}]}""")]
    [InlineData("""{"First":1,"Again":null,"Error":null,"Lines":[{"Text":"x","IsSeparator":false,"IsGray":false,"Icon":{"Width":65536,"Height":65536,"Bgra":""},"Entries":[]}]}""")] // the product is 0 in 32 bits
    public void AnythingElse_IsNoAnswer(string text)
    {
        // Act and assert
        LookAnswer.Parse(text).Should().BeNull();
    }

    [Fact]
    public void AnswerWithoutAnEnd_IsNone()
    {
        // Arrange
        const string line = """{"Text":"x","IsSeparator":false,"IsGray":false,"Icon":null,"Entries":[""";
        const string end = "]}";

        // Act and assert
        LookAnswer.Parse(Of(string.Join(',', Enumerable.Repeat(line + end, 1000)))).Should().NotBeNull();
        LookAnswer.Parse(Of(string.Join(',', Enumerable.Repeat(line + end, 1001)))).Should().BeNull();
        LookAnswer.Parse(Of(line + string.Join(',', Enumerable.Repeat(line + end, 1000)) + end)).Should().BeNull("those of a submenu count too");
        LookAnswer.Parse(Of(string.Concat(Enumerable.Repeat(line, 40)) + string.Concat(Enumerable.Repeat(end, 40)))).Should().BeNull();
        LookAnswer.Parse(Of(line.Replace("\"x\"", $"\"{new string('x', 1025)}\"", StringComparison.Ordinal) + end)).Should().BeNull();

        static string Of(string lines) => $$"""{"First":1,"Again":null,"Error":null,"Lines":[{{lines}}]}""";
    }

    [Fact]
    public void MenuThatIsTooLong_IsCut_SoThatTheRestIsTaken()
    {
        // Arrange
        var lines = Enumerable.Range(0, 30).Select(number => Line($"{number}") with { Entries = [.. Enumerable.Range(0, 200).Select(entry => Line($"{number}.{entry}"))] }).ToList();

        // Act
        var read = LookAnswer.Parse(new LookAnswer(1, 1, Error: null, lines).ToText());

        // Assert
        read!.Lines.Sum(line => 1 + line.Entries.Count).Should().Be(1000);
        read.Lines[^1].Text.Should().Be("4");
        read.Lines[^1].Entries[^1].Text.Should().Be("4.194");
    }

    [Fact]
    public void TextsThatAreTooLong_AreCut_SoThatTheRestIsTaken()
    {
        // Arrange
        var text = new string('x', 5000);

        // Act
        var read = LookAnswer.Parse(new LookAnswer(1, 2, text, [Line(text) with { Entries = [Line(text)] }, Line("short")]).ToText());

        // Assert
        read.Should().NotBeNull();
        new[] { read!.Error!, read.Lines[0].Text, read.Lines[0].Entries[0].Text }.Should().AllBe(text[..1024]);
        read.Lines[1].Text.Should().Be("short");
    }

    [Fact]
    public void LinesBetweenNothing_AddNothing()
    {
        // Act and assert
        Of().Should().BeTrue();
        Of(Line("", isSeparator: true), Line("", isSeparator: true)).Should().BeTrue();
        Of(Line("", isSeparator: true), Line("")).Should().BeFalse("an item without a text is one that draws itself");

        static bool Of(params LookedLine[] lines) => new LookAnswer(1, 1, Error: null, lines).AddsNothing;
    }

    [Theory]
    [InlineData("*", @"C:\a b\c.txt", LookedCode.Command)]
    [InlineData(@"Directory\Background", @"C:\", LookedCode.Extension)]
    [InlineData(@"CLSID\{20D04FE0-3AEA-1069-A2D8-08002B30309D}", "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}", LookedCode.Extension)]
    [InlineData("*", @"C:\a b\c.txt", LookedCode.Verb, "Open with a tool")]
    public void Request_ComesThroughAsArguments(string place, string path, LookedCode code, string verb = "")
    {
        // Arrange
        var request = new LookRequest(Guid.NewGuid(), code, new MenuPlace(place), path, verb);

        // Act and assert
        LookRequest.TryRead(request.Arguments, out var read).Should().BeTrue();
        read.Should().Be(request);
    }

    [Theory]
    [InlineData]
    [InlineData("extension", "{09799AFB-AD67-11D1-ABCD-00C04FC30936}", "*")]
    [InlineData("extension", "{09799AFB-AD67-11D1-ABCD-00C04FC30936}", "*", "")]
    [InlineData("extension", "09799AFB-AD67-11D1-ABCD-00C04FC30936", "*", "x")]
    [InlineData("start", "{09799AFB-AD67-11D1-ABCD-00C04FC30936}", "*", "x")]
    [InlineData("command", "{09799AFB-AD67-11D1-ABCD-00C04FC30936}", "*", "x", "y")]
    [InlineData("verb", "{09799AFB-AD67-11D1-ABCD-00C04FC30936}", "*", "x")]
    [InlineData("verb", "{09799AFB-AD67-11D1-ABCD-00C04FC30936}", "*", "x", "")]
    public void OtherArguments_AreNoRequest(params string[] arguments)
    {
        // Act and assert
        LookRequest.TryRead(arguments, out _).Should().BeFalse();
    }

    private static LookedLine Line(string text, bool isSeparator = false) => new(text, isSeparator, IsGray: false, Icon: null, Entries: []);
}
