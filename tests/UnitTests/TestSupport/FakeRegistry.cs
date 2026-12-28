using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.UnitTests.TestSupport;

/// <summary>A registry of the keys a test names, each by its full path such as <c>HKLM\Software\…</c>.</summary>
internal sealed class FakeRegistry : IRegistryEditor
{
    /// <summary>What a key has that got no rights of its own: Windows has no key without any.</summary>
    private const string Inherited = "D:AI";

    private readonly Dictionary<string, Dictionary<string, RegistryValue>> _keys = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string?> _rights = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _denied = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _readsLeft = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTimeOffset> _written = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>What tells when a key was written.</summary>
    public TimeProvider Clock { get; set; } = TimeProvider.System;

    /// <summary>The number of changes that succeed before one fails; those after it succeed again.</summary>
    public int? FailsAfter { get; set; }

    /// <summary>All changes after the first failure fail as well.</summary>
    public bool StaysBroken { get; set; }

    public int ChangeCount { get; private set; }

    /// <summary>Lets another program step in before a change, by its number from one.</summary>
    public Action<int>? BeforeChange { get; set; }

    /// <summary>Every key, value, byte and right, to compare two states.</summary>
    public string Snapshot => string.Join('\n', _keys.OrderBy(key => key.Key, StringComparer.OrdinalIgnoreCase).Select(key =>
        $"{key.Key} {_rights.GetValueOrDefault(key.Key)?.Replace(Inherited, "", StringComparison.Ordinal)} " + string.Join(' ', key.Value.OrderBy(value => value.Key, StringComparer.OrdinalIgnoreCase)
            .Select(value => $"{value.Key}={value.Value.Type}:{Convert.ToHexString(value.Value.Bytes)}"))));

    /// <param name="values">A text, a number, or a <see cref="RegistryValue"/> of any other type.</param>
    public FakeRegistry Add(string key, params (string Name, object Value)[] values)
    {
        for (var end = key.IndexOf('\\'); end >= 0; end = key.IndexOf('\\', end + 1))
            Make(key[..end]);

        Make(key);
        foreach (var (name, value) in values)
        {
            Put(key, name, value switch
            {
                string text => RegistryValue.OfText(text),
                int number => RegistryValue.OfNumber(number),
                RegistryValue stored => stored,
                _ => throw new ArgumentException($"No type for {value}.", nameof(values)),
            });
        }

        return this;
    }

    public FakeRegistry WithRights(string key, string rights)
    {
        Add(key);
        _rights[key] = rights;
        return this;
    }

    public FakeRegistry Deny(string key)
    {
        Add(key);
        _denied.Add(key);
        return this;
    }

    /// <summary>Has another program delete the key after it was read some times.</summary>
    public FakeRegistry LoseAfter(int reads, string key)
    {
        _readsLeft[key] = reads;
        return this;
    }

    public RegistryKeyContent? Read(RegistryLocation location)
    {
        var path = location.ToString();
        if (_denied.Contains(path))
            throw new UnauthorizedAccessException();
        if (_readsLeft.TryGetValue(path, out var left) && (_readsLeft[path] = left - 1) < 0)
            return null;

        return _keys.TryGetValue(path, out var values)
            ? new RegistryKeyContent([.. _keys.Keys.Where(key => IsChild(key, path)).Select(key => key[(path.Length + 1)..])], values)
            : null;
    }

    public string? ReadRights(RegistryLocation location) =>
        _keys.ContainsKey(location.ToString()) ? _rights.GetValueOrDefault(location.ToString()) ?? Inherited : null;

    public DateTimeOffset? WrittenAt(RegistryLocation location) => _written.TryGetValue(location.ToString(), out var time) ? time : null;

    public void SetValue(RegistryLocation key, string name, RegistryValue value) => Change(() =>
    {
        if (IsLocked(key))
            throw new UnauthorizedAccessException("The key is locked.");
        KeyAt(key);
        Put(key.ToString(), name, value);
    });

    /// <summary>True when everyone is denied to set the values of the key.</summary>
    private bool IsLocked(RegistryLocation key) => _rights.GetValueOrDefault(key.ToString())?.Contains("(D;;DC;;;WD)", StringComparison.Ordinal) is true;

    public void DeleteValue(RegistryLocation key, string name) => Change(() =>
    {
        KeyAt(key).Remove(name);
        _written[key.ToString()] = Clock.GetUtcNow();
    });

    public void CreateKey(RegistryLocation key, string? rights) => Change(() =>
    {
        KeyAt(key.Parent!);
        if (!Make(key.ToString()))
            throw new IOException($"{key} is there already.");
        if (rights is not null)
            _rights[key.ToString()] = rights;
    });

    public void SetRights(RegistryLocation key, string rights) => Change(() =>
    {
        KeyAt(key);
        _rights[key.ToString()] = rights;
    });

    public void DeleteKey(RegistryLocation key) => Change(() =>
    {
        if (Read(key) is { SubKeys.Count: > 0 })
            throw new IOException($"{key} has keys in it.");
        _keys.Remove(key.ToString());
        _rights.Remove(key.ToString());
        _written.Remove(key.ToString());
    });

    /// <summary>What is there already is not written again, and leaves the key its time.</summary>
    private void Put(string key, string name, RegistryValue value)
    {
        if (_keys[key].GetValueOrDefault(name) == value)
            return;

        _keys[key][name] = value;
        _written[key] = Clock.GetUtcNow();
    }

    /// <returns>False when it is there already.</returns>
    private bool Make(string key)
    {
        if (!_keys.TryAdd(key, new(StringComparer.OrdinalIgnoreCase)))
            return false;

        // A new key is a change of the one it lies in.
        _written[key] = Clock.GetUtcNow();
        if (key.LastIndexOf('\\') is > 0 and var end)
            _written[key[..end]] = _written[key];
        return true;
    }

    private Dictionary<string, RegistryValue> KeyAt(RegistryLocation key) =>
        _keys.GetValueOrDefault(key.ToString()) ?? throw new IOException($"There is no key {key}.");

    /// <summary>Counts a change and makes it, or fails instead.</summary>
    public void Change(Action change)
    {
        ChangeCount++;
        BeforeChange?.Invoke(ChangeCount);
        if (FailsAfter is { } count && (ChangeCount == count + 1 || (StaysBroken && ChangeCount > count)))
            throw new UnauthorizedAccessException("Access is denied.");

        change();
    }

    private static bool IsChild(string key, string parent) =>
        key.Length > parent.Length + 1 && key.StartsWith(parent + '\\', StringComparison.OrdinalIgnoreCase) && key.IndexOf('\\', parent.Length + 1) < 0;
}
