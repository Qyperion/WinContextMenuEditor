using Microsoft.Win32.SafeHandles;

using System.Runtime.InteropServices;
using System.Security.Principal;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>The user who is signed in at the desktop. For a process with administrator rights that may be somebody else: another account can have given
/// them.</summary>
public static partial class DesktopUser
{
    private const uint QueryLimitedInformation = 0x1000;
    private const uint CanBeCopied = 0x2; // TOKEN_DUPLICATE
    private const uint CanStart = 0x18B; // TOKEN_ASSIGN_PRIMARY, _DUPLICATE, _QUERY, _ADJUST_DEFAULT and _ADJUST_SESSIONID
    private const int Impersonation = 2;
    private const int Primary = 1;
    private const uint UnicodeEnvironment = 0x400;

    /// <summary>Starts a program as this user, without the rights of an administrator and with nothing of this process: no handle, and none of its
    /// variables. It may come to the front.</summary>
    /// <returns>False when nothing was started: this process has no such rights itself, there is no desktop, or the programs of the user have them
    /// too.</returns>
    public static bool Start(string program, string arguments)
    {
        if (!Environment.IsPrivilegedProcess)
            return false;

        // To look into a process of another user, and to start one.
        Privileges.Enable("SeDebugPrivilege");
        Privileges.Enable("SeIncreaseQuotaPrivilege");

        if (GetWindowThreadProcessId(GetShellWindow(), out var id) == 0)
            return false;

        using var desktop = OpenProcess(QueryLimitedInformation, inheritsHandle: false, id);
        if (desktop.IsInvalid || !OpenProcessToken(desktop, CanBeCopied, out var token))
            return false;

        using (token)
            return Start(token, program, arguments);
    }

    internal static unsafe bool Start(SafeAccessTokenHandle user, string program, string arguments)
    {
        if (!DuplicateTokenEx(user, CanStart, 0, Impersonation, Primary, out var token))
            return false;

        using (token)
        using (var identity = new WindowsIdentity(token.DangerousGetHandle()))
        {
            if (new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator) || !CreateEnvironmentBlock(out var variables, token, inheritsOwn: false))
                return false;

            var look = new StartupInfo { Size = sizeof(StartupInfo) };
            var isStarted = CreateProcessWithTokenW(
                token, 0, program, $"\"{program}\" {arguments}\0".ToCharArray(), UnicodeEnvironment, variables, Environment.SystemDirectory, look, out var started);
            DestroyEnvironmentBlock(variables);
            if (!isStarted)
                return false;

            AllowSetForegroundWindow(started.Id);
            CloseHandle(started.Thread);
            CloseHandle(started.Process);
            return true;
        }
    }

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetShellWindow();

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetWindowThreadProcessId(nint window, out int process);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(int process);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inheritsHandle, int id);

    [LibraryImport("advapi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenProcessToken(SafeProcessHandle process, uint access, out SafeAccessTokenHandle token);

    [LibraryImport("advapi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DuplicateTokenEx(SafeAccessTokenHandle token, uint access, nint attributes, int level, int kind, out SafeAccessTokenHandle copy);

    [LibraryImport("userenv.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateEnvironmentBlock(out nint variables, SafeAccessTokenHandle token, [MarshalAs(UnmanagedType.Bool)] bool inheritsOwn);

    [LibraryImport("userenv.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyEnvironmentBlock(nint variables);

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateProcessWithTokenW(
        SafeAccessTokenHandle token, uint logon, string program, [In, Out] char[] line, uint flags, nint variables, string folder, in StartupInfo look, out StartedProcess started);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);

    [StructLayout(LayoutKind.Sequential)]
    private struct StartupInfo
    {
        public int Size;
        public nint Reserved;
        public nint Desktop;
        public nint Title;
        public int X;
        public int Y;
        public int Width;
        public int Height;
        public int Columns;
        public int Rows;
        public int Fill;
        public int Flags;
        public short Show;
        public short MoreSize;
        public nint More;
        public nint Input;
        public nint Output;
        public nint Error;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StartedProcess
    {
        public nint Process;
        public nint Thread;
        public int Id;
        public int ThreadId;
    }
}
