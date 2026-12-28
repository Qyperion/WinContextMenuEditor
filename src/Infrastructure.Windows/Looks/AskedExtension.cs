using System.Diagnostics;
using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Infrastructure.Windows.Com;

namespace WinContextMenuEditor.Infrastructure.Windows.Looks;

/// <summary>Asks an extension of the classic menu for its items, the way Explorer asks it. None of them is ever chosen.</summary>
internal static partial class AskedExtension
{
    private const uint InExplorer = 0x4; // CMF_EXPLORE
    private const uint CanRename = 0x10; // CMF_CANRENAME
    private const uint NoDefault = 0x20; // CMF_NODEFAULT
    private const uint ForItem = 0x80; // CMF_ITEMMENU
    private const uint LastId = 0x7fff;
    private const uint OpensSubmenu = 0x117; // WM_INITMENUPOPUP
    private const uint Remove = 1; // PM_REMOVE

    /// <summary>For all submenus of an extension together. It has to be over well before the window gives up on the answer.</summary>
    private static readonly TimeSpan TimeToFill = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan TimeToBegin = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(0.6);
    private static readonly TimeSpan TimeBetweenLooks = TimeSpan.FromMilliseconds(10);

    /// <param name="read">Takes the time and the items while the extension is still there, and once more when its submenus are filled; null when
    /// only the time is wanted.</param>
    /// <returns>How long the menu waits for it, in milliseconds. What is in a submenu is asked for only when that is opened.</returns>
    public static double Ask(nint extension, ClickedItem clicked, Stopwatch clock, Action<double, IReadOnlyList<LookedLine>>? read)
    {
        using var menu = new LookedMenu();

        // One that has nothing for the thing says so with an error, and Windows leaves it out.
        var isInMenu = ComCalls.Ask<IShellExtInit, object>(extension, asked => asked.Initialize(clicked.Folder, clicked.Data, clicked.Key)) is null or >= ComCalls.Ok;
        if (isInMenu)
        {
            ComCalls.Ask<IObjectWithSite, object>(extension, asked => asked.SetSite(clicked.Site));
            ComCalls.Ask<IContextMenu, object>(extension, asked => asked.QueryContextMenu(menu.Handle, 0, 1, LastId, InExplorer | (clicked.Folder != 0 ? NoDefault : ForItem | CanRename)));
        }

        var time = clock.Elapsed.TotalMilliseconds;
        if (read is not null)
            Read(extension, menu, time, read);
        if (isInMenu)
            ComCalls.Ask<IObjectWithSite, object>(extension, asked => asked.SetSite(0));
        return time;
    }

    private static void Read(nint extension, LookedMenu menu, double time, Action<double, IReadOnlyList<LookedLine>> read)
    {
        // The menu is there by now. What its submenus need comes later, or never.
        var hasSubmenus = false;
        read(time, menu.Read((_, _) => hasSubmenus = true));
        if (!hasSubmenus)
            return;

        var clock = Stopwatch.StartNew();
        read(time, menu.Read((submenu, index) => Fill(extension, submenu, (nint)index, clock)));
    }

    /// <param name="clock">Runs since the first of the submenus.</param>
    private static void Fill(nint extension, nint submenu, nint index, Stopwatch clock)
    {
        if (ComCalls.Ask<IContextMenu3, object>(extension, asked => asked.HandleMenuMsg2(OpensSubmenu, submenu, index, out _)) is null)
            ComCalls.Ask<IContextMenu2, object>(extension, asked => asked.HandleMenuMsg(OpensSubmenu, submenu, index));

        // "Send to" finds its items on a thread of its own and adds them one after another. A single one that cannot be chosen holds their place
        // until the first of them comes.
        if (!LookedMenu.IsWaiting(submenu))
            return;

        var (count, last) = (1, clock.Elapsed);
        while (clock.Elapsed < TimeToFill && clock.Elapsed - last < (LookedMenu.IsWaiting(submenu) ? TimeToBegin : Quiet))
        {
            while (PeekMessageW(out var message, 0, 0, 0, Remove))
                DispatchMessageW(message);
            if (LookedMenu.CountOf(submenu) is var now && now != count)
                (count, last) = (now, clock.Elapsed);
            Thread.Sleep(TimeBetweenLooks);
        }
    }

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PeekMessageW(out Message message, nint window, uint first, uint last, uint remove);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint DispatchMessageW(in Message message);

    /// <summary>MSG</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Number;
        public nint First;
        public nint Second;
        public uint Time;
        public long Point;
        public uint Private;
    }
}
