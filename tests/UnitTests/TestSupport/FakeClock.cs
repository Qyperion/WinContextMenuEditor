namespace WinContextMenuEditor.UnitTests.TestSupport;

/// <summary>A clock that a test sets. It goes on by a moment each time somebody looks at it, so that no two times are the same.</summary>
internal sealed class FakeClock : TimeProvider
{
    private DateTimeOffset _now = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now += TimeSpan.FromMilliseconds(1);

    public void Pass(TimeSpan time) => _now += time;
}
