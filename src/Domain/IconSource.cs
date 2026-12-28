namespace WinContextMenuEditor.Domain;

public abstract record IconSource(string File);

/// <summary>An icon inside a program, a library or an <c>.ico</c> file.</summary>
/// <param name="Index">The position of the icon, or its resource id when negative.</param>
public sealed record ModuleIcon(string File, int Index) : IconSource(File)
{
    /// <summary>The one for a dark background; null when one serves both.</summary>
    public ModuleIcon? OnDark { get; init; }
}

/// <summary>A picture file, such as the logo of a package.</summary>
/// <param name="FileOnLight">The same picture for a light background; null when one file serves both.</param>
public sealed record ImageIcon(string File, string? FileOnLight = null) : IconSource(File);
