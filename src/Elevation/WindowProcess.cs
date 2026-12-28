using Microsoft.Win32.SafeHandles;

using System.Runtime.InteropServices;
using System.Security.Principal;

using WinContextMenuEditor.Infrastructure.Windows.Elevation;

namespace WinContextMenuEditor.Elevation;

/// <summary>The process that started the helper. While it is held open, Windows gives its id to no other process.</summary>
internal sealed partial class WindowProcess : IDisposable
{
    private const uint QueryLimitedInformation = 0x1000;
    private const uint TokenQuery = 0x8;

    private readonly SafeProcessHandle _handle;

    private WindowProcess(SafeProcessHandle handle, int id, string file, SecurityIdentifier user) =>
        (_handle, Id, File, User) = (handle, id, file, user);

    public int Id { get; }

    public string File { get; }

    /// <summary>Not always the user of this process: somebody else's account may have given the administrator rights.</summary>
    public SecurityIdentifier User { get; }

    /// <summary>True for the window that lies beside this helper.</summary>
    /// <remarks>Both names come from Windows: the path a program was started by may lead through links.</remarks>
    public bool IsOfThisApp
    {
        get
        {
            using var self = Open(Environment.ProcessId);
            return Path.GetDirectoryName(self?.File) is { } folder
                && string.Equals(File, Path.Combine(folder, HelperProtocol.WindowFile), StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <returns>Null when there is no such process, or nothing can be learned of it.</returns>
    public static WindowProcess? Open(int id)
    {
        var handle = OpenProcess(QueryLimitedInformation, inheritsHandle: false, id);
        if (!handle.IsInvalid && FileOf(handle) is { } file && UserOf(handle) is { } user)
            return new WindowProcess(handle, id, file, user);

        handle.Dispose();
        return null;
    }

    public void Dispose() => _handle.Dispose();

    private static string? FileOf(SafeProcessHandle process)
    {
        var name = new char[32768];
        var length = (uint)name.Length;
        return QueryFullProcessImageNameW(process, 0, name, ref length) ? new string(name, 0, (int)length) : null;
    }

    private static SecurityIdentifier? UserOf(SafeProcessHandle process)
    {
        if (!OpenProcessToken(process, TokenQuery, out var token))
            return null;

        using (token)
        using (var identity = new WindowsIdentity(token.DangerousGetHandle()))
            return identity.User;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inheritsHandle, int id);

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryFullProcessImageNameW(SafeProcessHandle process, uint flags, [Out] char[] name, ref uint length);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenProcessToken(SafeProcessHandle process, uint access, out SafeAccessTokenHandle token);
}
