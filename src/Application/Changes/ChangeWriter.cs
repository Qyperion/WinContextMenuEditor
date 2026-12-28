using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Changes;

public interface IChangeWriter
{
    /// <summary>Writes all of the list or nothing.</summary>
    /// <exception cref="ChangeConflictException">Something does not hold what a write takes for granted, or what was just written to it. Nothing is
    /// changed.</exception>
    /// <exception cref="IncompleteChangeException">A write failed, and what was written before it could not be taken back.</exception>
    /// <exception cref="UnauthorizedAccessException">Nothing is changed.</exception>
    /// <exception cref="IOException">Nothing is changed.</exception>
    void Write(IReadOnlyList<ChangeWrite> writes);
}

/// <summary>Something else changed the key or the file since it was read.</summary>
/// <param name="place">See <see cref="ChangeWrite.Place"/>.</param>
public sealed class ChangeConflictException(string place) : IOException($"{place} was changed by something else.")
{
    public string Place { get; } = place;
}

/// <summary>What was to be changed is left between two states.</summary>
public sealed class IncompleteChangeException(string message, Exception? innerException = null) : IOException(message, innerException);

/// <param name="files">Null where only the registry is written to.</param>
public sealed class ChangeWriter(IRegistryEditor registry, IMenuFilesEditor? files = null) : IChangeWriter
{
    private IMenuFilesEditor Files => files ?? throw new InvalidOperationException("There are no files to write to here.");

    public void Write(IReadOnlyList<ChangeWrite> writes)
    {
        ArgumentNullException.ThrowIfNull(writes);

        var begun = new Stack<ChangeWrite>();
        var created = new HashSet<RegistryLocation>();
        try
        {
            foreach (var write in writes)
            {
                if (!Holds(registry, files, write.Reversed))
                    throw new ChangeConflictException(write.Place);

                // What is put back after a failure is what was there, not what the list says of it: the list may be somebody else's,
                // and nobody compared the rights.
                begun.Push(write is KeyWrite { Before: not null } key ? key with { Before = RegistryTree.Read(registry, key.Key) } : write);
                Make(begun.Peek(), created);
                if (!Holds(registry, files, write))
                    throw new ChangeConflictException(write.Place);
            }
        }
        catch (Exception exception)
        {
            // Whatever went wrong, nothing must stay between two states.
            TakeBack(begun, created, exception);
            throw;
        }
    }

    /// <summary>True when all is as the write leaves it.</summary>
    internal static bool Holds(IRegistry registry, IMenuFiles? files, ChangeWrite write) => write switch
    {
        ValueWrite value => registry.Read(value.Key)?.Values.GetValueOrDefault(value.Name) == value.After,
        KeyWrite { After: { } tree } key => tree.HoldsSameAs(RegistryTree.Read(registry, key.Key)),
        KeyWrite key => registry.Read(key.Key) is null,
        RightsWrite rights => registry.ReadRights(rights.Key) == rights.After,
        FileWrite file => files is not null && files.Read(file.File) == file.After,
        GroupWrite group => files is not null && files.ReadGroup(group.Group) == group.After,
        _ => throw new ArgumentException(message: null, nameof(write)),
    };

    /// <param name="created">Takes the keys that were not there before.</param>
    private void Make(ChangeWrite write, HashSet<RegistryLocation> created)
    {
        switch (write)
        {
            case ValueWrite { After: { } after } value:
                registry.SetValue(value.Key, value.Name, after);
                break;
            case ValueWrite value:
                registry.DeleteValue(value.Key, value.Name);
                break;
            case KeyWrite { Before: null, After: { } tree } key:
                Complete(key.Key, tree, created);
                break;
            case KeyWrite { Before: { } tree, After: null } key:
                Delete(key.Key, tree);
                break;
            case RightsWrite rights:
                registry.SetRights(rights.Key, rights.After);
                break;
            case FileWrite { Before: null, After: { } after } file:
                Files.Create(file.File, after);
                break;
            case FileWrite { Before: { } before, After: { } after } file:
                Files.Replace(file.File, before, after);
                break;
            case FileWrite { Before: { } before } file:
                Files.Delete(file.File, before);
                break;
            case GroupWrite { Before: null, After: { } attributes } group:
                Files.CreateGroup(group.Group, attributes);
                break;
            case GroupWrite { Before: not null, After: null } group:
                Files.DeleteGroup(group.Group);
                break;
            default:
                throw new ArgumentException("What is written is either created, changed or deleted.", nameof(write));
        }
    }

    /// <param name="begun">The last of them may be done in part.</param>
    private void TakeBack(Stack<ChangeWrite> begun, HashSet<RegistryLocation> created, Exception reason)
    {
        List<Exception> failures = [];
        foreach (var write in begun)
        {
            try
            {
                if (Holds(registry, files, write.Reversed))
                    continue;

                switch (write)
                {
                    case KeyWrite { Before: null, After: { } tree } key:
                        // One that somebody else made in the meantime is theirs.
                        if (created.Contains(key.Key))
                            Delete(key.Key, tree);
                        break;
                    case KeyWrite { Before: { } tree } key:
                        Complete(key.Key, tree, created);
                        break;
                    // One that somebody else made or changed in the meantime is theirs.
                    case FileWrite or GroupWrite when !Holds(registry, files, write):
                        break;
                    default:
                        Make(write.Reversed, created);
                        break;
                }
            }
            catch (Exception exception)
            {
                // Whatever it was, the rest can still be put back.
                failures.Add(exception);
            }
        }

        if (failures.Count > 0)
            throw new IncompleteChangeException($"{reason.Message} {failures[0].Message}", reason);
    }

    /// <summary>Adds what the key lacks, the key itself included.</summary>
    private void Complete(RegistryLocation key, RegistryTree tree, HashSet<RegistryLocation> created)
    {
        if (registry.Read(key) is not { } content)
        {
            registry.CreateKey(key, tree.Rights);
            created.Add(key);
            content = new RegistryKeyContent([], new Dictionary<string, RegistryValue>(StringComparer.OrdinalIgnoreCase));
        }

        foreach (var (name, value) in tree.Values)
        {
            if (content.Values.GetValueOrDefault(name) != value)
                registry.SetValue(key, name, value);
        }

        foreach (var (name, subKey) in tree.SubKeys)
            Complete(key.Child(name), subKey, created);
    }

    /// <summary>Deletes what the tree names and nothing else: a key with more in it than that stays.</summary>
    private void Delete(RegistryLocation key, RegistryTree tree)
    {
        if (registry.Read(key) is null)
            return;

        foreach (var (name, subKey) in tree.SubKeys)
            Delete(key.Child(name), subKey);

        // Keys nobody named keep Windows from deleting this one. Values do not.
        var known = tree.Values.ToLookup(value => value.Name, value => value.Value, StringComparer.OrdinalIgnoreCase);
        if (registry.Read(key)?.Values.Any(value => !known[value.Key].Contains(value.Value)) is true)
            throw new ChangeConflictException(key.ToString());

        registry.DeleteKey(key);
    }
}
