using System.Runtime.InteropServices;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>Names that Windows makes of what the manifest of a package says.</summary>
internal static partial class PackageNames
{
    private const int LongestFamily = 64; // PACKAGE_FAMILY_NAME_MAX_LENGTH

    /// <returns>Null when no package can have such a name or publisher.</returns>
    public static unsafe string? FamilyOf(string name, string publisher)
    {
        fixed (char* nameText = name, publisherText = publisher)
        {
            var package = new PackageId { Name = nameText, Publisher = publisherText };
            var length = LongestFamily + 1;
            var family = stackalloc char[length];
            return PackageFamilyNameFromId(package, ref length, family) == 0 ? new string(family) : null;
        }
    }

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static unsafe partial int PackageFamilyNameFromId(in PackageId package, ref int length, char* family);

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private unsafe struct PackageId
    {
        public uint Reserved;
        public uint Architecture;
        public ulong Version;
        public char* Name;
        public char* Publisher;
        public char* Resource;
        public char* PublisherId;
    }
}
