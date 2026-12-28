using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

using WinContextMenuEditor.Infrastructure.Windows.Com;

namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>An extension that writes down what it is asked.</summary>
[GeneratedComClass]
internal sealed unsafe partial class StandInExtension : IShellExtInit, IContextMenu, IObjectWithSite
{
    private const int KeyName = 3; // KeyNameInformation

    public List<string> Asked { get; } = [];

    /// <returns>What it was asked while the action ran.</returns>
    public static List<string> Of(Guid classId, Action action)
    {
        var extension = new StandInExtension();
        StandIn.For(classId, extension, action);
        return extension.Asked;
    }

    public int Initialize(nint folder, nint data, nint key)
    {
        Asked.Add($"start with folder {(folder == 0 ? "none" : PathOf(folder))}, data {(data == 0 ? "none" : "there")}, key {NameOf(key)}");
        return ComCalls.Ok;
    }

    public int QueryContextMenu(nint menu, uint index, uint firstId, uint lastId, uint flags)
    {
        Asked.Add("items");
        return 0;
    }

    public int SetSite(nint site)
    {
        Asked.Add(StandIn.SiteOf(site));
        return ComCalls.Ok;
    }

    public int GetSite(in Guid interfaceId, out nint site)
    {
        site = 0;
        return ComCalls.Failed;
    }

    private static string PathOf(nint item)
    {
        var path = stackalloc char[260];
        return SHGetPathFromIDListW(item, path) ? new string(path) : "?";
    }

    private static string NameOf(nint key)
    {
        if (key == 0)
            return "none";

        var name = stackalloc char[512];
        var isKnown = NtQueryKey(key, KeyName, name, 512 * sizeof(char), out var length) == 0;
        // Its length comes first. The user and all others have their classes in different places.
        return isKnown ? new string(name, 2, (length / sizeof(char)) - 2).Split(["_Classes\\", @"\Classes\"], StringSplitOptions.None)[^1] : "?";
    }

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SHGetPathFromIDListW(nint item, char* path);

    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int NtQueryKey(nint key, int kind, void* information, int length, out int needed);
}
