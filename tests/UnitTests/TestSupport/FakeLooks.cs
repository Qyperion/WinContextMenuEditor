using System.Text;

using WinContextMenuEditor.Application.Looks;

namespace WinContextMenuEditor.UnitTests.TestSupport;

/// <summary>Processes that write what a test says, and end as it says.</summary>
internal sealed class FakeLookPrograms(Func<LookRequest, FakeLookProgram> start) : ILookPrograms
{
    public List<LookRequest> Started { get; } = [];

    /// <summary>How many of them ran at the same time at most.</summary>
    public int MostAtOnce { get; private set; }

    public int Running { get; private set; }

    public ILookProgram Start(LookRequest request)
    {
        Started.Add(request);
        MostAtOnce = Math.Max(MostAtOnce, ++Running);
        var program = start(request);
        program.Ended = () => Running--;
        return program;
    }
}

/// <param name="output">The pieces in which it arrives.</param>
/// <param name="exitCode">Null for a process that never ends by itself.</param>
internal sealed class FakeLookProgram(IEnumerable<string> output, int? exitCode = 0) : ILookProgram
{
    private readonly TaskCompletionSource _killed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Action? Ended { get; set; }

    public bool IsEnded { get; private set; }

    public TextReader Output => new Pieces(output.GetEnumerator(), exitCode is null ? _killed.Task : Task.CompletedTask);

    public async Task<int> WaitForExitAsync()
    {
        if (exitCode is null)
            await _killed.Task;
        return exitCode ?? -1;
    }

    public void Dispose()
    {
        IsEnded = true;
        _killed.TrySetResult();
        Ended?.Invoke();
    }

    private sealed class Pieces(IEnumerator<string> pieces, Task end) : TextReader
    {
        private readonly StringBuilder _rest = new();

        public override async ValueTask<int> ReadAsync(Memory<char> buffer, CancellationToken cancellationToken = default)
        {
            if (_rest.Length == 0)
            {
                if (!pieces.MoveNext())
                {
                    await end;
                    return 0;
                }

                _rest.Append(pieces.Current);
            }

            var count = Math.Min(buffer.Length, _rest.Length);
            _rest.CopyTo(0, buffer.Span, count);
            _rest.Remove(0, count);
            return count;
        }
    }
}

internal sealed class FakeSamples : ILookSamples
{
    public bool HasNone { get; init; }

    public List<string> Log { get; } = [];

    public ISampleThing? Make(LookSample sample)
    {
        Log.Add($"made {sample.Kind}{sample.Extension}");
        return HasNone ? null : new Thing(this);
    }

    public ISampleThing? MakeToSpare(LookSample sample) => Make(sample);

    private sealed class Thing(FakeSamples samples) : ISampleThing
    {
        public string Path => @"C:\sample";

        public void Dispose() => samples.Log.Add("gone");
    }
}
