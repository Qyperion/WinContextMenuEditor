using System.Runtime.InteropServices;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>The special rights of an administrator's process, all of them off until they are asked for.</summary>
public static partial class Privileges
{
    private const uint AdjustAndQuery = 0x28; // TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY
    private const uint Enabled = 0x2;

    /// <summary>True for a process that was given the rights of an administrator, unlike the others of the same user. Where Windows never asks,
    /// all of them are alike.</summary>
    public static unsafe bool AreRaised
    {
        get
        {
            const int elevationType = 18, full = 2; // TokenElevationType, TokenElevationTypeFull

            if (!OpenProcessToken(GetCurrentProcess(), AdjustAndQuery, out var token))
                return false;

            try
            {
                int type;
                return GetTokenInformation(token, elevationType, &type, sizeof(int), out _) && type == full;
            }
            finally
            {
                CloseHandle(token);
            }
        }
    }

    /// <returns>False when this process does not have the privilege at all.</returns>
    internal static bool Enable(string name)
    {
        if (!LookupPrivilegeValueW(systemName: null, name, out var id) || !OpenProcessToken(GetCurrentProcess(), AdjustAndQuery, out var token))
            return false;

        try
        {
            // Success also means "not all were enabled"; only the error code tells.
            var wanted = new TokenPrivilege { Count = 1, Id = id, Attributes = Enabled };
            return AdjustTokenPrivileges(token, disableAll: false, ref wanted, 0, 0, 0) && Marshal.GetLastPInvokeError() == 0;
        }
        finally
        {
            CloseHandle(token);
        }
    }

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool LookupPrivilegeValueW(string? systemName, string name, out long id);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenProcessToken(nint process, uint access, out nint token);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AdjustTokenPrivileges(
        nint token, [MarshalAs(UnmanagedType.Bool)] bool disableAll, ref TokenPrivilege wanted, int length, nint previous, nint previousLength);

    [LibraryImport("advapi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool GetTokenInformation(nint token, int kind, void* information, int length, out int needed);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetCurrentProcess();

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct TokenPrivilege
    {
        public int Count;
        public long Id;
        public uint Attributes;
    }
}
