using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Infrastructure.Windows;

public sealed unsafe partial class FileTypes : IFileTypes
{
    private const int LongestName = 1024;
    private const int ProgramClass = 20; // ASSOCSTR_PROGID

    // The kind is a part of Windows, or one that Windows opens itself. Seen on Windows 11 24H2: the menu of a type that only registers
    // a kind (.webp, "image") has nothing of what the kind has.
    private const uint HardCodedOrNative = 0x2 | 0x4; // PERCEIVEDFLAG_HARDCODED | PERCEIVEDFLAG_NATIVELYSUPPORTED

    // Where Windows knows no program, or cannot decide between several, it names this class.
    private const string NoProgram = "Unknown";

    public string? ClassOf(string extension)
    {
        var name = stackalloc char[LongestName];
        var length = (uint)LongestName;
        return AssocQueryStringW(0, ProgramClass, extension, extra: 0, name, ref length) == 0 && new string(name) is { Length: > 0 } found && found != NoProgram ? found : null;
    }

    public string? KindOf(string extension)
    {
        char* name = null;
        try
        {
            return AssocGetPerceivedType(extension, out _, out var flags, &name) == 0 && (flags & HardCodedOrNative) != 0 && name is not null ? new string(name) : null;
        }
        finally
        {
            Marshal.FreeCoTaskMem((nint)name);
        }
    }

    [LibraryImport("shlwapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int AssocQueryStringW(uint flags, int part, string extension, nint extra, char* text, ref uint length);

    [LibraryImport("shlwapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int AssocGetPerceivedType(string extension, out int type, out uint flags, char** name);
}
