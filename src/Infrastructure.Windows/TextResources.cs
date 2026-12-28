using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Infrastructure.Windows;

public sealed partial class TextResources : ITextResources
{
    private const int MaxLength = 1024;

    public string? Load(string reference)
    {
        var text = new char[MaxLength];
        if (SHLoadIndirectString(reference, text, text.Length, 0) != 0)
            return null;

        var end = Array.IndexOf(text, '\0');
        return end > 0 ? new string(text, 0, end) : null;
    }

    [LibraryImport("shlwapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHLoadIndirectString(string source, [Out] char[] text, int length, nint reserved);
}
