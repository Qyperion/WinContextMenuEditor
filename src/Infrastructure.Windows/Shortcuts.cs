using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Text;

using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Infrastructure.Windows;

public sealed unsafe partial class Shortcuts : IShortcuts
{
    private const int LongestText = 32 * 1024;
    private const byte HeaderSize = 0x4C;
    private const uint InProcess = 1; // CLSCTX_INPROC_SERVER
    private const uint AsStored = 4; // SLGP_RAWPATH
    private const uint NameInFolder = 0x80018001; // SIGDN_PARENTRELATIVEPARSING
    private const ushort Number = 19; // VT_UI4
    private const int Flags = 20; // the place of them in the header
    private const int RunAsAdministrator = 0x2000; // SLDF_RUNAS_USER

    private static readonly Guid LinkClass = new("00021401-0000-0000-C000-000000000046");
    private static readonly StrategyBasedComWrappers Wrappers = new();

    private static readonly PropertyKey WinXMark = new(new Guid("FB8D2D7B-90D1-4E34-BF60-6EAC09922BBF"), 2); // System.Winx.Hash

    // The size of the header and its class: the shell takes a file without either for an empty shortcut.
    private static readonly byte[] Start = [HeaderSize, 0, 0, 0, .. LinkClass.ToByteArray()];

    // Windows takes these folders by their names, so that the mark holds wherever they are.
    private static readonly (string Folder, string Name)[] KnownFolders =
    [
        (Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "{905e63b6-c1bf-494e-b29c-65b732d3d21a}"),
        (Environment.GetFolderPath(Environment.SpecialFolder.System), "{1ac14e77-02e7-4e5d-b744-2eb1ae5198b7}"),
        (Environment.GetFolderPath(Environment.SpecialFolder.Windows), "{f38bf404-1d43-42f2-9305-67de0b28fc23}"),
    ];

    public Shortcut? Read(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);

