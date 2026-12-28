using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.InteropServices.Marshalling;

using WinContextMenuEditor.Infrastructure.Windows.Com;

namespace WinContextMenuEditor.MenuCaller;

/// <summary>Items of the shell for paths that need not be there: the shell is told what it would find, and looks at no disk and no
/// network.</summary>
internal static partial class ShellItems
{
    private const uint Directory = 0x10; // FILE_ATTRIBUTE_DIRECTORY
    private const uint Normal = 0x80;

    /// <param name="kind"><c>file</c>, <c>archive</c> for one that is there, or anything else for a folder.</param>
    public static nint Of(string kind, string path)
    {
        Marshal.ThrowExceptionForHR(CreateBindCtx(0, out var context));
        if (kind is not "archive")
            context.RegisterObjectParam("File System Bind Data", new FindData(kind is "file" ? Normal : Directory));
        Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName(path, context, typeof(IShellItem).GUID, out var item));
        return item;
    }

    public static nint ArrayOf(IReadOnlyList<(string Kind, string Path)> items)
    {
        var lists = items.Select(item =>
        {
            Marshal.ThrowExceptionForHR(SHGetIDListFromObject(Of(item.Kind, item.Path), out var list));
            return list;
        }).ToArray();
        Marshal.ThrowExceptionForHR(SHCreateShellItemArrayFromIDLists((uint)lists.Length, lists, out var array));
        return array;
    }

    public static nint EmptyArray()
    {
        Marshal.ThrowExceptionForHR(ComCalls.Give(new NoItems(), typeof(IShellItemArray).GUID, out var array));
        return array;
    }

    [DllImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int CreateBindCtx(uint reserved, out IBindCtx context);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int SHCreateItemFromParsingName(string path, IBindCtx context, in Guid interfaceId, out nint item);

    [DllImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int SHGetIDListFromObject(nint item, out nint list);

    [DllImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int SHCreateShellItemArrayFromIDLists(uint count, nint[] lists, out nint array);

    /// <summary>Windows makes no such array, but some file managers do.</summary>
    [GeneratedComClass]
    internal sealed partial class NoItems : IShellItemArray
    {
        public int BindToHandler(nint context, in Guid handler, in Guid interfaceId, out nint found)
        {
            found = 0;
            return ComCalls.NotImplemented;
        }

        public void GetPropertyStore() => throw new NotSupportedException();

        public void GetPropertyDescriptionList() => throw new NotSupportedException();

        public void GetAttributes() => throw new NotSupportedException();

        public int GetCount(out uint count)
        {
            count = 0;
            return ComCalls.Ok;
        }

        public int GetItemAt(uint index, out nint item)
        {
            item = 0;
            return ComCalls.Failed;
        }
    }

    [ComImport]
    [Guid("01E18D10-4D8B-11d2-855D-006008059367")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileSystemBindData
    {
        [PreserveSig]
        int SetFindData(nint data);

        [PreserveSig]
        int GetFindData(nint data);
    }

    [ComVisible(true)]
    private sealed class FindData(uint attributes) : IFileSystemBindData
    {
        private const int Size = 592; // WIN32_FIND_DATAW

        public int SetFindData(nint data) => ComCalls.Ok;

        public int GetFindData(nint data)
        {
            Marshal.Copy(new byte[Size], 0, data, Size);
            Marshal.WriteInt32(data, (int)attributes);
            return ComCalls.Ok;
        }
    }
}
