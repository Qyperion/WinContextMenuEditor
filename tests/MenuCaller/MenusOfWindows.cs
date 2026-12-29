using Microsoft.Win32;

using System.Runtime.InteropServices;

using WinContextMenuEditor.Infrastructure.Windows;

namespace WinContextMenuEditor.MenuCaller;

/// <summary>The menus as Windows itself puts them together, but with a key of the tests in the place of <c>HKEY_CLASSES_ROOT</c>: here
/// Windows decides which keys count. The menus are only looked at, and nothing is shown.</summary>
internal static unsafe partial class MenusOfWindows
{
    private const int LongestText = 512;
    private const uint ByPosition = 0x400;
    private const uint IsDefault = 0x1000;
    private const uint OpensSubmenu = 0x117; // WM_INITMENUPOPUP

    private const string NewMenuClass = "{D969A300-E7FF-11D0-A93B-00A0C90F2719}";

    private static readonly Guid Folder = new("000214E6-0000-0000-C000-000000000046");
    private static readonly Guid ContextMenu = new("000214E4-0000-0000-C000-000000000046");
    private static readonly Guid ContextMenu2 = new("000214F4-0000-0000-C000-000000000046");
    private static readonly Guid Unknown = new("00000000-0000-0000-C000-000000000046");
    private static readonly Guid Factory = new("00000001-0000-0000-C000-000000000046");
    private static readonly Guid DataObject = new("0000010E-0000-0000-C000-000000000046");
    private static readonly Guid Initialize = new("000214E8-0000-0000-C000-000000000046");

    /// <summary>The class and the kind of the file, then the lines of its classic menu, the default one with a star.</summary>
    /// <param name="classes">The key in the place of the classes, under <c>HKEY_CURRENT_USER</c>.</param>
    public static void WriteClassic(string classes, string path)
    {
        using var key = Registry.CurrentUser.OpenSubKey(classes) ?? throw new InvalidOperationException($"No key {classes}.");
        Marshal.ThrowExceptionForHR(RegOverridePredefKey(unchecked((int)0x80000000), key.Handle.DangerousGetHandle()));

        var types = new FileTypes();
        Console.WriteLine($"{types.ClassOf(Path.GetExtension(path))}|{types.KindOf(Path.GetExtension(path))}");
        WriteOfThisComputer(path);
    }

    /// <summary>The lines of the classic menu of a file or folder, as Windows shows it to anybody.</summary>
    public static void WriteOfThisComputer(string path)
    {
        var folder = FolderOf(path, out var item);
        nint source;
        fixed (Guid* type = &ContextMenu)
            Check(((delegate* unmanaged<nint, nint, uint, nint*, Guid*, nint, nint*, int>)Method(folder, 10))(folder, 0, 1, &item, type, 0, &source));
        var menu = CreatePopupMenu();
        Check(((delegate* unmanaged<nint, nint, uint, uint, uint, uint, int>)Method(source, 3))(source, menu, 0, 1, 0x7fff, 0));
        WriteLines(menu);
    }

    /// <summary>The names of the programs that Windows offers for an extension, and their files.</summary>
    public static void WriteOpenWith(string classes, string extension)
    {
        using var key = Registry.CurrentUser.OpenSubKey(classes) ?? throw new InvalidOperationException($"No key {classes}.");
        Marshal.ThrowExceptionForHR(RegOverridePredefKey(unchecked((int)0x80000000), key.Handle.DangerousGetHandle()));
        Check(SHAssocEnumHandlers(extension, 0, out var handlers));
        while (true)
        {
            nint handler;
            uint count;
            if (((delegate* unmanaged<nint, uint, nint*, uint*, int>)Method(handlers, 3))(handlers, 1, &handler, &count) != 0 || count == 0)
                return;

            char* file, name;
            Check(((delegate* unmanaged<nint, char**, int>)Method(handler, 3))(handler, &file));
            Check(((delegate* unmanaged<nint, char**, int>)Method(handler, 4))(handler, &name));
            Console.WriteLine($"{new string(name)}|{Path.GetFileName(new string(file))}");
        }
    }

    /// <summary>The lines of the submenu for new files, empty ones for the separators.</summary>
    /// <param name="user">The key in the place of <c>HKEY_CURRENT_USER</c>.</param>
    /// <param name="chosen">The line to choose; null to look only.</param>
    public static void WriteNew(string classes, string user, string folder, string? chosen)
    {
        using var classKey = Registry.CurrentUser.OpenSubKey(classes) ?? throw new InvalidOperationException($"No key {classes}.");
        using var userKey = Registry.CurrentUser.OpenSubKey(user, writable: true) ?? throw new InvalidOperationException($"No key {user}.");
        Marshal.ThrowExceptionForHR(RegOverridePredefKey(unchecked((int)0x80000001), userKey.Handle.DangerousGetHandle()));
        Marshal.ThrowExceptionForHR(RegOverridePredefKey(unchecked((int)0x80000000), classKey.Handle.DangerousGetHandle()));

        Check(SHParseDisplayName(folder, 0, out var item, 0, out _));
        Check(DllGetClassObject(new Guid(NewMenuClass), Factory, out var factory));
        nint made;
        fixed (Guid* type = &Unknown)
            Check(((delegate* unmanaged<nint, nint, Guid*, nint*, int>)Method(factory, 3))(factory, 0, type, &made));
        Check(Marshal.QueryInterface(made, Initialize, out var initialize));
        Check(((delegate* unmanaged<nint, nint, nint, nint, int>)Method(initialize, 3))(initialize, item, 0, 0));
        Check(Marshal.QueryInterface(made, ContextMenu2, out var source));

        var menu = CreatePopupMenu();
        Check(((delegate* unmanaged<nint, nint, uint, uint, uint, uint, int>)Method(source, 3))(source, menu, 0, 1, 0x7fff, 0));
        var submenu = GetSubMenu(menu, 0);

        // It is filled only when it opens.
        _ = ((delegate* unmanaged<nint, uint, nint, nint, int>)Method(source, 6))(source, OpensSubmenu, submenu, 0);
        var index = WriteLines(submenu).IndexOf(chosen ?? "");
        if (chosen is null)
            return;

        var command = new Command { Size = sizeof(Command), Verb = (nint)(GetMenuItemID(submenu, index) - 1), Show = 1 };
        Check(((delegate* unmanaged<nint, Command*, int>)Method(source, 4))(source, &command));
    }

