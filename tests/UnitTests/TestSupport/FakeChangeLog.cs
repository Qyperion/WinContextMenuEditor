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

    public void Save(Change change)
    {
        if (IsBroken)
            throw new IOException("The disk is full.");

        Remove(change.Id);
        _changes.Insert(0, change);
        _saved[change.Id] = Clock.GetUtcNow();
    }

    public void Remove(Guid id) => _changes.RemoveAll(change => change.Id == id);

    public void Clear() => _changes.Clear();
}
