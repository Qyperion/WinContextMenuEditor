using Microsoft.Win32.SafeHandles;

using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>Writes to the registry of this computer.</summary>
/// <remarks>It goes past <see cref="Microsoft.Win32.RegistryKey"/> for three things: the bytes of a value stay as they are given,
/// a key can be opened the way a program that restores a backup does, and a link to another key is noticed.</remarks>
public sealed unsafe partial class WindowsRegistryEditor : IRegistryEditor
{
    private const uint BackupRestore = 0x4; // REG_OPTION_BACKUP_RESTORE

    private const uint SetValueAccess = 0x0002;
    private const uint CreateSubKeyAccess = 0x0004;
    private const uint DeleteAccess = 0x00010000;
    private const uint WriteRightsAccess = 0x00040000;
    private const uint WriteOwnerAccess = 0x00080000;
    private const uint View64 = 0x0100;

    private const uint OwnerInformation = 0x1;
    private const uint GroupInformation = 0x2;
    private const uint AccessListInformation = 0x4;

    private const uint CreatedNewKey = 1;
    private const int KeyNameInformation = 3;

    /// <summary>What a new key gets until its own rights are set.</summary>
    private const string AdministratorsOnly = "O:BAG:BAD:P(A;;KA;;;BA)(A;;KA;;;SY)";

    private static readonly string UserSid = WindowsIdentity.GetCurrent().User!.Value; // null only for an anonymous user

    private readonly WindowsRegistry _registry = new();
    private readonly bool _isPastRights;

    private WindowsRegistryEditor(bool isPastRights) => _isPastRights = isPastRights;

    /// <summary>Writes what this user may write.</summary>
    public static WindowsRegistryEditor WithinRights { get; } = new(isPastRights: false);

    /// <summary>Writes to any key, whoever it belongs to, for an administrator. Most commands of Windows belong to its installer,
    /// and administrators may only read them. Their owner and rights are never changed for that, so nothing can leave them open.</summary>
    /// <returns>Null when this process has no right to restore backups.</returns>
    public static WindowsRegistryEditor? PastRights() =>
        Privileges.Enable("SeBackupPrivilege") && Privileges.Enable("SeRestorePrivilege") ? new(isPastRights: true) : null;

    public RegistryKeyContent? Read(RegistryLocation location) => _registry.Read(location);

    public string? ReadRights(RegistryLocation location) => _registry.ReadRights(location);

    public DateTimeOffset? WrittenAt(RegistryLocation location) => _registry.WrittenAt(location);

    public void SetValue(RegistryLocation key, string name, RegistryValue value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);

