using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Looks;

namespace WinContextMenuEditor.Infrastructure.Windows.Looks;

/// <summary>A menu that is filled and read, but never shown.</summary>
internal sealed unsafe partial class LookedMenu : IDisposable
{
    private const int LongestText = 512;
    private const int Deepest = 4;
    private const int MostLines = 200;

    private readonly nint _menu = CreatePopupMenu();

    public nint Handle => _menu;

    public void Dispose() => DestroyMenu(_menu);

    /// <param name="open">Called with each submenu and its place before it is read: many are filled only when they open.</param>
    public IReadOnlyList<LookedLine> Read(Action<nint, uint> open) => LinesOf(_menu, open, depth: 1);

    public static int CountOf(nint menu) => GetMenuItemCount(menu);

    /// <summary>True while a single item without a text, or one that says to wait, holds the place of those to come.</summary>
    public static bool IsWaiting(nint menu)
    {
        var info = new MenuItemInfo { Size = sizeof(MenuItemInfo), Mask = MenuItemInfo.Wanted };
        return GetMenuItemCount(menu) == 1 && GetMenuItemInfoW(menu, 0, byPosition: true, ref info) && info.Submenu == 0 && (info.Type & MenuItemInfo.Drawn) == 0
            && (info.TextLength == 0 || (info.State & MenuItemInfo.Gray) != 0);
    }

    private static List<LookedLine> LinesOf(nint menu, Action<nint, uint> open, int depth)
    {
        List<LookedLine> lines = [];
        var text = stackalloc char[LongestText];
        for (var index = 0u; index < Math.Min(GetMenuItemCount(menu), MostLines); index++)
        {
            var info = new MenuItemInfo { Size = sizeof(MenuItemInfo), Mask = MenuItemInfo.Wanted, Text = text, TextLength = LongestText };
            if (!GetMenuItemInfoW(menu, index, byPosition: true, ref info))
                continue;

            if (info.Submenu != 0 && depth < Deepest)
                open(info.Submenu, index);
            lines.Add(new LookedLine(
                info.TextLength > 0 ? Shown(new string(text, 0, (int)info.TextLength)) : "",
                IsSeparator: (info.Type & MenuItemInfo.Separator) != 0,
                IsGray: (info.State & MenuItemInfo.Gray) != 0,
                MenuBitmaps.Read(info.Image),
                info.Submenu != 0 && depth < Deepest ? LinesOf(info.Submenu, open, depth + 1) : []));
        }

        return lines;
    }

    /// <summary>What comes after a tab is the shortcut on the keyboard.</summary>
    public static string Shown(string text) => MenuText.Shown(text.Split('\t')[0]);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint CreatePopupMenu();

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyMenu(nint menu);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetMenuItemCount(nint menu);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMenuItemInfoW(nint menu, uint index, [MarshalAs(UnmanagedType.Bool)] bool byPosition, ref MenuItemInfo info);

    /// <summary>MENUITEMINFOW</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct MenuItemInfo
    {
        public const uint Wanted = 0x1 | 0x4 | 0x40 | 0x80 | 0x100; // MIIM_STATE, MIIM_SUBMENU, MIIM_STRING, MIIM_BITMAP, MIIM_FTYPE
        public const uint Drawn = 0x100; // MFT_OWNERDRAW
        public const uint Separator = 0x800; // MFT_SEPARATOR
        public const uint Gray = 0x3; // MFS_GRAYED

        public int Size;
        public uint Mask;
        public uint Type;
        public uint State;
        public uint Id;
        public nint Submenu;
        public nint CheckedImage;
        public nint UncheckedImage;
        public nint Data;
        public char* Text;
        public uint TextLength;
        public nint Image;
    }
}
