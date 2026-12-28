using System.Security.AccessControl;
using System.Security.Principal;

using WinContextMenuEditor.Infrastructure.Windows.Elevation;

namespace WinContextMenuEditor.Elevation;

/// <summary>Tells whether the rights of a key leave it to administrators. The rights of a deleted key come back with it, by way
/// of a process that could have changed them.</summary>
internal static class KeyRights
{
    private const int Read = (int)RegistryRights.ReadKey | unchecked((int)0x80000000); // KEY_READ | GENERIC_READ

    private static readonly SecurityIdentifier CreatorOwner = new(WellKnownSidType.CreatorOwnerSid, domainSid: null);

    private static IReadOnlyList<SecurityIdentifier> Trusted => FolderRights.Administrators;

    public static bool KeepOthersOut(string? rights)
    {
        if (rights is null)
            return false;

        RawSecurityDescriptor descriptor;
        try
        {
            descriptor = new RawSecurityDescriptor(rights);
        }
        catch (Exception exception) when (exception is ArgumentException or OverflowException or NotSupportedException)
        {
            return false;
        }

        // An owner may always change the rights, and a key without a list is open to everyone.
        return descriptor.Owner is { } owner && Trusted.Contains(owner) && descriptor.DiscretionaryAcl is { } list && list.Cast<GenericAce>().All(IsHarmless);
    }

    private static bool IsHarmless(GenericAce ace) => ace is CommonAce { AceType: AceType.AccessAllowed or AceType.AccessDenied } entry && (
        entry.AceType is AceType.AccessDenied
        || Trusted.Contains(entry.SecurityIdentifier)
        || (entry.AccessMask & ~Read) == 0
        // It stands for whoever makes a key in this one, which takes the rights to do so.
        || (entry.SecurityIdentifier == CreatorOwner && entry.AceFlags.HasFlag(AceFlags.InheritOnly)));
}
