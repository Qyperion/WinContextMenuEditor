namespace WinContextMenuEditor.Desktop.Changes;

/// <summary>What the user has switched while a change is under way, until it is done.</summary>
internal sealed class WaitingSwitches<T>
    where T : notnull
{
    private readonly Dictionary<T, bool> _wanted = [];

    public bool Any => _wanted.Count > 0;

    /// <summary>Where the user has put each of them.</summary>
    public IReadOnlyDictionary<T, bool> Wanted => _wanted;

    public void Add(T what, bool isOn) => _wanted[what] = isOn;

    /// <summary>Has it brought to where the user has put it last. Does nothing when a turn before has done that.</summary>
    /// <param name="bring">It counts as waiting until this is over, also when that fails.</param>
    public async Task TakeTurnAsync(T what, Func<bool, Task> bring)
    {
        if (!_wanted.TryGetValue(what, out var isOn))
            return;

        try
        {
            await bring(isOn);
        }
        finally
        {
            // Put elsewhere in the meantime, it has another turn.
            if (_wanted[what] == isOn)
                _wanted.Remove(what);
        }
    }
}
