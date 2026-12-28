using Microsoft.Win32;

using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows.Com;
using WinContextMenuEditor.Infrastructure.Windows.Looks;

namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>The classic menu as Windows itself puts it together, but from the keys of a test and not from those of this computer.
/// It is never shown, and nothing is started but what a test chooses.</summary>
internal static partial class ClassicMenu
{
    private const int LongestText = 512;
    private const uint FirstId = 1;
    private const uint Separator = 0x800; // MFT_SEPARATOR
    private const uint OpensSubmenu = 0x117; // WM_INITMENUPOPUP

    private static readonly Guid FolderInterface = new("000214E6-0000-0000-C000-000000000046");
    private static readonly Guid MenuInterface = new("000214F4-0000-0000-C000-000000000046");

    /// <returns>The texts in their order, "-" for a line and the entries of a submenu in parentheses. The commands Windows adds to
    /// every menu, which are after the last line, are left out.</returns>
    public static string Of(TemporaryRegistry registry, string file, params MenuPlace[] places) => With(registry, file, places, TextOf);

    private static string TextOf(IContextMenu2 source, nint menu)
    {
        var entries = EntriesOf(source, menu);
        return string.Join(" ", entries.Take(entries.IndexOf("-") is >= 0 and var end ? end : entries.Count));
    }

    /// <summary>What Windows shows beside each command, by its text; null for nothing.</summary>
    public static unsafe IReadOnlyDictionary<string, IconPixels?> PicturesOf(TemporaryRegistry registry, string file, params MenuPlace[] places) => With(registry, file, places, (_, menu) =>
    {
        var pictures = new Dictionary<string, IconPixels?>(StringComparer.Ordinal);
        var text = stackalloc char[LongestText];
        for (var index = 0u; index < GetMenuItemCount(menu); index++)
        {
            var info = new MenuItemInfo { Size = sizeof(MenuItemInfo), Mask = MenuItemInfo.Wanted | MenuItemInfo.Picture, Text = text, TextLength = LongestText };
            if (GetMenuItemInfoW(menu, index, byPosition: true, ref info))
                pictures[new string(text, 0, (int)info.TextLength)] = MenuBitmaps.Read(info.Image);
        }

        return pictures;
    });

    /// <summary>Chooses the first command of the menu, and has Windows start what is behind it.</summary>
    /// <param name="text">What it has to say. Any other is one of Windows, which would do something to the file.</param>
    /// <returns>False when Windows could not start it. It shows no message.</returns>
    public static unsafe bool ChooseFirst(TemporaryRegistry registry, string file, string text, params MenuPlace[] places) => With(registry, file, places, (source, menu) =>
    {
        const uint noMessages = 0x400, waits = 0x100; // CMIC_MASK_FLAG_NO_UI, CMIC_MASK_NOASYNC
        if (EntriesOf(source, menu) is not [var first, ..] || first != text)
            throw new InvalidOperationException($"The menu does not begin with {text}.");

        var choice = new Choice { Size = sizeof(Choice), Mask = noMessages | waits, Command = (nint)(GetMenuItemID(menu, 0) - FirstId) };
        return ((IMenuToChooseFrom)source).InvokeCommand((nint)(&choice)) >= 0;
    });

    /// <summary>Chooses a command of the menu itself, as if the folder of the file were open.</summary>
    /// <param name="name">Its text, with the ampersands.</param>
    public static void Start(TemporaryRegistry registry, string file, string name, params MenuPlace[] places) => Start(registry, file, name, Invocation.Usual, places);

    /// <summary>The same for what would open a window for a moment.</summary>
    public static void StartUnseen(TemporaryRegistry registry, string file, string name, params MenuPlace[] places) => Start(registry, file, name, Invocation.Hidden, places);

    private static void Start(TemporaryRegistry registry, string file, string name, int show, MenuPlace[] places) => With(registry, file, places, (source, menu) =>
    {
        Choose(source, menu, name, Path.GetDirectoryName(file) ?? file, show);
        return true;
    });

    private static T With<T>(TemporaryRegistry registry, string file, MenuPlace[] places, Func<IContextMenu2, nint, T> use)
    {
        // The shell wants a thread of this kind.
        var got = default(T);
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                got = Open(registry, file, places, use);
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return failure is null ? got! : throw new InvalidOperationException(failure.Message, failure);
    }

    /// <summary>The same for a thread of the shell's kind.</summary>
    public static string Read(TemporaryRegistry registry, string file, params MenuPlace[] places) => Open(registry, file, places, TextOf);

    private static unsafe T Open<T>(TemporaryRegistry registry, string file, MenuPlace[] places, Func<IContextMenu2, nint, T> use)
    {
        Marshal.ThrowExceptionForHR(SHParseDisplayName(file, 0, out var item, 0, out _));
        Marshal.ThrowExceptionForHR(SHBindToParent(item, FolderInterface, out var folder, out var child));
        var keys = Array.ConvertAll(places, place =>
            Registry.CurrentUser.CreateSubKey(registry.LocationOf(new RegistryLocation(Hive.CurrentUser, $@"{RegistryLocation.Classes}\{place.ClassKey}")).Path));
        var handles = Array.ConvertAll(keys, key => key.Handle.DangerousGetHandle());
        var menu = CreatePopupMenu();
        try
        {
            fixed (nint* handle = handles)
            {
                var request = new MenuRequest { Folder = folder, ItemCount = 1, Items = &child, KeyCount = (uint)handles.Length, Keys = handle };
                Marshal.ThrowExceptionForHR(SHCreateDefaultContextMenu(request, MenuInterface, out var source));
                Marshal.ThrowExceptionForHR(source.QueryContextMenu(menu, 0, FirstId, 0x7fff, 0));
                return use(source, menu);
            }
        }
        finally
        {
            DestroyMenu(menu);
            Array.ForEach(keys, key => key.Dispose());
            Marshal.Release(folder);
            Marshal.FreeCoTaskMem(item);
        }
    }

