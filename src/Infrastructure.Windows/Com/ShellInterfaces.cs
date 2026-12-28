using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace WinContextMenuEditor.Infrastructure.Windows.Com;

// The interfaces of the shell as far as they are used here: methods after the last used one are left out, those before it only keep
// their place. What this app gives to others is whole, since a call of a method that is missing ends the process. Pointers come and go as
// they are, so that each is let go at once and not when the garbage is collected.

[GeneratedComInterface]
[Guid("00000001-0000-0000-C000-000000000046")]
internal partial interface IClassFactory
{
    [PreserveSig]
    int CreateInstance(nint outer, in Guid interfaceId, out nint instance);

    [PreserveSig]
    int LockServer(int isLocked);
}

[GeneratedComInterface]
[Guid("a08ce4d0-fa25-44ab-b57c-c7b1c323e0b9")]
internal partial interface IExplorerCommand
{
    [PreserveSig]
    int GetTitle(nint items, out nint title);

    [PreserveSig]
    int GetIcon(nint items, out nint icon);

    [PreserveSig]
    int GetToolTip(nint items, out nint text);

    [PreserveSig]
    int GetCanonicalName(out Guid name);

    [PreserveSig]
    int GetState(nint items, int mayBeSlow, out uint state);

    [PreserveSig]
    int Invoke(nint items, nint context);

    [PreserveSig]
    int GetFlags(out uint flags);

    [PreserveSig]
    int EnumSubCommands(out nint commands);
}

[GeneratedComInterface]
[Guid("a88826f8-186f-4987-aade-ea0cef8fbfe8")]
internal unsafe partial interface IEnumExplorerCommand
{
    [PreserveSig]
    int Next(uint count, nint* commands, uint* fetched);

    [PreserveSig]
    int Skip(uint count);

    [PreserveSig]
    int Reset();

    [PreserveSig]
    int Clone(out nint copy);
}

[GeneratedComInterface]
[Guid("FC4801A3-2BA9-11CF-A229-00AA003D7352")]
internal partial interface IObjectWithSite
{
    [PreserveSig]
    int SetSite(nint site);

    [PreserveSig]
    int GetSite(in Guid interfaceId, out nint site);
}

[GeneratedComInterface]
[Guid("b63ea76d-1f85-456f-a19c-48159efa858b")]
internal partial interface IShellItemArray
{
    [PreserveSig]
    int BindToHandler(nint context, in Guid handler, in Guid interfaceId, out nint found);

    void GetPropertyStore();

    void GetPropertyDescriptionList();

    void GetAttributes();

    [PreserveSig]
    int GetCount(out uint count);

    [PreserveSig]
    int GetItemAt(uint index, out nint item);
}

[GeneratedComInterface]
[Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")]
internal partial interface IShellItem
{
    void BindToHandler();

    void GetParent();

    [PreserveSig]
    int GetDisplayName(uint form, out nint name);

    [PreserveSig]
    int GetAttributes(uint mask, out uint attributes);
}

[GeneratedComInterface]
[Guid("6d5140c1-7436-11ce-8034-00aa006009fa")]
internal partial interface IServiceProvider
{
    [PreserveSig]
    int QueryService(in Guid service, in Guid interfaceId, out nint found);
}

[GeneratedComInterface]
[Guid("00000114-0000-0000-C000-000000000046")]
internal partial interface IOleWindow
{
    [PreserveSig]
    int GetWindow(out nint window);

    [PreserveSig]
    int ContextSensitiveHelp(int isEntered);
}

[GeneratedComInterface]
[Guid("cde725b0-ccc9-4519-917e-325d72fab4ce")]
internal partial interface IFolderView
{
    [PreserveSig]
    int GetCurrentViewMode(nint mode);

    [PreserveSig]
    int SetCurrentViewMode(uint mode);

    [PreserveSig]
    int GetFolder(in Guid interfaceId, out nint folder);

    [PreserveSig]
    int Item(int index, nint item);

    [PreserveSig]
    int ItemCount(uint kinds, nint count);

    [PreserveSig]
    int Items(uint kinds, in Guid interfaceId, nint items);

    [PreserveSig]
    int GetSelectionMarkedItem(nint index);

    [PreserveSig]
    int GetFocusedItem(nint index);

    [PreserveSig]
    int GetItemPosition(nint item, nint point);

    [PreserveSig]
    int GetSpacing(nint point);

    [PreserveSig]
    int GetDefaultSpacing(nint point);

    [PreserveSig]
    int GetAutoArrange();

    [PreserveSig]
    int SelectItem(int index, uint how);

    [PreserveSig]
    int SelectAndPositionItems(uint count, nint items, nint points, uint how);
}

[GeneratedComInterface]
[Guid("000214E8-0000-0000-C000-000000000046")]
internal partial interface IShellExtInit
{
    [PreserveSig]
    int Initialize(nint folder, nint data, nint key);
}

[GeneratedComInterface]
[Guid("c46ca590-3c3f-11d2-bee6-0000f805ca57")]
internal unsafe partial interface IQueryAssociations
{
    void Init();

    [PreserveSig]
    int GetString(uint flags, int what, nint extra, char* text, ref uint length);
}

/// <summary>Tells a class which of its commands it stands for.</summary>
[GeneratedComInterface]
[Guid("85075acf-231f-40ea-9610-d26b7b58f638")]
internal partial interface IInitializeCommand
{
    [PreserveSig]
    int Initialize(nint name, nint values);
}

// A menu is only looked at here: what starts a command of it is no more than a place in the table.

[GeneratedComInterface]
[Guid("000214E4-0000-0000-C000-000000000046")]
internal partial interface IContextMenu
{
    [PreserveSig]
    int QueryContextMenu(nint menu, uint index, uint firstId, uint lastId, uint flags);
}

[GeneratedComInterface]
[Guid("000214F4-0000-0000-C000-000000000046")]
internal partial interface IContextMenu2
{
    [PreserveSig]
    int QueryContextMenu(nint menu, uint index, uint firstId, uint lastId, uint flags);

    void InvokeCommand();

    void GetCommandString();

    [PreserveSig]
    int HandleMenuMsg(uint message, nint first, nint second);
}

[GeneratedComInterface]
[Guid("BCFCE0A0-EC17-11D0-8D10-00A0C90F2719")]
internal partial interface IContextMenu3
{
    [PreserveSig]
    int QueryContextMenu(nint menu, uint index, uint firstId, uint lastId, uint flags);

    void InvokeCommand();

    void GetCommandString();

    [PreserveSig]
    int HandleMenuMsg(uint message, nint first, nint second);

    [PreserveSig]
    int HandleMenuMsg2(uint message, nint first, nint second, out nint result);
}