        using var handle = Open(key, SetValueAccess);
        fixed (char* text = name)
        fixed (byte* bytes = value.Bytes)
        {
            // RegSetValueEx would add an end mark to a text that has none.
            var stored = new NativeText { Length = checked((ushort)(name.Length * sizeof(char))), Capacity = checked((ushort)(name.Length * sizeof(char))), Text = text };
            ThrowOnStatus(NtSetValueKey(handle, &stored, 0, (uint)value.Type, bytes, (uint)value.Bytes.Length));
        }
    }

    public void DeleteValue(RegistryLocation key, string name)
    {
        using var handle = Open(key, SetValueAccess);
        ThrowOnError(RegDeleteValueW(handle, name));
    }

    public void CreateKey(RegistryLocation key, string? rights)
    {
        ArgumentNullException.ThrowIfNull(key);

        using var parent = Open(key.Parent ?? throw new ArgumentException("A hive cannot be created.", nameof(key)), CreateSubKeyAccess);
        using var created = Create(parent, key, _isPastRights && rights is not null ? BytesOf(AdministratorsOnly) : null);
        try
        {
            // A link to a key that does not exist looks like no key at all, until something is created through it.
            ThrowOnLink(created, key);
            if (rights is not null)
                SetRights(parent, key, rights);
        }
        catch
        {
            _ = NtDeleteKey(created);
            throw;
        }
    }

    public void SetRights(RegistryLocation key, string rights)
    {
        ArgumentNullException.ThrowIfNull(rights);

        using var handle = Open(key, WriteRightsAccess);
        ThrowOnError(RegSetKeySecurity(handle, AccessListInformation, BytesOf(rights)));
    }

    public void DeleteKey(RegistryLocation key)
    {
        using var handle = Open(key, DeleteAccess);
        ThrowOnStatus(NtDeleteKey(handle));
    }

    private SafeRegistryHandle Open(RegistryLocation location, uint access)
    {
        ArgumentNullException.ThrowIfNull(location);

        var hive = unchecked((nint)(int)(location.Hive is Hive.CurrentUser ? 0x80000001 : 0x80000002));
        ThrowOnError(RegOpenKeyExW(hive, location.Path, _isPastRights ? BackupRestore : 0, access | View64, out var key));
        try
        {
            ThrowOnLink(key, location);
            return key;
        }
        catch
        {
            key.Dispose();
            throw;
        }
    }

    /// <summary>A link in the path would take the write to a key that nobody named, and past the list of keys that may be written
    /// to.</summary>
    private static void ThrowOnLink(SafeRegistryHandle key, RegistryLocation location)
    {
        if (!string.Equals(NameOf(key), NativeNameOf(location), StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException($"{location} leads to another key.");
    }

    private SafeRegistryHandle Create(SafeRegistryHandle parent, RegistryLocation key, byte[]? rights)
    {
        fixed (byte* descriptor = rights)
        {
            var security = new SecurityAttributes { Size = sizeof(SecurityAttributes), Descriptor = descriptor };
            ThrowOnError(RegCreateKeyExW(
                parent, key.Name, 0, 0, _isPastRights ? BackupRestore : 0, DeleteAccess | View64, descriptor is null ? null : &security, out var created, out var disposition));
            if (disposition == CreatedNewKey)
                return created;

            created.Dispose();
            throw new ChangeConflictException(key.ToString());
        }
    }

    private void SetRights(SafeRegistryHandle parent, RegistryLocation key, string rights)
    {
        if (ReadRights(key) == rights)
            return;

        // Without administrator rights nobody can make a key belong to someone else.
        var (access, parts) = _isPastRights
            ? (WriteRightsAccess | WriteOwnerAccess, OwnerInformation | GroupInformation | AccessListInformation)
            : (WriteRightsAccess, AccessListInformation);
        ThrowOnError(RegOpenKeyExW(parent.DangerousGetHandle(), key.Name, 0, access | View64, out var handle));
        using (handle)
            ThrowOnError(RegSetKeySecurity(handle, parts, BytesOf(rights)));
    }

    private static byte[] BytesOf(string rights)
    {
        var descriptor = new RawSecurityDescriptor(rights);

        // Without it Windows drops the mark that the list was inherited.
        descriptor.SetFlags(descriptor.ControlFlags | ControlFlags.DiscretionaryAclAutoInheritRequired);
        var bytes = new byte[descriptor.BinaryLength];
        descriptor.GetBinaryForm(bytes, 0);
        return bytes;
    }

    private static string NameOf(SafeRegistryHandle key)
    {
        const int tooShort = unchecked((int)0x80000005), tooSmall = unchecked((int)0xC0000023);

        var buffer = new byte[1024];
        var status = NtQueryKey(key, KeyNameInformation, buffer, buffer.Length, out var length);
        if (status is tooShort or tooSmall)
        {
            buffer = new byte[length];
            status = NtQueryKey(key, KeyNameInformation, buffer, buffer.Length, out _);
        }

        ThrowOnStatus(status);
        return Encoding.Unicode.GetString(buffer, sizeof(int), BitConverter.ToInt32(buffer));
    }

    /// <summary>The classes of a user are a hive of their own, which Windows shows inside the other one.</summary>
    private static string NativeNameOf(RegistryLocation location)
    {
        if (location.Hive is Hive.LocalMachine)
            return $@"\REGISTRY\MACHINE\{location.Path}";

        var isInClasses = $@"{location.Path}\".StartsWith($@"{RegistryLocation.Classes}\", StringComparison.OrdinalIgnoreCase);
        return isInClasses ? $@"\REGISTRY\USER\{UserSid}_Classes{location.Path[RegistryLocation.Classes.Length..]}" : $@"\REGISTRY\USER\{UserSid}\{location.Path}";
    }

    private static void ThrowOnStatus(int status)
    {
        if (status < 0)
            ThrowOnError(RtlNtStatusToDosError(status));
    }

    private static void ThrowOnError(int error)
    {
        const int success = 0, accessDenied = 5;

        if (error == accessDenied)
            throw new UnauthorizedAccessException(new Win32Exception(error).Message);
        if (error != success)
            throw new IOException(new Win32Exception(error).Message);
    }

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RegOpenKeyExW(nint key, string subKey, uint options, uint access, out SafeRegistryHandle result);

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RegCreateKeyExW(
        SafeRegistryHandle key, string subKey, uint reserved, nint className, uint options, uint access, SecurityAttributes* security,
        out SafeRegistryHandle result, out uint disposition);

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RegDeleteValueW(SafeRegistryHandle key, string name);

    [LibraryImport("advapi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RegSetKeySecurity(SafeRegistryHandle key, uint information, byte[] descriptor);

    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int NtSetValueKey(SafeRegistryHandle key, NativeText* name, uint titleIndex, uint type, byte* data, uint dataLength);

    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int NtDeleteKey(SafeRegistryHandle key);

    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int NtQueryKey(SafeRegistryHandle key, int informationClass, [Out] byte[] information, int length, out int resultLength);

    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RtlNtStatusToDosError(int status);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeText
    {
        public ushort Length;
        public ushort Capacity;
        public char* Text;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SecurityAttributes
    {
        public int Size;
        public byte* Descriptor;
        public int InheritsHandle;
    }
}
