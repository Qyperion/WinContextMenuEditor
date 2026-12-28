namespace WinContextMenuEditor.Domain;

/// <summary>The app an item belongs to, as its package or the file behind the item names it.</summary>
/// <param name="File">The program or library behind the item, also when it is missing on the disk.</param>
public sealed record OwnerApp(string? Name, string? Publisher, string? File)
{
    /// <summary>The name every file of Windows itself gets, whatever the file calls its product.</summary>
    public const string Windows = "Windows";

    public static readonly OwnerApp Unknown = new(Name: null, Publisher: null, File: null);

    public bool IsWindows => Name == Windows;
}
