using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Changes;

/// <summary>The registry as it would be after some writes, none of which is made.</summary>
internal sealed class RegistryDraft(IRegistry registry) : IRegistryEditor
{
    private readonly Dictionary<string, DraftKey?> _changed = new(StringComparer.OrdinalIgnoreCase);

    public RegistryKeyContent? Read(RegistryLocation location) =>
        _changed.TryGetValue(location.ToString(), out var key) ? key?.Content : registry.Read(location);

    public string? ReadRights(RegistryLocation location) =>
        _changed.TryGetValue(location.ToString(), out var key) ? key?.Rights : registry.ReadRights(location);

    /// <summary>What is not written yet has no time.</summary>
    public DateTimeOffset? WrittenAt(RegistryLocation location) => _changed.ContainsKey(location.ToString()) ? null : registry.WrittenAt(location);

    public void SetValue(RegistryLocation key, string name, RegistryValue value) => Change(key).Values[name] = value;

    public void DeleteValue(RegistryLocation key, string name) => Change(key).Values.Remove(name);

    public void CreateKey(RegistryLocation key, string? rights)
    {
        if (key.Parent is { } parent)
            Change(parent).SubKeys.Add(key.Name);
        _changed[key.ToString()] = new DraftKey([], new(StringComparer.OrdinalIgnoreCase), rights);
    }

    public void SetRights(RegistryLocation key, string rights) => _changed[key.ToString()] = Change(key) with { Rights = rights };

    public void DeleteKey(RegistryLocation key)
    {
        if (key.Parent is { } parent)
            Change(parent).SubKeys.RemoveAll(name => string.Equals(name, key.Name, StringComparison.OrdinalIgnoreCase));
        _changed[key.ToString()] = null;
    }

    private DraftKey Change(RegistryLocation location)
    {
        if (_changed.TryGetValue(location.ToString(), out var changed) && changed is not null)
            return changed;

        var content = Read(location) ?? throw new KeyGoneException(location);
        return _changed[location.ToString()] = new DraftKey(
            [.. content.SubKeys], new Dictionary<string, RegistryValue>(content.Values, StringComparer.OrdinalIgnoreCase), registry.ReadRights(location));
    }

    private sealed record DraftKey(List<string> SubKeys, Dictionary<string, RegistryValue> Values, string? Rights)
    {
        public RegistryKeyContent Content => new([.. SubKeys], new Dictionary<string, RegistryValue>(Values, StringComparer.OrdinalIgnoreCase));
    }
}