    private static unsafe void Choose(IContextMenu2 source, nint menu, string name, string folder, int show)
    {
        var text = stackalloc char[LongestText];
        for (var index = 0u; index < GetMenuItemCount(menu); index++)
        {
            var info = new MenuItemInfo { Size = sizeof(MenuItemInfo), Mask = MenuItemInfo.Wanted, Text = text, TextLength = LongestText };
            if (!GetMenuItemInfoW(menu, index, byPosition: true, ref info) || new string(text, 0, (int)info.TextLength) != name)
                continue;

            fixed (char* directory = folder)
            {
                var request = new Invocation { Size = sizeof(Invocation), Mask = Invocation.Wanted, Verb = (nint)(info.Id - FirstId), WideFolder = directory, Show = show };
                Marshal.ThrowExceptionForHR(((IMenuToChooseFrom)source).InvokeCommand((nint)(&request)));
            }

            return;
        }

        throw new InvalidOperationException($"No command {name}.");
    }

    private static unsafe List<string> EntriesOf(IContextMenu2 source, nint menu)
    {
        List<string> entries = [];
        var text = stackalloc char[LongestText];
        for (var index = 0u; index < GetMenuItemCount(menu); index++)
        {
            var info = new MenuItemInfo { Size = sizeof(MenuItemInfo), Mask = MenuItemInfo.Wanted, Text = text, TextLength = LongestText };
            if (!GetMenuItemInfoW(menu, index, byPosition: true, ref info))
                continue;

            var name = new string(text, 0, (int)info.TextLength);
            if ((info.Type & Separator) != 0)
            {
                entries.Add("-");
            }
            else if (info.Submenu != 0)
            {
                // It is filled only when it opens.
                _ = source.HandleMenuMsg(OpensSubmenu, info.Submenu, (nint)index);
                entries.Add($"{name}({string.Join(" ", EntriesOf(source, info.Submenu))})");
            }
            else
            {
                entries.Add(name);
            }
        }

        return entries;
    }

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHParseDisplayName(string name, nint context, out nint item, uint wanted, out uint attributes);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHBindToParent(nint item, in Guid type, out nint folder, out nint child);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHCreateDefaultContextMenu(in MenuRequest request, in Guid type, out IContextMenu2 menu);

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
    private static partial uint GetMenuItemID(nint menu, int index);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMenuItemInfoW(nint menu, uint index, [MarshalAs(UnmanagedType.Bool)] bool byPosition, ref MenuItemInfo info);

    /// <summary>IContextMenu. What the app has of it can choose nothing.</summary>
    [GeneratedComInterface]
    [Guid("000214E4-0000-0000-C000-000000000046")]
    internal partial interface IMenuToChooseFrom
    {
        [PreserveSig]
        int QueryContextMenu(nint menu, uint index, uint firstId, uint lastId, uint flags);

        [PreserveSig]
        int InvokeCommand(nint command);
    }

    /// <summary>CMINVOKECOMMANDINFO. The command is told by its place in the menu.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Choice
    {
        public int Size;
        public uint Mask;
        public nint Window;
        public nint Command;
        public nint Arguments;
        public nint Folder;
        public int Show;
        public uint HotKey;
        public nint Icon;
    }

    /// <summary>DEFCONTEXTMENU</summary>
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct MenuRequest
    {
        public nint Window;
        public nint Callback;
        public nint FolderItem;
        public nint Folder;
        public uint ItemCount;
        public nint* Items;
        public nint Associations;
        public uint KeyCount;
        public nint* Keys;
    }

    /// <summary>CMINVOKECOMMANDINFOEX</summary>
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct Invocation
    {
        // CMIC_MASK_UNICODE, CMIC_MASK_NOASYNC and CMIC_MASK_FLAG_NO_UI: what goes wrong is told to the test, and not to the person at the computer.
        public const uint Wanted = 0x4000 | 0x100 | 0x400;
        public const int Usual = 1; // SW_SHOWNORMAL
        public const int Hidden = 0; // SW_HIDE

        public int Size;
        public uint Mask;
        public nint Window;
        public nint Verb;
        public nint Parameters;
        public nint Folder;
        public int Show;
        public uint HotKey;
        public nint Icon;
        public nint Title;
        public nint WideVerb;
        public nint WideParameters;
        public char* WideFolder;
        public nint WideTitle;
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct MenuItemInfo
    {
        public const uint Wanted = 0x2 | 0x4 | 0x40 | 0x100; // MIIM_ID, MIIM_SUBMENU, MIIM_STRING, MIIM_FTYPE
        public const uint Picture = 0x80; // MIIM_BITMAP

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
