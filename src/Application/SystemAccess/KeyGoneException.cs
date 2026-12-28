using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.SystemAccess;

/// <summary>What the menus were read from is no longer there.</summary>
public sealed class KeyGoneException(RegistryLocation key) : IOException($"There is no key {key}.");
