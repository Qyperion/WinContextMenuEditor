using Microsoft.Win32.SafeHandles;

using System.Runtime.InteropServices;
using System.Security;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>Reads the signature in a file or, where it has none, that of a catalog which lists the file: Windows signs most of its own files
/// that way, and an app of the Store comes with a catalog of its own.</summary>
public sealed unsafe partial class Signatures : ISignatures
{
    private const string CatalogOfPackage = @"AppxMetadata\CodeIntegrity.cat";

    private const int LongestName = 256;
    private const int LongestSigner = 100;
    private const int LongestPath = 260;

    private const uint OfFile = 1; // WTD_CHOICE_FILE
    private const uint OfCatalog = 2; // WTD_CHOICE_CATALOG
    private const uint WithoutWindows = 2; // WTD_UI_NONE
    private const uint Verify = 1; // WTD_STATEACTION_VERIFY
    private const uint Close = 2; // WTD_STATEACTION_CLOSE
    private const uint WithoutNetwork = 0x10 | 0x1000; // WTD_REVOCATION_CHECK_NONE, WTD_CACHE_ONLY_URL_RETRIEVAL
    private const uint NameToShow = 4; // CERT_NAME_SIMPLE_DISPLAY_TYPE

    private const int Trusted = 0;
    private const int NoSignature = unchecked((int)0x800B0100); // TRUST_E_NOSIGNATURE
    private const int UnknownForm = unchecked((int)0x800B0003); // TRUST_E_SUBJECT_FORM_UNKNOWN
    private const int UnknownProvider = unchecked((int)0x800B0001); // TRUST_E_PROVIDER_UNKNOWN
    private const int WrongDigest = unchecked((int)0x80096010); // TRUST_E_BAD_DIGEST
    private const int Distrusted = unchecked((int)0x800B0111); // TRUST_E_EXPLICIT_DISTRUST
    private const int Revoked = unchecked((int)0x800B010C); // CERT_E_REVOKED

    private static readonly Guid Authenticode = new("00AAC56B-CD44-11D0-8CC2-00C04FC295EE"); // WINTRUST_ACTION_GENERIC_VERIFY_V2

    // The newer first: hardly any catalog has only the older.
    private static readonly string[] Hashes = ["SHA256", "SHA1"];

