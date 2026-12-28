using System.Security.AccessControl;
using System.Security.Principal;

namespace WinContextMenuEditor.Infrastructure.Windows.Elevation;

/// <summary>Tells whether the files of a folder are safe from programs without administrator rights. Whoever can put another file in the
/// place of the elevated helper gets the rights the user gives to the helper.</summary>
public static class FolderRights
{
    private const int Generic = unchecked((int)0xA0000000); // GENERIC_READ | GENERIC_EXECUTE
    private const int Harmless = (int)(FileSystemRights.ReadAndExecute | FileSystemRights.Synchronize) | Generic;

    /// <summary>To make a new file or folder beside the others hurts none of them.</summary>
    private const int HarmlessAbove = Harmless | (int)(FileSystemRights.CreateFiles | FileSystemRights.CreateDirectories | FileSystemRights.WriteAttributes | FileSystemRights.WriteExtendedAttributes);

    /// <summary>Those who may change any file anyway.</summary>
    public static IReadOnlyList<SecurityIdentifier> Administrators { get; } = new SecurityIdentifier[]
    {
        new(WellKnownSidType.LocalSystemSid, domainSid: null),
        new(WellKnownSidType.BuiltinAdministratorsSid, domainSid: null),
        new("S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464"), // TrustedInstaller
    };

    /// <param name="files">Names of files in the folder.</param>
    /// <returns>False also when it cannot be told.</returns>
    public static bool KeepOthersOut(string folder, params string[] files)
    {
        ArgumentNullException.ThrowIfNull(files);

        try
        {
            var place = new DirectoryInfo(folder);
            return IsSafe(place.GetAccessControl(), Harmless)
                && files.All(name => IsSafe(new FileInfo(Path.Combine(folder, name)).GetAccessControl(), Harmless))
                && Above(place).All(parent => IsSafe(parent.GetAccessControl(), HarmlessAbove));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Whoever may rename one of these may put another folder of the same name in its place.</summary>
    private static IEnumerable<DirectoryInfo> Above(DirectoryInfo folder)
    {
        for (var parent = folder.Parent; parent is not null; parent = parent.Parent)
            yield return parent;
    }

    private static bool IsSafe(FileSystemSecurity security, int harmless) =>
        // An owner may always change the rights.
        security.GetOwner(typeof(SecurityIdentifier)) is SecurityIdentifier owner && Administrators.Contains(owner)
        && security.GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().All(rule =>
            rule.AccessControlType is AccessControlType.Deny
            || rule.PropagationFlags.HasFlag(PropagationFlags.InheritOnly)
            || (rule.IdentityReference is SecurityIdentifier user && Administrators.Contains(user))
            || ((int)rule.FileSystemRights & ~harmless) == 0);
}
