using AwesomeAssertions;

using WinContextMenuEditor.Desktop.Changes;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Desktop;

public class WaitingSwitchesTests
{
    private readonly WaitingSwitches<string> _switches = new();
    private readonly List<(string What, bool IsOn)> _brought = [];

    [Fact]
    public async Task Switch_Waits_UntilItIsBroughtThere()
    {
        // Arrange
        var written = new TaskCompletionSource();
        _switches.Add("one", isOn: false);

        // Act
        var turn = _switches.TakeTurnAsync("one", _ => written.Task);
        var (waitsMeanwhile, wanted) = (_switches.Any, _switches.Wanted["one"]);
        written.SetResult();
        await turn;

        // Assert
        waitsMeanwhile.Should().BeTrue("a window that closes now would lose it");
        wanted.Should().BeFalse();
        _switches.Any.Should().BeFalse();
    }

    [Fact]
    public async Task SwitchedAgainWhileItWaits_IsBroughtOnce_ToWhereItWasPutLast()
    {
        // Arrange
        _switches.Add("one", isOn: false);
        _switches.Add("other", isOn: false);
        _switches.Add("one", isOn: true);

        // Act
        await TakeTurnAsync("one");
        await TakeTurnAsync("other");
        await TakeTurnAsync("one");

        // Assert
        _brought.Should().Equal(("one", true), ("other", false));
        _switches.Any.Should().BeFalse();
    }

    [Fact]
    public async Task SwitchedAgainWhileItIsBroughtThere_HasAnotherTurn()
    {
        // Arrange
        _switches.Add("one", isOn: false);

        // Act
        await _switches.TakeTurnAsync("one", isOn =>
        {
            _switches.Add("one", isOn: true);
            return BringAsync("one", isOn);
        });
        var waits = _switches.Any;
        await TakeTurnAsync("one");

        // Assert
        waits.Should().BeTrue();
        _brought.Should().Equal(("one", false), ("one", true));
        _switches.Any.Should().BeFalse();
    }

    [Fact]
    public async Task SwitchThatFails_DoesNotWaitAnyLonger()
    {
        // Arrange
        _switches.Add("one", isOn: false);

        // Act
        var turn = () => _switches.TakeTurnAsync("one", _ => throw new UnauthorizedAccessException());

        // Assert
        await turn.Should().ThrowAsync<UnauthorizedAccessException>();
        _switches.Any.Should().BeFalse();
    }

    private Task TakeTurnAsync(string what) => _switches.TakeTurnAsync(what, isOn => BringAsync(what, isOn));

    private Task BringAsync(string what, bool isOn)
    {
        _brought.Add((what, isOn));
        return Task.CompletedTask;
    }
}
