namespace WinContextMenuEditor.Application.Changes;

/// <summary>Keeps every change, so that it can be undone later, also after the app was closed.</summary>
public interface IChangeLog
{
    /// <summary>The newest first.</summary>
    ChangeHistory Read();

    /// <summary>The changes that were recorded, made, undone or made again since then, the last of them last. Those that cannot be read are
    /// left out.</summary>
    IReadOnlyList<Change> ReadSavedSince(DateTimeOffset time);

    /// <summary>Adds the change, or takes the place of the one with the same id.</summary>
    /// <exception cref="IOException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    void Save(Change change);

    /// <exception cref="IOException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    void Remove(Guid id);

    /// <summary>Forgets all changes, and leaves nothing of the log behind.</summary>
    /// <exception cref="IOException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    void Clear();
}

/// <param name="Unreadable">The files that are no records of a change.</param>
public sealed record ChangeHistory(IReadOnlyList<Change> Changes, IReadOnlyList<string> Unreadable);
