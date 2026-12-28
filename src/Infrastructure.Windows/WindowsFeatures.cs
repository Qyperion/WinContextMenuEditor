using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Infrastructure.Windows;

public sealed partial class WindowsFeatures : IWindowsFeatures
{
    /// <summary>What Windows goes by now, and not what it was started with.</summary>
    private const int Now = 1;

    private const int Letters = 4;
    private const int LongestLetters = 8;

    // The two bits of the state lie above the four that tell who has set it.
    private const int StateShift = 4;
    private const uint StateBits = 3;
    private const uint On = 2;

    public bool IsOn(int feature)
    {
        ulong stamp = 0;
        return RtlQueryFeatureConfiguration((uint)feature, Now, ref stamp, out var configuration) == 0 && ((configuration.Flags >> StateShift) & StateBits) == On;
    }

    public string? LettersOfRegion(int number)
    {
        var letters = new char[LongestLetters];
        return GetGeoInfoW(number, Letters, letters, letters.Length, language: 0) > 0 && Array.IndexOf(letters, '\0') is > 0 and var end ? new string(letters, 0, end) : null;
    }

    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RtlQueryFeatureConfiguration(uint feature, int store, ref ulong stamp, out Configuration configuration);

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetGeoInfoW(int region, int kind, [Out] char[] text, int length, ushort language);

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct Configuration
    {
        public readonly uint Feature;
        public readonly uint Flags;
        public readonly uint Payload;
    }
}
