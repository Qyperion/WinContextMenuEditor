using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.UnitTests.TestSupport;

/// <summary>The files a test names, each by its path such as <c>WinX\Group1\1 - Desktop.lnk</c>.</summary>
/// <param name="registry">Counts the changes and lets one of them fail, for the registry and the files together.</param>
internal sealed class FakeMenuFiles(FakeRegistry registry) : IMenuFilesEditor
{
    private readonly Dictionary<string, FileContent> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, FileAttributes> _groups = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _denied = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<DefaultFile> _defaults = [];

    /// <summary>Every group, file, byte and attribute, to compare two states.</summary>
    public string Snapshot => string.Join('\n',
        _groups.Select(group => $"{group.Key} {group.Value}").Concat(_files.Select(file => $"{file.Key} {file.Value.Attributes} {Convert.ToHexString(file.Value.Bytes)}")).Order(StringComparer.Ordinal));

    public FakeMenuFiles Add(string path, string content, FileAttributes attributes = FileAttributes.Archive)
    {
        var file = FileAt(path);
        if (file.Group is { } group)
            _groups.TryAdd($@"{file.Folder}\{group}", FileAttributes.Directory | FileAttributes.ReadOnly);
        _files[path] = ContentOf(content, attributes);
        return this;
    }

    public FakeMenuFiles AddDefault(string path, string content, FileAttributes attributes = FileAttributes.Archive)
    {
        _defaults.Add(new DefaultFile(FileAt(path), ContentOf(content, attributes)));
        return this;
    }

    public FakeMenuFiles AddGroup(string path, FileAttributes attributes)
    {
        _groups[path] = attributes;
        return this;
    }

    /// <summary>A file that is there, but is too large or belongs to somebody else.</summary>
    public FakeMenuFiles Deny(string path)
    {
        Add(path, "");
        _denied.Add(path);
        return this;
    }

    /// <summary>A folder that cannot be looked into.</summary>
    public FakeMenuFiles DenyFolder(MenuFolder folder)
    {
        _denied.Add(folder.ToString());
        return this;
    }

    public FakeMenuFiles Remove(string path)
    {
        _files.Remove(path);
        return this;
    }

    public string? TextOf(string path) => _files.TryGetValue(path, out var content) ? System.Text.Encoding.UTF8.GetString(content.Bytes) : null;

    public IReadOnlyList<string> FilesIn(MenuFolder folder, string? group = null) => _denied.Contains(folder.ToString()) ? throw new UnauthorizedAccessException("Access is denied.") :
        [.. _files.Keys.Select(FileAt).Where(file => file.Folder == folder && string.Equals(file.Group, group, StringComparison.OrdinalIgnoreCase)).Select(file => file.Name)];

    public IReadOnlyList<string> GroupsIn(MenuFolder folder) => [.. _groups.Keys.Select(FileAt).Where(group => group.Folder == folder).Select(group => group.Name)];

    public FileContent? Read(MenuFile file) => _denied.Contains(file.ToString()) ? throw new IOException($"{file} is too large.") : _files.GetValueOrDefault(file.ToString());

    public FileAttributes? ReadGroup(MenuFile group) => _groups.TryGetValue(group.ToString(), out var attributes) ? attributes : null;

    public string PathOf(MenuFile file) => $@"C:\Users\Test\{file}";

    public IReadOnlyList<DefaultFile> DefaultsOf(MenuFolder folder) => [.. _defaults.Where(entry => entry.File.Folder == folder)];

    public void Create(MenuFile file, FileContent content) => registry.Change(() =>
    {
        if (file.Group is { } group && !_groups.ContainsKey($@"{file.Folder}\{group}"))
            throw new IOException($"There is no group {group}.");
        if (!_files.TryAdd(file.ToString(), content))
            throw new IOException($"{file} is there already.");
    });

    public void Replace(MenuFile file, FileContent before, FileContent after) => registry.Change(() =>
    {
        ThrowUnlessSame(file, before);
        _files[file.ToString()] = after;
    });

    public void Delete(MenuFile file, FileContent content) => registry.Change(() =>
    {
        ThrowUnlessSame(file, content);
        _files.Remove(file.ToString());
    });

    public void CreateGroup(MenuFile group, FileAttributes attributes) => registry.Change(() => _groups.Add(group.ToString(), attributes));

    public void DeleteGroup(MenuFile group) => registry.Change(() =>
    {
        if (FilesIn(group.Folder, group.Name).Count > 0)
            throw new IOException($"{group} has files in it.");
        _groups.Remove(group.ToString());
    });

    private void ThrowUnlessSame(MenuFile file, FileContent content)
    {
        if (_files.GetValueOrDefault(file.ToString()) != content)
            throw new IOException($"{file} was changed by something else.");
    }

    private static MenuFile FileAt(string path) => new(Enum.Parse<MenuFolder>(path[..path.IndexOf('\\', StringComparison.Ordinal)]), path[(path.IndexOf('\\', StringComparison.Ordinal) + 1)..]);

    private static FileContent ContentOf(string text, FileAttributes attributes) => new(System.Text.Encoding.UTF8.GetBytes(text), attributes);
}
