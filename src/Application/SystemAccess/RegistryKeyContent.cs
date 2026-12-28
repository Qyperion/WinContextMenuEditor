namespace WinContextMenuEditor.Application.SystemAccess;

/// <param name="Values">The values by name, whatever its case. The default value has an empty name.</param>
public sealed record RegistryKeyContent(IReadOnlyList<string> SubKeys, IReadOnlyDictionary<string, RegistryValue> Values);
