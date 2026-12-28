using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

using WinContextMenuEditor.Infrastructure.Windows.Com;

namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>An extension that is fast and has nothing in any of its submenus but a gray "(none)", which looks as if more were to come.</summary>
[GeneratedComClass]
internal sealed partial class ManySubmenus : IShellExtInit, IContextMenu
{
    public const int Count = 7;

    private const uint Gray = 0x1; // MF_GRAYED
    private const uint OpensSubmenu = 0x10; // MF_POPUP

    public int Initialize(nint folder, nint data, nint key) => ComCalls.Ok;

    public int QueryContextMenu(nint menu, uint index, uint firstId, uint lastId, uint flags)
    {
        for (var number = 0; number < Count; number++)
        {
            var submenu = CreatePopupMenu();
            AppendMenuW(submenu, Gray, (nint)firstId, "(none)");
            AppendMenuW(menu, OpensSubmenu, submenu, $"{number}");
        }

        return 1;
    }

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint CreatePopupMenu();

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AppendMenuW(nint menu, uint flags, nint id, string text);
}
