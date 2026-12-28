namespace WinContextMenuEditor.Domain;

/// <summary>Where a registration applies: the current user's hive is "for me", the machine's is "for all users" and needs
/// administrator rights to change.</summary>
public enum Hive
{
    CurrentUser,
    LocalMachine,
}

/// <summary>A key in the hive it physically lies in, never in the merged <c>HKEY_CLASSES_ROOT</c>.</summary>
/// <param name="Path">The path from the root of the hive.</param>
public sealed record RegistryLocation(Hive Hive, string Path)
{
    public const string Classes = @"Software\Classes";

    public const string BlockedClasses = @"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked";
    public const string CommandStore = @"Software\Microsoft\Windows\CurrentVersion\Explorer\CommandStore\shell";

    /// <summary>Where Windows keeps, for each extension the user has opened, which program they chose.</summary>
    public const string ChosenPrograms = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts";

    /// <summary>Where this app keeps the user's commands for the modern menu.</summary>
    public static readonly RegistryLocation ModernMenu = new(Hive.CurrentUser, @"Software\WinContextMenuEditor\ModernMenu");

    public static readonly RegistryLocation ModernCommands = ModernMenu.Child("shell");

    public string Name => Path[(Path.LastIndexOf('\\') + 1)..];

    /// <summary>The key as the Registry Editor writes it.</summary>
    public string FullName => $@"{(Hive is Hive.CurrentUser ? "HKEY_CURRENT_USER" : "HKEY_LOCAL_MACHINE")}\{Path}";

    /// <summary>True for the list of the classes Windows is told not to load.</summary>
    public bool IsBlockedClasses => string.Equals(Path, BlockedClasses, StringComparison.OrdinalIgnoreCase);

    /// <summary>Null at the root of the hive.</summary>
    public RegistryLocation? Parent => Path.LastIndexOf('\\') is > 0 and var end ? this with { Path = Path[..end] } : null;

    public RegistryLocation Child(string name) => this with { Path = $@"{Path}\{name}" };

    public RegistryLocation In(Hive hive) => this with { Hive = hive };

    /// <summary>True for the same key, in whatever letters it is written: Windows makes no difference between them.</summary>
    public bool IsSameAs(RegistryLocation? other) => Hive == other?.Hive && string.Equals(Path, other.Path, StringComparison.OrdinalIgnoreCase);

    public override string ToString() => $@"{(Hive is Hive.CurrentUser ? "HKCU" : "HKLM")}\{Path}";
}
