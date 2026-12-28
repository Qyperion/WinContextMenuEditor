using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.AccessControl;
using System.Text;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Infrastructure.Windows;

public sealed partial class WindowsRegistry : IRegistry
{
    private const int Success = 0;
    private const int MoreData = unchecked((int)0x80000005);
    private const int TooSmall = unchecked((int)0xC0000023);
    private const int NoMoreItems = unchecked((int)0x8000001A);
    private const int FullInformation = 1; // KeyValueFullInformation
    private const int LongestKeyName = 255;

    private static readonly long LastFileTime = DateTime.MaxValue.ToFileTimeUtc();

    public RegistryKeyContent? Read(RegistryLocation location)
    {
        ArgumentNullException.ThrowIfNull(location);

        // A program may have written any text where Windows looks for the name of a key.
        if (location.Path.Split('\\').Any(name => name.Length > LongestKeyName))
            return null;

        // Windows ends a name at the first of these, and would open another key: for a name that begins with one even the key above.
        if (location.Path.Contains('\0', StringComparison.Ordinal))
            throw new UnauthorizedAccessException($"{location} cannot be opened by its name.");

        try
        {
            using var hive = HiveOf(location);
            using var key = hive.OpenSubKey(location.Path);
            return key is null ? null : new RegistryKeyContent(key.GetSubKeyNames(), ValuesOf(key.Handle));
        }
        catch (SecurityException exception)
        {
            throw new UnauthorizedAccessException(exception.Message, exception);
        }
        catch (IOException)
        {
            // The key was deleted after it was opened.
            return null;
        }
    }

    public string? ReadRights(RegistryLocation location)
    {
        ArgumentNullException.ThrowIfNull(location);

        const AccessControlSections sections = AccessControlSections.Owner | AccessControlSections.Group | AccessControlSections.Access;
        try
        {
            using var hive = HiveOf(location);
            using var key = hive.OpenSubKey(location.Path, RegistryKeyPermissionCheck.ReadSubTree, RegistryRights.ReadPermissions);
            return key?.GetAccessControl(sections).GetSecurityDescriptorSddlForm(sections);
        }
        catch (Exception exception) when (exception is SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    public DateTimeOffset? WrittenAt(RegistryLocation location)
    {
        ArgumentNullException.ThrowIfNull(location);

        // As above, such a name leads to no key or to another one.
        if (location.Path.Contains('\0', StringComparison.Ordinal) || location.Path.Split('\\').Any(name => name.Length > LongestKeyName))
            return null;

        try
        {
            using var hive = HiveOf(location);
            using var key = hive.OpenSubKey(location.Path);

            // Any program may give a key a time, also one that is in no calendar.
            return key is not null && RegQueryInfoKeyW(key.Handle, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, out var time) == Success && time >= 0 && time <= LastFileTime
                ? new DateTimeOffset(DateTime.FromFileTimeUtc(time))
                : null;
        }
        catch (Exception exception) when (exception is SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    /// <summary>The 64-bit view, whatever this process is: Explorer reads no other.</summary>
    private static RegistryKey HiveOf(RegistryLocation location) => RegistryKey.OpenBaseKey(
        location.Hive is Hive.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, RegistryView.Registry64);

    /// <remarks>Read past <see cref="RegistryKey"/>, which gives the meaning of a value but not its bytes, and past the functions
    /// under it, which put an end to a text that has none.</remarks>
    private static Dictionary<string, RegistryValue> ValuesOf(SafeRegistryHandle key)
    {
        const int valueType = 4, dataOffset = 8, dataLength = 12, nameLength = 16, name = 20; // KEY_VALUE_FULL_INFORMATION

        var values = new Dictionary<string, RegistryValue>(StringComparer.OrdinalIgnoreCase);
        var buffer = new byte[1024];
        for (var index = 0u; ;)
        {
            switch (NtEnumerateValueKey(key, index, FullInformation, buffer, buffer.Length, out var length))
            {
                case Success:
                    var type = (RegistryValueType)BitConverter.ToInt32(buffer, valueType);
                    values[Encoding.Unicode.GetString(buffer, name, BitConverter.ToInt32(buffer, nameLength))] =
                        // Without data the offset is none either.
                        new RegistryValue(type, BitConverter.ToInt32(buffer, dataLength) is > 0 and var size ? buffer.AsSpan(BitConverter.ToInt32(buffer, dataOffset), size).ToArray() : []);
                    index++;
                    break;
                case MoreData or TooSmall:
                    buffer = new byte[Math.Max(length, buffer.Length * 2)];
                    break;
                case NoMoreItems:
                    return values;
                case var status:
                    throw new IOException(new Win32Exception(RtlNtStatusToDosError(status)).Message);
            }
        }
    }

    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int NtEnumerateValueKey(
        SafeRegistryHandle key, uint index, int informationClass, [Out] byte[] information, int length, out int resultLength);

    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RtlNtStatusToDosError(int status);

    /// <remarks>Each of the zeros stands for something that is not asked for.</remarks>
    [LibraryImport("advapi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RegQueryInfoKeyW(
        SafeRegistryHandle key, nint className, nint classLength, nint reserved, nint subKeys, nint longestSubKey, nint longestClass, nint values, nint longestName, nint longestValue, nint rights,
        out long writtenAt);
}
