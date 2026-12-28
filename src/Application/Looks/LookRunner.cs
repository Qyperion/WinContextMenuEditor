using System.Text;

namespace WinContextMenuEditor.Application.Looks;

public enum LookOutcome
{
    Answered,

    /// <summary>Windows could not load it.</summary>
    NotLoaded,

    /// <summary>Its process ended before it was done.</summary>
    Crashed,

    /// <summary>It was given up on.</summary>
    TimedOut,

    /// <summary>The thing it was to be asked about is not there.</summary>
    NothingThere,
}

/// <param name="Answer">What it told before it went wrong, or all of it; null when it told nothing.</param>
public sealed record Look(LookOutcome Outcome, LookAnswer? Answer)
{
    /// <summary>How long a menu waits for it; null when nobody knows.</summary>
    public MenuWait? Time => Outcome is LookOutcome.Answered or LookOutcome.NotLoaded && Answer is { } answer ? new MenuWait(answer.Again ?? answer.First, answer.First) : null;
}

/// <summary>Has the code of an extension or a command run in a process of its own, and takes what comes of it, whatever that is.</summary>
/// <param name="timeToAnswer">How long to wait for each word of it.</param>
public sealed class LookRunner(ILookPrograms programs, TimeSpan timeToAnswer)
{
    /// <summary>The exit code of a process that did not find what it was to ask about. No code of others ends a process with it by chance: old
    /// libraries of C give a broken program a 3.</summary>
    public const int NothingThere = 0x476F6E65;

    private const int LongestOutput = 16 * 1024 * 1024;

    /// <exception cref="IOException">Windows did not start the process.</exception>
    /// <exception cref="OperationCanceledException">Nobody wants to know any more; the process is ended.</exception>
    public async Task<Look> LookAsync(LookRequest request, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var program = programs.Start(request);
        LookAnswer? answer = null;
        try
        {
            var lines = new Lines(program.Output, LongestOutput);
            while (answer is not ({ Again: not null } or { Error: not null }) && await lines.NextAsync().WaitAsync(timeToAnswer, cancellation).ConfigureAwait(false) is { } line)
                answer = LookAnswer.Parse(line) ?? answer;

            // It lets go of what it has asked, and that may go wrong too.
            var code = await program.WaitForExitAsync().WaitAsync(timeToAnswer, cancellation).ConfigureAwait(false);
            return new Look(
                answer is null && code == NothingThere ? LookOutcome.NothingThere
                    : answer is null || code != 0 ? LookOutcome.Crashed
                    : answer.Error is not null ? LookOutcome.NotLoaded
                    : LookOutcome.Answered,
                answer);
        }
        catch (TimeoutException)
        {
            return new Look(LookOutcome.TimedOut, answer);
        }
    }

    private sealed class Lines(TextReader output, int longest)
    {
        private readonly char[] _buffer = new char[16 * 1024];
        private readonly Queue<string> _lines = new();
        private readonly StringBuilder _begun = new();
        private int _count;

        /// <returns>Null at the end, and when there is more than any answer has.</returns>
        public async Task<string?> NextAsync()
        {
            while (_lines.Count == 0)
            {
                var read = await output.ReadAsync(_buffer.AsMemory()).ConfigureAwait(false);
                _count += read;
                if (read == 0 || _count > longest)
                    return null;

                var parts = new string(_buffer, 0, read).Split('\n');
                foreach (var end in parts[..^1])
                {
                    _lines.Enqueue(_begun.Append(end).ToString());
                    _begun.Clear();
                }

                _begun.Append(parts[^1]);
            }

            return _lines.Dequeue();
        }
    }
}
