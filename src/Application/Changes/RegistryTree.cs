using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Changes;

/// <summary>A key with everything in it: enough to put it back exactly as it was.</summary>
/// <param name="Rights">See <see cref="IRegistry.ReadRights"/>.</param>
public sealed record RegistryTree(IReadOnlyList<NamedValue> Values, IReadOnlyList<NamedTree> SubKeys, string? Rights = null)
{
    public static readonly RegistryTree Empty = new([], []);

    public bool IsEmpty => Values.Count == 0 && SubKeys.Count == 0;

    /// <summary>For a copy, which gets the rights of the place it is put into.</summary>
    public RegistryTree WithoutRights => new(Values, [.. SubKeys.Select(key => key with { Tree = key.Tree.WithoutRights })]);

    /// <returns>Null when there is no such key.</returns>
    /// <exception cref="UnauthorizedAccessException">A part of the key may not be read: a copy without it would look whole.</exception>
    public static RegistryTree? Read(IRegistry registry, RegistryLocation key)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(key);

        return registry.Read(key) is not { } content ? null : new RegistryTree(
            [.. content.Values.Select(value => new NamedValue(value.Key, value.Value))],
            [.. content.SubKeys.Select(name => new NamedTree(name, Read(registry, key.Child(name)) ?? Empty))],
            registry.ReadRights(key));
    }

    /// <summary>Compares what the keys hold. The rights are left out: they decide who may change the key, not what it does.</summary>
    public bool HoldsSameAs(RegistryTree? other)
    {
        if (other is null || other.Values.Count != Values.Count || other.SubKeys.Count != SubKeys.Count)
            return false;

        var values = other.Values.ToDictionary(value => value.Name, value => value.Value, StringComparer.OrdinalIgnoreCase);
        var subKeys = other.SubKeys.ToDictionary(key => key.Name, key => key.Tree, StringComparer.OrdinalIgnoreCase);
        return Values.All(value => values.TryGetValue(value.Name, out var found) && found == value.Value)
            && SubKeys.All(key => subKeys.TryGetValue(key.Name, out var found) && found.HoldsSameAs(key.Tree));
    }
}

/// <param name="Name">Empty for the default value.</param>
public sealed record NamedValue(string Name, RegistryValue Value);

public sealed record NamedTree(string Name, RegistryTree Tree);
