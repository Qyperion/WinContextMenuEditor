using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Changes;

/// <summary>The files of the menus as they would be after some writes, none of which is made.</summary>
internal sealed class FilesDraft(IMenuFiles files) : IMenuFilesEditor
{
    private readonly Dictionary<string, (MenuFile File, FileContent? Content)> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (MenuFile Group, FileAttributes? Attributes)> _groups = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<string> FilesIn(MenuFolder folder, string? group = null) => Changed(
        files.FilesIn(folder, group),
        _files.Values.Where(entry => entry.File.Folder == folder && string.Equals(entry.File.Group, group, StringComparison.OrdinalIgnoreCase))
            .Select(entry => (entry.File.Name, IsThere: entry.Content is not null)));

    public IReadOnlyList<string> GroupsIn(MenuFolder folder) => Changed(
        files.GroupsIn(folder), _groups.Values.Where(entry => entry.Group.Folder == folder).Select(entry => (entry.Group.Name, IsThere: entry.Attributes is not null)));

    public FileContent? Read(MenuFile file) => _files.TryGetValue(file.ToString(), out var changed) ? changed.Content : files.Read(file);

    public FileAttributes? ReadGroup(MenuFile group) => _groups.TryGetValue(group.ToString(), out var changed) ? changed.Attributes : files.ReadGroup(group);

    public string PathOf(MenuFile file) => files.PathOf(file);

    public IReadOnlyList<DefaultFile> DefaultsOf(MenuFolder folder) => files.DefaultsOf(folder);

    public void Create(MenuFile file, FileContent content) => _files[file.ToString()] = (file, content);

    public void Replace(MenuFile file, FileContent before, FileContent after) => _files[file.ToString()] = (file, after);

    public void Delete(MenuFile file, FileContent content) => _files[file.ToString()] = (file, null);

    public void CreateGroup(MenuFile group, FileAttributes attributes) => _groups[group.ToString()] = (group, attributes);

    public void DeleteGroup(MenuFile group) => _groups[group.ToString()] = (group, null);

    private static List<string> Changed(IReadOnlyList<string> names, IEnumerable<(string Name, bool IsThere)> changes)
    {
        var changed = changes.ToList();
        return [.. names.Except(changed.Select(entry => entry.Name), StringComparer.OrdinalIgnoreCase), .. changed.Where(entry => entry.IsThere).Select(entry => entry.Name)];
    }
}
