using WinContextMenuEditor.Application.Clicked;

namespace WinContextMenuEditor.Application.Looks;

/// <summary>Finds out what extensions and commands add to a menu, one at a time, so that none is measured while another keeps the computer busy. What
/// it has found it knows for as long as the window is there.</summary>
public sealed class Looker(ILookPrograms programs, ILookSamples samples, TimeSpan timeToAnswer) : IDisposable
{
    private static readonly TimeSpan TimeToEnd = TimeSpan.FromSeconds(1);

    private readonly LookRunner _runner = new(programs, timeToAnswer);
    private readonly SemaphoreSlim _turn = new(1);
    private readonly CancellationTokenSource _end = new();
    private readonly Dictionary<LookQuestion, Look> _known = [];

    public TimeSpan TimeToAnswer => timeToAnswer;

    /// <returns>Null when it was not asked yet.</returns>
    public Look? Known(LookQuestion question)
    {
        lock (_known)
            return _known.GetValueOrDefault(question);
    }

    /// <summary>All that is known by now.</summary>
    public IReadOnlyList<KeyValuePair<LookQuestion, Look>> KnownNow()
    {
        lock (_known)
            return [.. _known];
    }

    /// <summary>Asks, also when the answer is known already.</summary>
    /// <exception cref="IOException">Windows did not let it: no process was started, or no sample was made.</exception>
    /// <exception cref="OperationCanceledException">Nobody wants to know any more.</exception>
    public async Task<Look> AskAsync(LookQuestion question, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(question);

        using var both = CancellationTokenSource.CreateLinkedTokenSource(cancellation, _end.Token);
        await _turn.WaitAsync(both.Token).ConfigureAwait(false);
        try
        {
            // Starting a process and making a file take their time as well.
            var look = await Task.Run(() => LookAsync(question, both.Token), both.Token).ConfigureAwait(false);
            Remember(question, look);
            return look;
        }
        finally
        {
            _turn.Release();
        }
    }

    /// <summary>Asks all of a menu, one after another. What is known or turns out not to be there is not looked for again: a server that does not answer
    /// would keep the user waiting each time.</summary>
    /// <param name="next">Called on the thread of the caller before each of them, with its place in the list.</param>
    /// <exception cref="IOException">See <see cref="AskAsync"/>.</exception>
    /// <exception cref="OperationCanceledException">Nobody wants to know any more. What was found by then stays.</exception>
    /// <param name="leavesKnown">True to ask nobody whose answer is there already.</param>
    public async Task AskAllAsync(ClickedMenu menu, Action<int> next, CancellationToken cancellation, bool leavesKnown = false)
    {
        ArgumentNullException.ThrowIfNull(menu);
        ArgumentNullException.ThrowIfNull(next);

        var gone = new HashSet<string?>(StringComparer.OrdinalIgnoreCase);
        if (menu.Thing.LeadsTo is { IsGuessed: true, Path: var target })
            gone.Add(target);

        await AskAllAsync([.. LookTotals.QuestionsOf(menu).Select(asked => asked.Question)], next, gone, leavesKnown, cancellation).ConfigureAwait(true);
    }

    /// <summary>Asks one after another, whatever menus they are about.</summary>
    /// <inheritdoc cref="AskAllAsync(ClickedMenu, Action{int}, CancellationToken, bool)"/>
    public Task AskAllAsync(IReadOnlyList<LookQuestion> asked, Action<int> next, CancellationToken cancellation, bool leavesKnown = false)
    {
        ArgumentNullException.ThrowIfNull(asked);
        ArgumentNullException.ThrowIfNull(next);

        return AskAllAsync(asked, next, new HashSet<string?>(StringComparer.OrdinalIgnoreCase), leavesKnown, cancellation);
    }

    /// <param name="gone">What is not there to be asked about. What turns out to be so is added.</param>
    private async Task AskAllAsync(IReadOnlyList<LookQuestion> asked, Action<int> next, HashSet<string?> gone, bool leavesKnown, CancellationToken cancellation)
    {
        for (var index = 0; index < asked.Count; index++)
        {
            // It may have been asked elsewhere since this began.
            var question = asked[index];
            if (leavesKnown && Known(question) is not null)
                continue;

            next(index);
            if (gone.Contains(question.Path))
                Remember(question, new Look(LookOutcome.NothingThere, Answer: null));
            else if ((await AskAsync(question, cancellation).ConfigureAwait(true)).Outcome is LookOutcome.NothingThere && question.Path is not null)
                gone.Add(question.Path);
        }
    }

    /// <summary>Whatever was asked by now may be answered in another way.</summary>
    public void Forget()
    {
        lock (_known)
            _known.Clear();
    }

    /// <summary>What stands behind the classes adds something else by now.</summary>
    public void Forget(IReadOnlyCollection<Guid> classes)
    {
        ArgumentNullException.ThrowIfNull(classes);

        lock (_known)
        {
            foreach (var question in _known.Keys.Where(question => classes.Contains(question.ClassId)).ToList())
                _known.Remove(question);
        }
    }

    /// <summary>Ends what is being asked, so that nothing of it is left behind.</summary>
    public void Dispose()
    {
        _end.Cancel();
        _turn.Wait(TimeToEnd);
    }

    private void Remember(LookQuestion question, Look look)
    {
        lock (_known)
            _known[question] = look;
    }

    private async Task<Look> LookAsync(LookQuestion question, CancellationToken cancellation)
    {
        using var sample = question.Sample is { } wanted ? samples.Make(wanted) : null;
        return (question.Path ?? sample?.Path) is { } path
            ? await _runner.LookAsync(new LookRequest(question.ClassId, question.Code, question.Place, path, question.Verb, question.IsEmulated), cancellation).ConfigureAwait(false)
            : new Look(LookOutcome.NothingThere, Answer: null);
    }
}
