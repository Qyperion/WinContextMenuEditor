using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>Files and folders that are dragged over a window and dropped on it.</summary>
/// <remarks>WinUI has events of its own for it, but in the checks they never came, with administrator rights or without. This is what
/// Explorer talks to in the first place. It gives the paths as they are and asks no disk for what is there, so a server that is gone keeps
/// nobody waiting.</remarks>
[GeneratedComClass]
public sealed unsafe partial class FileDrops : FileDrops.IDropTarget
{
    private const int Ok = 0;
    private const uint None = 0;
    private const uint Copy = 1;
    private const uint Link = 4;
    private const short Files = 15; // CF_HDROP
    private const uint InMemory = 1; // TYMED_HGLOBAL
    private const uint Content = 1; // DVASPECT_CONTENT
    private const uint All = 0xFFFFFFFF;

    private static readonly StrategyBasedComWrappers Wrappers = new();

    private readonly Action<bool> _hover;
    private readonly Action<IReadOnlyList<string>> _drop;

    private bool _hasPaths;

    private FileDrops(Action<bool> hover, Action<IReadOnlyList<string>> drop) => (_hover, _drop) = (hover, drop);

    /// <summary>Tells of everything that is dragged over the window, for as long as the window is there. To be called from its thread,
    /// which also gets the calls.</summary>
    /// <param name="hover">True when something comes that may be dropped, false when it is gone or dropped.</param>
    /// <param name="drop">Takes the paths; none when what was dropped is no file and no folder. It must not keep the other program
    /// waiting.</param>
    /// <returns>False when Windows refused.</returns>
    public static bool Watch(nint window, Action<bool> hover, Action<IReadOnlyList<string>> drop)
    {
        var target = Wrappers.GetOrCreateComInterfaceForObject(new FileDrops(hover, drop), CreateComInterfaceFlags.None);
        try
        {
            // Without the first the second always fails.
            return OleInitialize(0) >= Ok && Marshal.QueryInterface(target, typeof(IDropTarget).GUID, out var asked) == Ok && Registered(asked);
        }
        finally
        {
            Marshal.Release(target);
        }

        bool Registered(nint asked)
        {
            // The window holds the target from now on.
            var result = RegisterDragDrop(window, asked);
            Marshal.Release(asked);
            return result == Ok;
        }
    }

    int IDropTarget.DragEnter(IDataObject data, uint keys, long point, ref uint effect)
    {
        _hasPaths = data.QueryGetData(Format) == Ok || data.QueryGetData(Format with { Name = (short)RegisterClipboardFormatW("Shell IDList Array") }) == Ok;
        effect = EffectOf(effect);
        if (_hasPaths)
            _hover(true);
        return Ok;
    }

    int IDropTarget.DragOver(uint keys, long point, ref uint effect)
    {
        effect = EffectOf(effect);
        return Ok;
    }

    int IDropTarget.DragLeave()
    {
        _hover(false);
        return Ok;
    }

    int IDropTarget.Drop(IDataObject data, uint keys, long point, ref uint effect)
    {
        _hover(false);
        effect = EffectOf(effect);
        if (_hasPaths)
            _drop(PathsIn(data));
        return Ok;
    }

    private static FormatRequest Format => new() { Name = Files, Aspect = Content, Index = -1, Medium = InMemory };

    /// <summary>Nothing happens to the file, whatever the other program would do with it.</summary>
    private uint EffectOf(uint allowed) => !_hasPaths ? None : (allowed & Link) != 0 ? Link : allowed & Copy;

    private static string[] PathsIn(IDataObject data)
    {
        if (data.GetData(Format, out var medium) != Ok)
            return [];

        try
        {
            var paths = new string[DragQueryFileW(medium.Data, All, null, 0)];
            for (var index = 0u; index < paths.Length; index++)
            {
                var text = new char[DragQueryFileW(medium.Data, index, null, 0) + 1];
                fixed (char* start = text)
                    paths[index] = new string(start, 0, (int)DragQueryFileW(medium.Data, index, start, (uint)text.Length));
            }

            return paths;
        }
        finally
        {
            ReleaseStgMedium(&medium);
        }
    }

    [LibraryImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int OleInitialize(nint reserved);

    [LibraryImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RegisterDragDrop(nint window, nint target);

    [LibraryImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial void ReleaseStgMedium(StoredData* medium);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint DragQueryFileW(nint drop, uint index, char* text, uint length);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint RegisterClipboardFormatW(string name);

    /// <summary>FORMATETC</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal record struct FormatRequest
    {
        public short Name;
        public nint Device;
        public uint Aspect;
        public int Index;
        public uint Medium;
    }

    /// <summary>STGMEDIUM</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct StoredData
    {
        public uint Medium;
        public nint Data;
        public nint Owner;
    }

    /// <remarks>A point is two numbers of four bytes each, handed over as one of eight.</remarks>
    [GeneratedComInterface]
    [Guid("00000122-0000-0000-C000-000000000046")]
    internal partial interface IDropTarget
    {
        [PreserveSig]
        int DragEnter(IDataObject data, uint keys, long point, ref uint effect);

        [PreserveSig]
        int DragOver(uint keys, long point, ref uint effect);

        [PreserveSig]
        int DragLeave();

        [PreserveSig]
        int Drop(IDataObject data, uint keys, long point, ref uint effect);
    }

    [GeneratedComInterface]
    [Guid("0000010E-0000-0000-C000-000000000046")]
    internal partial interface IDataObject
    {
        [PreserveSig]
        int GetData(in FormatRequest format, out StoredData medium);

        [PreserveSig]
        int GetDataHere(in FormatRequest format, nint medium);

        [PreserveSig]
        int QueryGetData(in FormatRequest format);
    }
}
