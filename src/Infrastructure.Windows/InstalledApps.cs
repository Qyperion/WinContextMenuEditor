using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>Reads the folder of the shell that the list of apps in the Start menu is made from.</summary>
public sealed unsafe partial class InstalledApps : IInstalledApps
{
    private const uint NameToShow = 0; // SIGDN_NORMALDISPLAY
    private const uint NameInFolder = 0x80018001; // SIGDN_PARENTRELATIVEPARSING

    private static readonly Guid Apps = new("1e87508d-89c2-42f0-8a7e-645a0f50ca58"); // FOLDERID_AppsFolder
    private static readonly Guid Enumeration = new("94f60519-2850-4924-aa5a-d15e84868039"); // BHID_EnumItems

    // PKEY_Link_TargetParsingPath and PKEY_Link_Arguments
    private static readonly Shortcuts.PropertyKey Target = new(new Guid("b9b4b3fc-2b51-4a42-b5d8-324146afcf25"), 2);
    private static readonly Shortcuts.PropertyKey Arguments = new(new Guid("436f2667-14e2-4feb-b30a-146c53b5b674"), 100);

    private static readonly StrategyBasedComWrappers Wrappers = new();

    public IReadOnlyList<InstalledApp> OfCurrentUser() => ShellThread.Run<IReadOnlyList<InstalledApp>>(() =>
    {
        Check(SHGetKnownFolderItem(Apps, 0, 0, typeof(IShellItem2).GUID, out var made));
        var folder = Take<IShellItem2>(made);
        Check(folder.BindToHandler(0, Enumeration, typeof(IEnumShellItems).GUID, out made));
        var items = Take<IEnumShellItems>(made);

        List<InstalledApp> apps = [];
        while (items.Next(1, out var next, out _) == 0)
        {
            var item = Take<IShellItem2>(next);
            if (NameOf(item, NameToShow) is not { Length: > 0 } name || NameOf(item, NameInFolder) is not { Length: > 0 } id)
                continue;

            // An entry may also lead to a page on the web or to a document; those are opened by the same link as an app.
            var program = TextOf(item, Target);
            apps.Add(File.Exists(program) ? new InstalledApp(name, program, TextOf(item, Arguments)) : new InstalledApp(name, InstalledApp.ById + id, ""));
        }

        return apps.Distinct().OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    });

    private static T Take<T>(nint made)
    {
        try
        {
            return (T)Wrappers.GetOrCreateObjectForComInstance(made, CreateObjectFlags.UniqueInstance);
        }
        finally
        {
            Marshal.Release(made);
        }
    }

    private static string? NameOf(IShellItem2 item, uint form) => item.GetDisplayName(form, out var name) >= 0 ? name : null;

    private static string TextOf(IShellItem2 item, in Shortcuts.PropertyKey key) => item.GetString(key, out var text) >= 0 ? text ?? "" : "";

    private static void Check(int result)
    {
        if (result < 0)
            throw new IOException(Marshal.GetExceptionForHR(result)?.Message);
    }

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHGetKnownFolderItem(in Guid folder, uint flags, nint token, in Guid interfaceId, out nint item);

    [GeneratedComInterface]
    [Guid("70629033-e363-4a28-a567-0db78006e6d7")]
    internal partial interface IEnumShellItems
    {
        [PreserveSig]
        int Next(uint count, out nint item, out uint fetched);
    }

    /// <summary>With the members of <c>IShellItem</c>, down to the last one that is used.</summary>
    [GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
    [Guid("7e9fb0d3-919f-4307-ab2e-9b1860310c93")]
    internal partial interface IShellItem2
    {
        [PreserveSig]
        int BindToHandler(nint context, in Guid handler, in Guid interfaceId, out nint made);

        [PreserveSig]
        int GetParent(out nint parent);

        [PreserveSig]
        int GetDisplayName(uint form, out string? name);

        [PreserveSig]
        int GetAttributes(uint mask, out uint attributes);

        [PreserveSig]
        int Compare(nint other, uint hint, out int order);

        [PreserveSig]
        int GetPropertyStore(uint flags, in Guid interfaceId, out nint store);

        [PreserveSig]
        int GetPropertyStoreWithCreateObject(uint flags, nint maker, in Guid interfaceId, out nint store);

        [PreserveSig]
        int GetPropertyStoreForKeys(nint keys, uint count, uint flags, in Guid interfaceId, out nint store);

        [PreserveSig]
        int GetPropertyDescriptionList(in Shortcuts.PropertyKey type, in Guid interfaceId, out nint list);

        [PreserveSig]
        int Update(nint context);

        [PreserveSig]
        int GetProperty(in Shortcuts.PropertyKey key, nint value);

        [PreserveSig]
        int GetCLSID(in Shortcuts.PropertyKey key, out Guid value);

        [PreserveSig]
        int GetFileTime(in Shortcuts.PropertyKey key, out long value);

        [PreserveSig]
        int GetInt32(in Shortcuts.PropertyKey key, out int value);

        [PreserveSig]
        int GetString(in Shortcuts.PropertyKey key, out string? value);
    }
}
