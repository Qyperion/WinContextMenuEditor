using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;

using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>Links between keys, which .NET has no way to make.</summary>
internal static partial class RegistryLinks
{
    private const uint CreateLink = 0x2;
    private const uint OpenLink = 0x8;
    private const uint AllAccess = 0xF003F;
    private const uint LinkType = 6;

    public static void Create(RegistryLocation link, RegistryLocation target)
    {
        RegCreateKeyExW(Registry.CurrentUser.Handle, link.Path, 0, 0, CreateLink, AllAccess, 0, out var key, out _).Should(0);
        using (key)
        {
            var path = Encoding.Unicode.GetBytes($@"\REGISTRY\USER\{WindowsIdentity.GetCurrent().User}\{target.Path}");
            RegSetValueExW(key, "SymbolicLinkValue", 0, LinkType, path, (uint)path.Length).Should(0);
        }
    }

    public static void Delete(RegistryLocation link)
    {
        RegOpenKeyExW(Registry.CurrentUser.Handle, link.Path, OpenLink, AllAccess, out var key).Should(0);
        using (key)
            NtDeleteKey(key).Should(0);
    }

    private static void Should(this int error, int expected)
    {
        if (error != expected)
            throw new InvalidOperationException($"Windows answered {error}.");
    }

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int RegCreateKeyExW(
        SafeRegistryHandle key, string subKey, uint reserved, nint className, uint options, uint access, nint security, out SafeRegistryHandle result, out uint disposition);

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int RegOpenKeyExW(SafeRegistryHandle key, string subKey, uint options, uint access, out SafeRegistryHandle result);

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int RegSetValueExW(SafeRegistryHandle key, string name, uint reserved, uint type, byte[] data, uint length);

    [LibraryImport("ntdll.dll")]
    private static partial int NtDeleteKey(SafeRegistryHandle key);
}
