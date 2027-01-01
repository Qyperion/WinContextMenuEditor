using WinContextMenuEditor.Application.Changes;

namespace WinContextMenuEditor.UnitTests.TestSupport;

internal sealed class FakeChangeLog : IChangeLog
{
    private readonly List<Change> _changes = [];
    private readonly Dictionary<Guid, DateTimeOffset> _saved = [];

    public TimeProvider Clock { get; init; } = TimeProvider.System;

    public bool IsBroken { get; set; }

    public Change Only => _changes.Single();

    public int Count => _changes.Count;

    public ChangeHistory Read() => new([.. _changes], []);

    public IReadOnlyList<Change> ReadSavedSince(DateTimeOffset time) =>
        [.. _changes.Where(change => _saved[change.Id] >= time).OrderBy(change => _saved[change.Id])];

    public DateTimeOffset? SavedAt(Guid id) => _saved.TryGetValue(id, out var time) ? time : null;

    public void Save(Change change, DateTimeOffset? savedAt = null)
    {
        if (IsBroken)
            throw new IOException("The disk is full.");

        // The history goes by when a change was made, and not by when its record was written last.
        if (_changes.FindIndex(other => other.Id == change.Id) is >= 0 and var place)
            _changes[place] = change;
        else
            _changes.Insert(0, change);
        _saved[change.Id] = savedAt ?? Clock.GetUtcNow();
    }

    public void Remove(Guid id) => _changes.RemoveAll(change => change.Id == id);

    public void Clear() => _changes.Clear();
}
