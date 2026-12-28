namespace WinContextMenuEditor.Domain;

/// <summary>A program that Windows offers to open files with, whatever their type.</summary>
public sealed record OpenWithItem : MenuItem
{
    public required RegistryLocation Key { get; init; }

    /// <summary>The key of the same name in the other hive.</summary>
    public RegistryLocation? OtherHiveKey { get; init; }

    public required string Command { get; init; }

    public override string Id => Key.ToString();

    public override IReadOnlyList<MenuPlace> Places => [];
}
