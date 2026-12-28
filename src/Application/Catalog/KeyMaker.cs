using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>Tells the keys Windows itself has made from those of other programs, for an item that has nothing else to tell it by: what
/// is behind it is not there. Windows registers more than it installs, and that is no trace of a removed app.</summary>
internal static class KeyMaker
{
    // The installer of Windows; nobody else writes under its name.
    private const string InstallerOfWindows = "O:S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464";

    // Most keys of Windows are its own as well, but so are those of apps that come as an .msi.
    private const string System = "O:SY";

    /// <param name="keys">All that make the item.</param>
    /// <returns>The owner, or Windows in the place of one that nobody knows.</returns>
    public static OwnerApp OwnerOf(IRegistry registry, IEnumerable<RegistryLocation?> keys, OwnerApp owner, ReadProblem? problem) =>
        owner.Name is null && problem is { Kind: ReadProblemKind.FileMissing or ReadProblemKind.ClassNotRegistered or ReadProblemKind.NoAction }
        && keys.OfType<RegistryLocation>().Any(key => key.Hive is Hive.LocalMachine && IsOfWindows(registry.ReadRights(key), problem))
            ? owner with { Name = OwnerApp.Windows }
            : owner;

    /// <summary>A path tells of itself whether it is one of Windows. A class or a name alone does not, and neither does nothing at all.</summary>
    private static bool IsOfWindows(string? rights, ReadProblem problem) =>
        rights?.StartsWith(InstallerOfWindows, StringComparison.Ordinal) is true
        || (rights?.StartsWith(System, StringComparison.Ordinal) is true && (problem.Kind is not ReadProblemKind.FileMissing || !problem.Detail.Contains('\\', StringComparison.Ordinal)));
}
