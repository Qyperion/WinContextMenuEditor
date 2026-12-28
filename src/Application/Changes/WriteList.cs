using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Changes;

/// <summary>Collects writes. Each is made on a draft at once, so the next one starts from the state the last one leaves.</summary>
/// <param name="files">Null for a change that has nothing to do with files.</param>
internal sealed class WriteList(IRegistry registry, IMenuFiles? files = null)
{
    private readonly RegistryDraft _draft = new(registry);
    private readonly FilesDraft? _files = files is null ? null : new(files);
    private readonly List<ChangeWrite> _writes = [];

    /// <summary>The registry as it is after the writes so far.</summary>
    public IRegistry Registry => _draft;

    /// <summary>The files as they are after the writes so far.</summary>
    public IMenuFiles Files => _files ?? throw new InvalidOperationException("This change has nothing to do with files.");

    public IReadOnlyList<ChangeWrite> Writes => _writes;

    /// <summary>True when all is as the write leaves it.</summary>
    public bool Holds(ChangeWrite write) => ChangeWriter.Holds(_draft, _files, write);

    /// <param name="value">Null to delete the value.</param>
    /// <param name="part">See <see cref="ValueWrite.Part"/>.</param>
    public void Set(RegistryLocation key, string name, RegistryValue? value, NumberPart? part = null)
    {
        var before = _draft.Read(key)?.Values.GetValueOrDefault(name);
        if (before == value)
            return;

        if (value is not null)
            EnsureKey(key);
        Add(new ValueWrite(key, name, before, value) { Part = part });
    }

    /// <summary>Each missing key on the way is a write of its own: undoing them leaves no empty keys behind.</summary>
    public void EnsureKey(RegistryLocation key)
    {
        if (_draft.Read(key) is not null)
            return;

        if (key.Parent is { } parent)
            EnsureKey(parent);
        Add(new KeyWrite(key, Before: null, RegistryTree.Empty));
    }

    /// <summary>Makes the key or the group that something lies in which is about to be written.</summary>
    public void EnsurePlaceOf(ChangeWrite write)
    {
        if (write is KeyWrite { After: not null, Key.Parent: { } parent })
            EnsureKey(parent);
        else if (write is FileWrite { After: not null, File: { Group: { } group } file })
            EnsureGroup(new MenuFile(file.Folder, group));
    }

    public void Delete(RegistryLocation key)
    {
        if (RegistryTree.Read(_draft, key) is { } tree)
            Add(new KeyWrite(key, tree, After: null));
    }

    /// <summary>Puts a key in the place of what is there now.</summary>
    public void Put(RegistryLocation key, RegistryTree tree)
    {
        Delete(key);
        if (key.Parent is { } parent)
            EnsureKey(parent);
        Add(new KeyWrite(key, Before: null, tree));
    }

    public void Move(RegistryLocation from, RegistryLocation to)
    {
        if (from == to || RegistryTree.Read(_draft, from) is not { } tree)
            return;

        Put(to, tree);
        Add(new KeyWrite(from, tree, After: null));
    }

    /// <summary>Has no effect on a key that is not there.</summary>
    public void SetRights(RegistryLocation key, string rights)
    {
        if (_draft.ReadRights(key) is { } before && before != rights)
            Add(new RightsWrite(key, before, rights));
    }

    /// <param name="content">Null to delete the file.</param>
    public void Set(MenuFile file, FileContent? content)
    {
        var before = Files.Read(file);
        if (before == content)
            return;

        if (content is not null && file.Group is { } group)
            EnsureGroup(new MenuFile(file.Folder, group));
        Add(new FileWrite(file, before, content));
    }

    public void Rename(MenuFile file, string name)
    {
        if (string.Equals(file.Name, name, StringComparison.Ordinal) || Files.Read(file) is not { } content)
            return;

        // To Windows the same name in another case is the same file.
        if (string.Equals(file.Name, name, StringComparison.OrdinalIgnoreCase))
        {
            Set(file, content: null);
            Set(file.Beside(name), content);
            return;
        }

        Set(file.Beside(name), content);
        Set(file, content: null);
    }

    public void Add(ChangeWrite write)
    {
        new ChangeWriter(_draft, _files).Write([write]);
        _writes.Add(write);
    }

    private void EnsureGroup(MenuFile group)
    {
        // As Windows makes them: without the mark it would not read the names in the user's language.
        if (Files.ReadGroup(group) is null)
            Add(new GroupWrite(group, Before: null, FileAttributes.Directory | FileAttributes.ReadOnly));
    }
}