    /// <summary>What the extension of an app adds to the classic menu of files or folders, those of its submenu after a tab.</summary>
    /// <param name="user">The key in the place of <c>HKEY_CURRENT_USER</c>, with the settings of the app.</param>
    /// <param name="target">The folder they are dragged into with the right button; null for a click on them.</param>
    /// <param name="paths">All in one folder.</param>
    public static void WriteExtension(string library, Guid classId, string user, string? target, string[] paths)
    {
        nint folder = 0, into = 0, clicked;
        var items = Array.ConvertAll(paths, path =>
        {
            folder = FolderOf(path, out var item);
            return item;
        });
        fixed (Guid* type = &DataObject)
        fixed (nint* all = items)
            Check(((delegate* unmanaged<nint, nint, uint, nint*, Guid*, nint, nint*, int>)Method(folder, 10))(folder, 0, (uint)items.Length, all, type, 0, &clicked));
        if (target is not null)
            Check(SHParseDisplayName(target, 0, out into, 0, out _));

        using var userKey = Registry.CurrentUser.OpenSubKey(user, writable: true) ?? throw new InvalidOperationException($"No key {user}.");
        Marshal.ThrowExceptionForHR(RegOverridePredefKey(unchecked((int)0x80000001), userKey.Handle.DangerousGetHandle()));

        nint factory, made;
        fixed (Guid* type = &Factory)
            Check(((delegate* unmanaged<Guid*, Guid*, nint*, int>)NativeLibrary.GetExport(NativeLibrary.Load(library), "DllGetClassObject"))(&classId, type, &factory));
        fixed (Guid* type = &Unknown)
            Check(((delegate* unmanaged<nint, nint, Guid*, nint*, int>)Method(factory, 3))(factory, 0, type, &made));
        Check(Marshal.QueryInterface(made, Initialize, out var initialize));
        Check(((delegate* unmanaged<nint, nint, nint, nint, int>)Method(initialize, 3))(initialize, into, clicked, 0));
        Check(Marshal.QueryInterface(made, ContextMenu, out var source));

        var menu = CreatePopupMenu();
        Check(((delegate* unmanaged<nint, nint, uint, uint, uint, uint, int>)Method(source, 3))(source, menu, 0, 1, 0x7fff, 0));
        for (var index = 0; index < GetMenuItemCount(menu); index++)
        {
            WriteLine(menu, (uint)index);
            var submenu = GetSubMenu(menu, index);
            for (var inside = 0u; submenu != 0 && inside < GetMenuItemCount(submenu); inside++)
            {
                Console.Write('\t');
                WriteLine(submenu, inside);
            }
        }
    }

    private static List<string> WriteLines(nint menu)
    {
        List<string> lines = [];
        for (var index = 0u; index < GetMenuItemCount(menu); index++)
            lines.Add(WriteLine(menu, index));

        return lines;
    }

    private static string WriteLine(nint menu, uint index)
    {
        var text = stackalloc char[LongestText];
        var line = new string(text, 0, GetMenuStringW(menu, index, text, LongestText, ByPosition));
        Console.WriteLine(line + ((GetMenuState(menu, index, ByPosition) & IsDefault) != 0 ? "*" : ""));
        return line;
    }

    private static nint FolderOf(string path, out nint child)
    {
        Check(SHParseDisplayName(path, 0, out var item, 0, out _));
        Check(SHBindToParent(item, Folder, out var folder, out child));
        return folder;
    }

    private static void* Method(nint instance, int index) => (*(void***)instance)[index];

    private static void Check(int result) => Marshal.ThrowExceptionForHR(result);

    [LibraryImport("advapi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RegOverridePredefKey(nint key, nint replacement);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHParseDisplayName(string name, nint context, out nint item, uint wanted, out uint attributes);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHBindToParent(nint item, in Guid type, out nint folder, out nint child);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHAssocEnumHandlers(string extension, int filter, out nint handlers);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int DllGetClassObject(in Guid classId, in Guid interfaceId, out nint factory);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint CreatePopupMenu();

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetSubMenu(nint menu, int index);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetMenuItemCount(nint menu);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetMenuItemID(nint menu, int index);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetMenuState(nint menu, uint index, uint flags);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetMenuStringW(nint menu, uint index, char* text, int length, uint flags);

    /// <summary>CMINVOKECOMMANDINFO</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Command
    {
        public int Size;
        public uint Mask;
        public nint Window;
        public nint Verb;
        public nint Parameters;
        public nint Directory;
        public int Show;
        public uint HotKey;
        public nint Icon;
    }
}