    public FileSignature? Of(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (IsElsewhere(path))
            return null;

        try
        {
            using var file = File.OpenHandle(path, share: FileShare.ReadWrite | FileShare.Delete);
            var own = InFile(path, file);
            if (own is { State: SignatureState.Valid })
                return own;

            // Windows also lists files of others, whose own signatures it does not know.
            var listed = InCatalog(path, file);
            return listed is { State: SignatureState.Valid } ? listed : own ?? listed ?? new FileSignature(SignatureState.None, Signer: null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }
    }

    /// <param name="hasSigner">True when a certificate was found in the signature.</param>
    /// <returns>Null when there is no signature.</returns>
    internal static SignatureState? StateOf(int result, int lastError, bool hasSigner) => result switch
    {
        Trusted => SignatureState.Valid,
        // Windows gives the same answer for a signature it cannot read, and the reason beside it.
        NoSignature when !hasSigner && lastError is not (0 or NoSignature or UnknownForm or UnknownProvider) => SignatureState.Invalid,
        NoSignature or UnknownForm or UnknownProvider => null,
        WrongDigest or Distrusted or Revoked => SignatureState.Invalid,
        _ => hasSigner ? SignatureState.Unconfirmed : SignatureState.Invalid,
    };

    /// <summary>True for a file on another computer: Windows would sign in there to read it.</summary>
    private static bool IsElsewhere(string path) =>
        !Path.IsPathFullyQualified(path) || path[0] is '\\' or '/' || new DriveInfo(path[..1]).DriveType is DriveType.Network;

    private static FileSignature? InFile(string path, SafeFileHandle file)
    {
        fixed (char* name = path)
        {
            var subject = new FileSubject { Size = sizeof(FileSubject), Path = name, File = file.DangerousGetHandle() };
            return Ask(OfFile, &subject);
        }
    }

    private static FileSignature? InCatalog(string path, SafeFileHandle file)
    {
        var ofPackage = CatalogBeside(path);
        foreach (var algorithm in Hashes)
        {
            if (!CryptCATAdminAcquireContext2(out var catalogs, 0, algorithm, 0, 0))
                continue;

            try
            {
                if (HashOf(catalogs, file) is { } hash && ((ofPackage is null ? null : InCatalog(ofPackage, catalogs, path, file, hash)) ?? InCatalogsOfWindows(catalogs, path, file, hash)) is { } found)
                    return found;
            }
            finally
            {
                CryptCATAdminReleaseContext(catalogs, 0);
            }
        }

        return null;
    }

    private static FileSignature? InCatalogsOfWindows(nint catalogs, string path, SafeFileHandle file, byte[] hash)
    {
        var catalog = CryptCATAdminEnumCatalogFromHash(catalogs, hash, hash.Length, 0, 0);
        if (catalog == 0)
            return null;

        try
        {
            var info = new CatalogFile { Size = sizeof(CatalogFile) };
            return CryptCATCatalogInfoFromContext(catalog, &info, 0) ? InCatalog(new string(info.Path), catalogs, path, file, hash) : null;
        }
        finally
        {
            CryptCATAdminReleaseCatalogContext(catalogs, catalog, 0);
        }
    }

    private static FileSignature? InCatalog(string catalog, nint catalogs, string path, SafeFileHandle file, byte[] hash)
    {
        fixed (char* catalogName = catalog, name = path, tag = Convert.ToHexString(hash))
        fixed (byte* bytes = hash)
        {
            var subject = new CatalogSubject
            {
                Size = sizeof(CatalogSubject),
                CatalogPath = catalogName,
                MemberTag = tag,
                Path = name,
                File = file.DangerousGetHandle(),
                Hash = bytes,
                HashLength = hash.Length,
                Catalogs = catalogs,
            };
            return Ask(OfCatalog, &subject);
        }
    }

    /// <returns>The catalog of the package the file is in; null when it is in none.</returns>
    private static string? CatalogBeside(string path)
    {
        for (var folder = Path.GetDirectoryName(path); folder is not null; folder = Path.GetDirectoryName(folder))
        {
            if (Path.Combine(folder, CatalogOfPackage) is var catalog && File.Exists(catalog))
                return catalog;
        }

        return null;
    }

    private static byte[]? HashOf(nint catalogs, SafeFileHandle file)
    {
        var size = 0;
        if (!CryptCATAdminCalcHashFromFileHandle2(catalogs, file, ref size, null, 0) && size == 0)
            return null;

        var hash = new byte[size];
        return CryptCATAdminCalcHashFromFileHandle2(catalogs, file, ref size, hash, 0) ? hash : null;
    }

    private static FileSignature? Ask(uint kind, void* subject)
    {
        var request = new TrustRequest
        {
            Size = sizeof(TrustRequest),
            Windows = WithoutWindows,
            Kind = kind,
            Subject = subject,
            Action = Verify,
            Flags = WithoutNetwork,
        };
        var result = WinVerifyTrust(-1, Authenticode, &request);
        var lastError = Marshal.GetLastPInvokeError();
        try
        {
            var signer = SignerIn(request.State);
            return StateOf(result, lastError, signer is not null) is { } state ? new FileSignature(state, signer) : null;
        }
        finally
        {
            request.Action = Close;
            _ = WinVerifyTrust(-1, Authenticode, &request);
        }
    }

    private static string? SignerIn(nint state)
    {
        if (state == 0 || WTHelperProvDataFromStateData(state) is not (not 0 and var data)
            || WTHelperGetProvSignerFromChain(data, 0, isCounterSigner: false, 0) is not (not 0 and var signer) || WTHelperGetProvCertFromChain(signer, 0) is not (not null and var certificate))
        {
            return null;
        }

        // Anyone can write anything into a certificate of their own, also what hides or turns around the text beside it.
        var name = stackalloc char[LongestName];
        return CertGetNameStringW(certificate->Context, NameToShow, 0, 0, name, LongestName) > 1 ? ReadableText.Of(new string(name), LongestSigner) : null;
    }

    [LibraryImport("wintrust.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int WinVerifyTrust(nint window, in Guid action, TrustRequest* request);

    [LibraryImport("wintrust.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint WTHelperProvDataFromStateData(nint state);

    [LibraryImport("wintrust.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint WTHelperGetProvSignerFromChain(nint data, uint index, [MarshalAs(UnmanagedType.Bool)] bool isCounterSigner, uint counterSigner);

    [LibraryImport("wintrust.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial ProviderCertificate* WTHelperGetProvCertFromChain(nint signer, uint index);

    [LibraryImport("crypt32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int CertGetNameStringW(nint certificate, uint kind, uint flags, nint parameter, char* name, int length);

    [LibraryImport("wintrust.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CryptCATAdminAcquireContext2(out nint catalogs, nint subsystem, string algorithm, nint policy, uint flags);

    [LibraryImport("wintrust.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CryptCATAdminReleaseContext(nint catalogs, uint flags);

    [LibraryImport("wintrust.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CryptCATAdminCalcHashFromFileHandle2(nint catalogs, SafeFileHandle file, ref int size, [Out] byte[]? hash, uint flags);

    [LibraryImport("wintrust.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint CryptCATAdminEnumCatalogFromHash(nint catalogs, byte[] hash, int size, uint flags, nint previous);

    [LibraryImport("wintrust.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CryptCATCatalogInfoFromContext(nint catalog, CatalogFile* info, uint flags);

    [LibraryImport("wintrust.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CryptCATAdminReleaseCatalogContext(nint catalogs, nint catalog, uint flags);

    /// <summary>WINTRUST_DATA</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct TrustRequest
    {
        public int Size;
        public nint PolicyData;
        public nint FormData;
        public uint Windows;
        public uint Revocation; // WTD_REVOKE_NONE
        public uint Kind;
        public void* Subject;
        public uint Action;
        public nint State;
        public nint Reference;
        public uint Flags;
        public uint Context;
        public nint Settings;
    }

    /// <summary>WINTRUST_FILE_INFO</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct FileSubject
    {
        public int Size;
        public char* Path;
        public nint File;
        public nint KnownForm;
    }

    /// <summary>WINTRUST_CATALOG_INFO</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct CatalogSubject
    {
        public int Size;
        public uint CatalogVersion;
        public char* CatalogPath;
        public char* MemberTag;
        public char* Path;
        public nint File;
        public byte* Hash;
        public int HashLength;
        public nint CatalogContext;
        public nint Catalogs;
    }

    /// <summary>CATALOG_INFO</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct CatalogFile
    {
        public int Size;
        public fixed char Path[LongestPath];
    }

    /// <summary>CRYPT_PROVIDER_CERT, as much of it as is needed here.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ProviderCertificate
    {
        public int Size;
        public nint Context;
    }
}
