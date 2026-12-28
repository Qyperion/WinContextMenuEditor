using Microsoft.Win32;

using System.Runtime.InteropServices;

using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows.Com;

namespace WinContextMenuEditor.Infrastructure.Windows.Looks;

/// <summary>What is clicked, in the forms in which the shell hands it to an extension or a command. It goes with the process.</summary>
/// <remarks>Each of them is as it was seen to come from Windows itself.</remarks>
internal sealed unsafe partial class ClickedItem
{
    private static readonly Guid AsData = new("B8C0BD9F-ED24-455C-83E6-D5390C4FE8C4"); // BHID_DataObject
    private static readonly Guid DataObject = new("0000010E-0000-0000-C000-000000000046");
    private static readonly Guid AsAssociations = new("BEA9EF17-82F1-4F60-9284-4F8DB75C3BE9"); // BHID_AssociationArray

    private readonly nint _item;
    private readonly RegistryKey? _key;

    private ClickedItem(nint item, MenuPlace place, bool isClassic)
    {
        _item = item;
        _key = Registry.ClassesRoot.OpenSubKey(place.ClassKey);
        var isDesktop = *(ushort*)item == 0; // the root of all that the shell shows
        nint associations = 0;
        if (place.IsBackground)
        {
            Folder = item;

            // There is one for the empty space of a folder too, but it knows of no type.
            if (isClassic && !isDesktop)
                AssocCreateForClasses(null, 0, typeof(IQueryAssociations).GUID, out associations);
        }
        else
        {
            Check(SHCreateShellItemArrayFromIDLists(1, &item, out var items));
            Items = items;
            Data = From(items, AsData, DataObject) is not 0 and var data ? data : throw new COMException(message: null, ComCalls.Failed);
            associations = isClassic ? From(items, AsAssociations, typeof(IQueryAssociations).GUID) : 0;
        }

        var site = new MenuSite(place.IsBackground ? NewItem : null, isDesktop, isClassic ? MenuSite.AnyWindow : null, associations);
        Check(ComCalls.Give(site, ComCalls.Unknown, out var pointer));
        Site = pointer;
    }

    /// <param name="place">See <see cref="Application.Looks.LookRequest"/>.</param>
    /// <param name="isClassic">True for the classic menu, which lets others know its window.</param>
    /// <returns>Null when there is nothing at the path.</returns>
    public static ClickedItem? Find(MenuPlace place, string path, bool isClassic) =>
        SHParseDisplayName(path, 0, out var item, 0, out _) == ComCalls.Ok ? new ClickedItem(item, place, isClassic) : null;

    /// <summary>The ids of the folder whose empty space is clicked. Windows gives none for a thing that is clicked, and some extensions take one
    /// for the folder that something is dropped in.</summary>
    public nint Folder { get; }

    /// <summary>The thing that is clicked; 0 for an empty space.</summary>
    public nint Data { get; }

    /// <summary>The key of the place, or 0.</summary>
    public nint Key => _key?.Handle.DangerousGetHandle() ?? 0;

    public nint Items { get; }

    public nint Site { get; }

    /// <returns>0 when the shell has none.</returns>
    private static nint From(nint items, Guid handler, Guid interfaceId)
    {
        nint found = 0;
        ComCalls.Ask<IShellItemArray, object>(items, array => array.BindToHandler(0, handler, interfaceId, out found));
        return found;
    }

    private nint NewItem() => SHCreateItemFromIDList(_item, typeof(IShellItem).GUID, out var made) == ComCalls.Ok ? made : 0;

    private static void Check(int result) => Marshal.ThrowExceptionForHR(result);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHParseDisplayName(string name, nint context, out nint item, uint wanted, out uint attributes);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHCreateShellItemArrayFromIDLists(uint count, nint* items, out nint array);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int AssocCreateForClasses(void* classes, uint count, in Guid interfaceId, out nint made);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHCreateItemFromIDList(nint item, in Guid interfaceId, out nint made);
}
