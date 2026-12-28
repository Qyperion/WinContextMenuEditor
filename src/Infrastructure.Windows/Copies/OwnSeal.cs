using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace WinContextMenuEditor.Infrastructure.Windows.Copies;

/// <summary>Tells whether this user made something on this computer. Windows has a key for each user that no other computer has, so nobody else
/// can make such a seal, nor use one for anything it was not made for.</summary>
internal static unsafe partial class OwnSeal
{
    private const uint NeverAsk = 1; // CRYPTPROTECT_UI_FORBIDDEN

    /// <returns>Empty when Windows made none: then the copy counts as one from elsewhere.</returns>
    public static byte[] Of(byte[] hash)
    {
        fixed (byte* start = hash)
        {
            var data = new Blob { Length = (uint)hash.Length, Bytes = start };
            return CryptProtectData(&data, 0, 0, 0, 0, NeverAsk, out var made) ? Taken(made) : [];
        }
    }

    public static bool IsOf(byte[] hash, byte[] seal)
    {
        fixed (byte* start = seal)
        {
            var data = new Blob { Length = (uint)seal.Length, Bytes = start };
            return seal.Length > 0 && CryptUnprotectData(&data, 0, 0, 0, 0, NeverAsk, out var found) && CryptographicOperations.FixedTimeEquals(Taken(found), hash);
        }
    }

    private static byte[] Taken(Blob blob)
    {
        try
        {
            return new ReadOnlySpan<byte>(blob.Bytes, (int)blob.Length).ToArray();
        }
        finally
        {
            LocalFree(blob.Bytes);
        }
    }

    [LibraryImport("crypt32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CryptProtectData(Blob* data, nint description, nint entropy, nint reserved, nint prompt, uint flags, out Blob result);

    [LibraryImport("crypt32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CryptUnprotectData(Blob* data, nint description, nint entropy, nint reserved, nint prompt, uint flags, out Blob result);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint LocalFree(void* memory);

    /// <summary>DATA_BLOB</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Blob
    {
        public uint Length;
        public byte* Bytes;
    }
}
