using System.Runtime.InteropServices;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>Tells whether this computer belongs to a company. One where somebody has only added an account of their work does not.</summary>
public static partial class WorkComputer
{
    private const int InDomain = 3;
    private const int DeviceIsJoined = 1;

    private static readonly Lazy<bool> IsOne = new(() => IsInDomain() || IsInCloudDomain());

    /// <summary>It is asked for once: to join or to leave takes a restart. Not for the thread of a window, since a service answers.</summary>
    public static bool IsThis => IsOne.Value;

    private static bool IsInDomain()
    {
        if (NetGetJoinInformation(server: null, out var name, out var status) != 0)
            return false;

        _ = NetApiBufferFree(name);
        return status == InDomain;
    }

    private static bool IsInCloudDomain()
    {
        // Without any it succeeds and gives nothing.
        if (NetGetAadJoinInformation(tenant: null, out var info) != 0 || info == 0)
            return false;

        var kind = Marshal.ReadInt32(info);
        NetFreeAadJoinInformation(info);
        return kind == DeviceIsJoined;
    }

    [LibraryImport("netapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int NetGetJoinInformation(string? server, out nint name, out int status);

    [LibraryImport("netapi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int NetApiBufferFree(nint buffer);

    [LibraryImport("netapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int NetGetAadJoinInformation(string? tenant, out nint info);

    [LibraryImport("netapi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial void NetFreeAadJoinInformation(nint info);
}
