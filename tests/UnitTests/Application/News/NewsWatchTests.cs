using AwesomeAssertions;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.News;

/// <summary>When the app looks, by the times something changes: both in seconds since it began to watch.</summary>
public class NewsWatchTests
{
    private static readonly NewsLook Nothing = new(new MenuCatalog([], []), [], [], HasUnfinished: false);
    private static readonly NewsLook Something = Nothing with { Untold = [new NewsEntry("x", NewsKind.Added, "x", App: null, default, default)] };
    private static readonly NewsLook Unfinished = Nothing with { HasUnfinished = true };

    [Fact]
    public void WithoutAChange_ItLooksOnce()
    {
        // Act and assert
        LooksAt(changes: [], until: 100_000).Should().Equal(10);
    }

    [Fact]
    public void ChangesOneAfterAnother_AreOneLook()
    {
        // Act and assert
        LooksAt(changes: [100, 102, 104.5, 106], until: 1000).Should().Equal(10, 109);
    }

    [Fact]
    public void ChangesWithoutAnEnd_AreLookedAtInBetween()
    {
        // Act
        var looks = LooksAt(changes: [.. Enumerable.Range(100, 60).Select(second => (double)second)], until: 1000);

        // Assert
        looks.Should().Equal(10, 130, 161);
    }

    [Fact]
    public void ItemWhoseProgramIsNotThere_GetsSomeTime_ButIsNotWaitedForForever()
    {
        // Arrange
        List<bool> waited = [];

        // Act
        var looks = LooksAt(changes: [100], until: 1000, (time, waits) =>
        {
            waited.Add(waits);
            return time < 100 || !waits ? Something : Unfinished;
        });

        // Assert
        looks.Should().Equal(10, 103, 123, 143);
        waited.Should().Equal(true, true, true, false);
    }

    [Fact]
    public void ProgramThatWritesAgainAndAgain_IsLookedAtLessAndLess()
    {
        // Act
        var looks = LooksAt(changes: [.. Enumerable.Range(1, 8640).Select(count => count * 10.0)], until: 86_400);

        // Assert
        looks.Should().HaveCountLessThan(170, "a look every ten minutes is enough then");
        looks.Zip(looks.Skip(1), (one, next) => next - one).Max().Should().BeLessThan(620);
    }

    [Fact]
    public void QuietComputer_IsLookedAtSoon_AfterItWasBusy()
    {
        // Act
        var looks = LooksAt(changes: [.. Enumerable.Range(10, 20).Select(count => count * 10.0), 5000], until: 10_000);

        // Assert
        looks[^1].Should().BeApproximately(5003, 0.1);
    }

    [Fact]
    public void WhilePaused_NothingIsLookedAt_AndAfterwardsOnce()
    {
        // Act
        var looks = LooksAt(changes: [100, 200], until: 1000, answer: null, (50, watch => watch.IsPaused = true), (500, watch => watch.IsPaused = false));

        // Assert
        looks.Should().Equal(10, 500);
    }

    [Fact]
    public void ClockThatIsSetBack_KeepsNobodyWaiting()
    {
        // Arrange
        var clock = new FakeClock();
        TimeSpan? longest = null;
        NewsWatch? watch = null;
        watch = new NewsWatch(new SetBack(clock, time => longest = time), clock, _ =>
        {
            watch!.Stop();
            return Nothing;
        });

        // Act
        watch.Run();

        // Assert
        longest.Should().BeLessThanOrEqualTo(TimeSpan.FromMinutes(10));
    }

    [Fact]
    public void LookThatFails_IsTriedAgainWithTheNextChange()
    {
        // Act
        var looks = LooksAt(changes: [100, 200], until: 1000, (time, _) => time < 150 ? throw new IOException("The disk is full.") : Something);

        // Assert
        looks.Should().Equal(10, 103, 203);
    }

    private static List<double> LooksAt(double[] changes, double until, Func<double, bool, NewsLook>? answer = null, params (double Time, Action<NewsWatch> Do)[] user)
    {
        var clock = new FakeClock();
        var start = clock.GetUtcNow();
        List<double> looks = [];
        NewsWatch? watch = null;
        var windows = new Windows(clock, [.. changes.Select(time => (time, (Action?)null)), .. user.Select(act => (act.Time, (Action?)(() => act.Do(watch!)))), (until, () => watch!.Stop())]);
        watch = new NewsWatch(windows, clock, waits =>
        {
            looks.Add(Math.Round((clock.GetUtcNow() - start).TotalSeconds, 1));
            return answer?.Invoke(looks[^1], waits) ?? Nothing;
        });
        watch.Run();
        return looks;
    }

    /// <summary>The first thing that happens is that the clock goes back a year.</summary>
    private sealed class SetBack(FakeClock clock, Action<TimeSpan?> waited) : IMenuWatch
    {
        private bool _isSet;

        public WatchSignal Wait(TimeSpan? time)
        {
            if (!_isSet)
            {
                _isSet = true;
                clock.Pass(TimeSpan.FromDays(-365));
                return WatchSignal.Woken;
            }

            waited(time);
            return WatchSignal.TimeIsOver;
        }

        public void Wake()
        {
        }
    }

    /// <summary>Lets the time pass that somebody waits for, up to the next thing that happens.</summary>
    private sealed class Windows : IMenuWatch
    {
        private readonly FakeClock _clock;
        private readonly DateTimeOffset _start;
        private readonly Queue<(double Time, Action? Do)> _events;
        private bool _isWoken;

        public Windows(FakeClock clock, IEnumerable<(double Time, Action? Do)> events) =>
            (_clock, _start, _events) = (clock, clock.GetUtcNow(), new(events.OrderBy(entry => entry.Time)));

        public WatchSignal Wait(TimeSpan? time)
        {
            var now = _clock.GetUtcNow();
            var (at, act) = _events.Peek();
            var next = _start + TimeSpan.FromSeconds(at);
            if (time is { } longest && now + longest < next)
            {
                _clock.Pass(longest);
                return WatchSignal.TimeIsOver;
            }

            _events.Dequeue();
            if (next > now)
                _clock.Pass(next - now);
            act?.Invoke();
            return act is null ? WatchSignal.Changed : _isWoken ? WatchSignal.Woken : throw new InvalidOperationException("Nobody was woken.");
        }

        public void Wake() => _isWoken = true;
    }
}
