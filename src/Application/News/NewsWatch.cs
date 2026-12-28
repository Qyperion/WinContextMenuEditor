namespace WinContextMenuEditor.Application.News;

/// <summary>Decides when it is time to look for new items: once at the start, for what has come while nobody watched, and then each time
/// something has changed and has been quiet for a moment. An installer writes many things one after another, and all of it is one
/// notice.</summary>
/// <param name="look">Looks, and tells what there is to tell. True tells it to leave out an item whose program is not there yet.</param>
public sealed class NewsWatch(IMenuWatch watch, TimeProvider clock, Func<bool, NewsLook> look)
{
    /// <summary>When the user signs in, everything else comes first.</summary>
    public static readonly TimeSpan TimeToStart = TimeSpan.FromSeconds(10);

    public static readonly TimeSpan Quiet = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan LongestGathering = TimeSpan.FromSeconds(30);

    /// <summary>How long an installation gets to bring the program of an item it has registered.</summary>
    public static readonly TimeSpan TimeForPrograms = TimeSpan.FromSeconds(20);

    private const int TriesForPrograms = 3;

    // A program that writes there again and again must not keep the processor busy: from the third look in a row that finds nothing,
    // each waits twice as long as the one before.
    private const int LooksInVain = 3;
    private static readonly TimeSpan ShortestRest = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan LongestRest = TimeSpan.FromMinutes(10);

    private volatile bool _isStopped;
    private volatile bool _isPaused;

    /// <summary>While it is true nothing is looked at. What comes meanwhile is told of afterwards.</summary>
    public bool IsPaused
    {
        get => _isPaused;
        set
        {
            _isPaused = value;
            watch.Wake();
        }
    }

    public void Stop()
    {
        _isStopped = true;
        watch.Wake();
    }

    /// <summary>Goes on until it is stopped.</summary>
    public void Run()
    {
        DateTimeOffset? due = clock.GetUtcNow() + TimeToStart, first = null, last = null;
        var (tries, inVain) = (0, 0);
        while (!_isStopped)
        {
            // Nothing is ever due later than that, unless somebody has set the clock back.
            var signal = watch.Wait(due is { } time && !_isPaused ? Within(time - clock.GetUtcNow(), LongestRest) : null);
            if (_isStopped)
                return;

            var now = clock.GetUtcNow();
            if (signal is WatchSignal.Changed)
            {
                first ??= now;
                due = Earlier(now + Quiet, first.Value + LongestGathering);
                if (inVain >= LooksInVain && last + RestAfter(inVain) is { } rested && rested > due)
                    due = rested;
            }

            if (signal is not WatchSignal.TimeIsOver || _isPaused)
                continue;

            tries++;
            var found = Look(waitsForPrograms: tries < TriesForPrograms);
            now = clock.GetUtcNow();
            inVain = found is null or { Untold.Count: 0, HasUnfinished: false } && last + LongestRest + LongestRest > now ? inVain + 1 : 0;
            (first, last) = (null, now);
            if (found is { HasUnfinished: true })
                due = now + TimeForPrograms;
            else
                (due, tries) = (null, 0);
        }
    }

    /// <returns>Null when it failed. It is tried again with the next change.</returns>
    private NewsLook? Look(bool waitsForPrograms)
    {
        try
        {
            return look(waitsForPrograms);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static TimeSpan RestAfter(int looksInVain) => TimeSpan.FromTicks(Math.Min(ShortestRest.Ticks << Math.Min(looksInVain - LooksInVain, 10), LongestRest.Ticks));

    private static DateTimeOffset Earlier(DateTimeOffset one, DateTimeOffset other) => one < other ? one : other;

    private static TimeSpan Within(TimeSpan time, TimeSpan longest) => time < TimeSpan.Zero ? TimeSpan.Zero : time > longest ? longest : time;
}
