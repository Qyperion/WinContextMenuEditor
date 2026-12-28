using Microsoft.Win32.SafeHandles;

using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>This user with fewer rights, as Windows makes one for a program that is not run as an administrator.</summary>
internal static partial class LesserToken
{
    public const int LowIntegrity = 0x1000;
    public const int MediumIntegrity = 0x2000;

    private const uint AllAccess = 0xF01FF;
    private const uint WithoutAdministrators = 0x4; // LUA_TOKEN
    private const int IntegrityLevel = 25; // TokenIntegrityLevel

    public static SafeAccessTokenHandle OfThisUser(int integrity)
    {
        Check(OpenProcessToken(GetCurrentProcess(), AllAccess, out var token));
        using (token)
        {
            Check(CreateRestrictedToken(token, WithoutAdministrators, 0, 0, 0, 0, 0, 0, out var restricted));
            using (restricted)
            {
                var sid = new SecurityIdentifier($"S-1-16-{integrity}");
                var bytes = new byte[sid.BinaryLength];
                sid.GetBinaryForm(bytes, 0);
                var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
                try
                {
                    var label = new TokenLabel { Sid = pinned.AddrOfPinnedObject(), Attributes = 0x20 };
                    Check(SetTokenInformation(restricted, IntegrityLevel, ref label, Marshal.SizeOf<TokenLabel>()));
                }
                finally
                {
                    pinned.Free();
                }

                Check(DuplicateTokenEx(restricted, AllAccess, 0, impersonationLevel: 2, tokenType: 2, out var result));
                return result;
            }
        }
    }

    private static void Check(bool isDone)
    {
        if (!isDone)
            throw new Win32Exception();
    }

    [LibraryImport("kernel32.dll")]
    private static partial nint GetCurrentProcess();

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenProcessToken(nint process, uint access, out SafeAccessTokenHandle token);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateRestrictedToken(
        SafeAccessTokenHandle token, uint flags, uint disabledCount, nint disabled, uint deletedCount, nint deleted, uint restrictedCount, nint restricted,
        out SafeAccessTokenHandle result);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetTokenInformation(SafeAccessTokenHandle token, int informationClass, ref TokenLabel label, int length);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DuplicateTokenEx(
        SafeAccessTokenHandle token, uint access, nint attributes, int impersonationLevel, int tokenType, out SafeAccessTokenHandle result);

    [StructLayout(LayoutKind.Sequential)]
    private struct TokenLabel
    {
        public nint Sid;
        public uint Attributes;
    }
}
