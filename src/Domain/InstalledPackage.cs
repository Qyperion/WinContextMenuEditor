namespace WinContextMenuEditor.Domain;

/// <summary>A package registered for the current user.</summary>
public sealed record InstalledPackage
{
    public required string FullName { get; init; }

    public required string FamilyName { get; init; }

    public required string DisplayName { get; init; }

    public string? Publisher { get; init; }

    /// <summary>The folder with the manifest.</summary>
    public string? InstallPath { get; init; }

    /// <summary>The folder with the app's files. A package that only gives an installed desktop app its identity keeps nothing but
    /// the manifest in <see cref="InstallPath"/>.</summary>
    public string? ContentPath { get; init; }

    public string? LogoPath { get; init; }

    /// <summary>False for a package its maker installs, which the Store has no page for.</summary>
    public bool IsFromStore { get; init; }
}
