using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>A key under <c>Software\Classes</c> as Windows sees it: the keys of both hives in one, each value taken from the
/// current user's key first. Unlike <c>HKEY_CLASSES_ROOT</c> it still tells which key holds what.</summary>
internal sealed class MergedKey
{
    private readonly IRegistry _registry;
    private readonly string _path;
    private readonly Hive? _only;
    private readonly List<(RegistryLocation Location, RegistryKeyContent Content)> _layers = [];
    private readonly List<ReadProblem> _problems = [];

    private MergedKey(IRegistry registry, string path, Hive? only)
    {
        (_registry, _path, _only) = (registry, path, only);

        foreach (var hive in new[] { Hive.CurrentUser, Hive.LocalMachine }.Where(hive => only is null || hive == only))
        {
            var location = new RegistryLocation(hive, path);
            try
            {
                if (registry.Read(location) is { } content)
                    _layers.Add((location, content));
            }
            catch (UnauthorizedAccessException)
            {
                _problems.Add(new ReadProblem(ReadProblemKind.KeyUnreadable, location.ToString()));
            }
        }
    }

    public IReadOnlyList<ReadProblem> Problems => _problems;

    /// <summary>The keys that are there, that of the user first.</summary>
    public IReadOnlyList<RegistryLocation> Locations => [.. _layers.Select(layer => layer.Location)];

    public string Name => _path[(_path.LastIndexOf('\\') + 1)..];

    public bool Exists => _layers.Count > 0 || _problems.Count > 0;

    /// <param name="only">The hive that is looked at as if there were no other; null for both, as Windows does.</param>
    /// <remarks>The store of commands is not merged: Windows takes that of all users, whatever this one has.</remarks>
    public static MergedKey Read(IRegistry registry, string path, Hive? only = null) =>
        new(registry, path, only ?? (path.StartsWith(RegistryLocation.CommandStore, StringComparison.OrdinalIgnoreCase) ? Hive.LocalMachine : null));

    public MergedKey Child(string name) => new(_registry, $@"{_path}\{name}", _only);

    public IEnumerable<string> SubKeys => _layers.SelectMany(layer => layer.Content.SubKeys);

    public bool HasSubKey(string name) => _layers.Exists(layer => layer.Content.SubKeys.Contains(name, StringComparer.OrdinalIgnoreCase));

    public bool Has(string value) => _layers.Exists(layer => layer.Content.Values.ContainsKey(value));

    public string? Text(string value) => Value(value)?.Text;

    public int? Number(string value) => Value(value)?.Number;

    public IReadOnlyList<string>? Texts(string value) => Value(value)?.Texts;

    public byte[]? Bytes(string value) => Value(value)?.Bytes;

    /// <summary>The value of the name in each hive that has it.</summary>
    public IEnumerable<StoredValue> All(string value)
    {
        foreach (var (location, content) in _layers)
        {
            // The name goes into a mark that has to be found again, so it keeps the case it is stored in.
            foreach (var (name, data) in content.Values.Where(stored => string.Equals(stored.Key, value, StringComparison.OrdinalIgnoreCase)))
                yield return new StoredValue(location, name, data);
        }
    }

    private RegistryValue? Value(string name)
    {
        foreach (var (_, content) in _layers)
        {
            if (content.Values.TryGetValue(name, out var data))
                return data;
        }

        return null;
    }

    internal readonly record struct StoredValue(RegistryLocation Key, string Name, RegistryValue Value)
    {
        public int? Number => Value.Number;
    }
}