        return ShellThread.Run(() =>
        {
            var link = NewLink();
            if (!Load(link, bytes))
                return null;

            var arguments = TextOf(link.GetArguments);
            var (file, other) = TargetsOf(link);
            var target = file.Length > 0 ? file : NameOf(link);
            return new Shortcut(target, IsFile: file.Length > 0, arguments, IconOf(link), MarkOf(link) == MarkFor(PathOf(link) is { Length: > 0 } path ? path : target, arguments))
            {
                OtherTarget = other,
                AsAdministrator = (BitConverter.ToInt32(bytes, Flags) & RunAsAdministrator) != 0,
            };
        });
    }

    public byte[] Write(ShortcutTarget target, byte[]? old, bool isForWinX)
    {
        ArgumentNullException.ThrowIfNull(target);

        return ShellThread.Run(() =>
        {
            var link = NewLink();
            if (old is not null && !Load(link, old))
                throw new UnfitFileException("What is no shortcut");

            var isSameFile = old is not null && string.Equals(TargetsOf(link).Target, target.File, StringComparison.OrdinalIgnoreCase);
            Check(link.SetPath(target.File));
            Check(link.SetArguments(target.Arguments));

            // The user may have given it another folder to start in.
            if (!isSameFile)
                Check(link.SetWorkingDirectory(Path.GetDirectoryName(target.File) ?? ""));
            var (icon, index) = target.Icon.LastIndexOf(',') is > 0 and var comma && int.TryParse(target.Icon.AsSpan(comma + 1), CultureInfo.InvariantCulture, out var number)
                ? (target.Icon[..comma], number)
                : (target.Icon, 0);
            Check(link.SetIconLocation(icon, index));

            if (isForWinX)
            {
                var store = (IPropertyStore)link;
                var mark = new PropertyValue { Type = Number, Number = MarkFor(PathOf(link), target.Arguments) };
                Check(store.SetValue(WinXMark, &mark));
                Check(store.Commit());
            }

            var bytes = Saved(link);
            var flags = BitConverter.ToInt32(bytes, Flags) & ~RunAsAdministrator;
            BitConverter.TryWriteBytes(bytes.AsSpan(Flags), target.AsAdministrator ? flags | RunAsAdministrator : flags);
            return bytes;
        });
    }

    /// <summary>The number by which Windows knows that somebody put the shortcut under Win+X on purpose. Nobody has described it; it was
    /// found out by others, and fits every shortcut Windows itself has there.</summary>
    internal static uint MarkFor(string target, string arguments)
    {
        const string end = "do not prehash links.  this should only be done by the user.";

        var known = Array.Find(KnownFolders, folder => target.StartsWith(folder.Folder + '\\', StringComparison.OrdinalIgnoreCase));
        var text = (known.Folder is null ? target : known.Name + target[known.Folder.Length..]) + arguments + end;
        var bytes = Encoding.Unicode.GetBytes(text.ToLowerInvariant());
        var hash = new byte[sizeof(uint)];
        Check(HashData(bytes, bytes.Length, hash, hash.Length));
        return BitConverter.ToUInt32(hash);
    }

    private static IShellLink NewLink()
    {
        Check(CoCreateInstance(LinkClass, 0, InProcess, typeof(IShellLink).GUID, out var made));
        try
        {
            return (IShellLink)Wrappers.GetOrCreateObjectForComInstance(made, CreateObjectFlags.UniqueInstance);
        }
        finally
        {
            Marshal.Release(made);
        }
    }

    private static bool Load(IShellLink link, byte[] bytes)
    {
        if (bytes.Length < HeaderSize || !bytes.AsSpan().StartsWith(Start))
            return false;

        var stream = SHCreateMemStream(bytes, (uint)bytes.Length);
        try
        {
            return stream != 0 && ((IPersistStream)link).Load(stream) >= 0;
        }
        finally
        {
            Release(stream);
        }
    }

    private static byte[] Saved(IShellLink link)
    {
        var stream = SHCreateMemStream(null, 0);
        try
        {
            Check(((IPersistStream)link).Save(stream, clearsDirty: true));
            Check(IStream_Size(stream, out var size));
            Check(IStream_Reset(stream));
            var bytes = new byte[size];
            Check(IStream_Read(stream, bytes, (uint)bytes.Length));
            return bytes;
        }
        finally
        {
            Release(stream);
        }
    }

    /// <summary>The file by the list of folders that leads to it.</summary>
    private static string PathOf(IShellLink link) => TextOf((text, length) => link.GetPath(text, length, 0, 0));

    /// <summary>A shortcut that was made with a variable in its path has the path as a text too, and Windows starts that one if it is there. Whoever makes
    /// a shortcut may write anything there, whatever the list leads to.</summary>
    private static (string Target, string? Other) TargetsOf(IShellLink link)
    {
        var listed = PathOf(link);
        var written = Environment.ExpandEnvironmentVariables(TextOf((text, length) => link.GetPath(text, length, 0, AsStored)));
        if (written.Length == 0 || string.Equals(written, listed, StringComparison.OrdinalIgnoreCase))
            return (listed, null);
        if (listed.Length == 0)
            return (written, null);

        // Whether it is there on another computer is not asked here: that would sign in there. A name without a folder Windows passes over.
        return (written is [_, ':', ..] ? Path.Exists(written) : written is ['\\' or '/', ..]) ? (written, listed) : (listed, written);
    }

    private static string IconOf(IShellLink link)
    {
        var index = 0;
        var file = TextOf((text, length) => link.GetIconLocation(text, length, out index));
        return file.Length == 0 ? "" : string.Create(CultureInfo.InvariantCulture, $"{file},{index}");
    }

    private static string TextOf(TextReader read)
    {
        var text = new char[LongestText];
        fixed (char* start = text)
            return read(start, text.Length) >= 0 ? new string(start) : "";
    }

    /// <summary>What the target is called in its folder: for an app of the Store its id.</summary>
    private static string NameOf(IShellLink link)
    {
        if (link.GetIDList(out var items) < 0 || items == 0)
            return "";

        try
        {
            return SHGetNameFromIDList(items, NameInFolder, out var name) >= 0 ? name : "";
        }
        finally
        {
            Marshal.FreeCoTaskMem(items);
        }
    }

    private static uint? MarkOf(IShellLink link)
    {
        PropertyValue value = default;
        if (((IPropertyStore)link).GetValue(WinXMark, &value) < 0)
            return null;

        var mark = value.Type == Number ? value.Number : (uint?)null;
        _ = PropVariantClear(&value);
        return mark;
    }

    private static void Release(nint instance)
    {
        if (instance != 0)
            Marshal.Release(instance);
    }

    private static void Check(int result)
    {
        if (result < 0)
            throw new IOException(Marshal.GetExceptionForHR(result)?.Message);
    }

    private delegate int TextReader(char* text, int length);

    [LibraryImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int CoCreateInstance(in Guid classId, nint outer, uint context, in Guid interfaceId, out nint made);

    [LibraryImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int PropVariantClear(PropertyValue* value);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHGetNameFromIDList(nint items, uint form, out string name);

    [LibraryImport("shlwapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint SHCreateMemStream(byte[]? bytes, uint length);

    [LibraryImport("shlwapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int IStream_Size(nint stream, out ulong size);

    [LibraryImport("shlwapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int IStream_Reset(nint stream);

    [LibraryImport("shlwapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int IStream_Read(nint stream, [Out] byte[] bytes, uint length);

    [LibraryImport("shlwapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int HashData(byte[] data, int length, [Out] byte[] hash, int hashLength);

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal readonly struct PropertyKey(Guid format, uint id)
    {
        public readonly Guid Format = format;
        public readonly uint Id = id;
    }

    /// <summary>PROPVARIANT, as much of it as is needed here.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    internal struct PropertyValue
    {
        [FieldOffset(0)]
        public ushort Type;

        [FieldOffset(8)]
        public uint Number;
    }

    [GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    internal partial interface IShellLink
    {
        [PreserveSig]
        int GetPath(char* file, int length, nint found, uint flags);

        [PreserveSig]
        int GetIDList(out nint items);

        [PreserveSig]
        int SetIDList(nint items);

        [PreserveSig]
        int GetDescription(char* text, int length);

        [PreserveSig]
        int SetDescription(string text);

        [PreserveSig]
        int GetWorkingDirectory(char* folder, int length);

        [PreserveSig]
        int SetWorkingDirectory(string folder);

        [PreserveSig]
        int GetArguments(char* arguments, int length);

        [PreserveSig]
        int SetArguments(string arguments);

        [PreserveSig]
        int GetHotkey(out ushort key);

        [PreserveSig]
        int SetHotkey(ushort key);

        [PreserveSig]
        int GetShowCmd(out int show);

        [PreserveSig]
        int SetShowCmd(int show);

        [PreserveSig]
        int GetIconLocation(char* file, int length, out int index);

        [PreserveSig]
        int SetIconLocation(string file, int index);

        [PreserveSig]
        int SetRelativePath(string path, uint reserved);

        [PreserveSig]
        int Resolve(nint window, uint flags);

        [PreserveSig]
        int SetPath(string file);
    }

    [GeneratedComInterface]
    [Guid("00000109-0000-0000-C000-000000000046")]
    internal partial interface IPersistStream
    {
        [PreserveSig]
        int GetClassID(out Guid classId);

        [PreserveSig]
        int IsDirty();

        [PreserveSig]
        int Load(nint stream);

        [PreserveSig]
        int Save(nint stream, [MarshalAs(UnmanagedType.Bool)] bool clearsDirty);

        [PreserveSig]
        int GetSizeMax(out ulong size);
    }

    [GeneratedComInterface]
    [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
    internal partial interface IPropertyStore
    {
        [PreserveSig]
        int GetCount(out uint count);

        [PreserveSig]
        int GetAt(uint index, out PropertyKey key);

        [PreserveSig]
        int GetValue(in PropertyKey key, PropertyValue* value);

        [PreserveSig]
        int SetValue(in PropertyKey key, PropertyValue* value);

        [PreserveSig]
        int Commit();
    }
}
