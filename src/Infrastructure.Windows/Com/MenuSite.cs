using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace WinContextMenuEditor.Infrastructure.Windows.Com;

/// <summary>What Explorer lets a menu know of the window it is opened in.</summary>
[GeneratedComClass]
internal sealed partial class MenuSite : IServiceProvider, ICustomQueryInterface, IOleWindow
{
    private static readonly Guid View = typeof(IFolderView).GUID;
    private static readonly Guid TopLevelBrowser = new("4C96BE40-915C-11CF-99D3-00AA004AE837");

    /// <summary>Has no name in the documentation. Seen in the site that Windows gives to the extensions of the classic menu.</summary>
    private static readonly Guid Associations = new("FAADFC40-B777-4B69-AA81-77035EF0E6E8");

    private readonly Func<nint>? _folder;
    private readonly bool _isDesktop;
    private readonly nint? _window;
    private readonly nint _associations;

    /// <param name="folder">Gives the item of the folder that is shown, for whoever asks to keep; null when there is none.</param>
    /// <param name="window">Null for a site that does not tell its window.</param>
    /// <param name="associations">What tells of the type of the clicked thing; it has to stay for as long as the site. 0 for a site that does not.</param>
    public MenuSite(Func<nint>? folder, bool isDesktop, nint? window, nint associations = 0) =>
        (_folder, _isDesktop, _window, _associations) = (folder, isDesktop, window, associations);

    public static nint AnyWindow => GetDesktopWindow();

    /// <summary>True for a site that knows the question for its window and does not answer it, as that of the classic menu in newer versions of Windows, and of a file manager.</summary>
    public bool RefusesWindow { get; init; }

    public int QueryService(in Guid service, in Guid interfaceId, out nint found)
    {
        if (service == Associations && _associations != 0)
            return Marshal.QueryInterface(_associations, interfaceId, out found);

        object? asked = service == View && _folder is not null ? new FolderView(_folder)
            : service == TopLevelBrowser ? new Browser(_isDesktop)
            : null;

        found = 0;
        return asked is null ? ComCalls.NoInterface : ComCalls.Give(asked, interfaceId, out found);
    }

    /// <summary>The site of the classic menu tells its window, that of the modern one does not.</summary>
    public CustomQueryInterfaceResult GetInterface(ref Guid iid, out nint ppv)
    {
        ppv = 0;
        return iid == typeof(IOleWindow).GUID && _window is null && !RefusesWindow ? CustomQueryInterfaceResult.Failed : CustomQueryInterfaceResult.NotHandled;
    }

    public int GetWindow(out nint window)
    {
        window = _window ?? 0;
        return RefusesWindow ? ComCalls.NotImplemented : ComCalls.Ok;
    }

    public int ContextSensitiveHelp(int isEntered) => ComCalls.NotImplemented;

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetDesktopWindow();

    [GeneratedComClass]
    internal sealed partial class Browser(bool isDesktop) : IOleWindow
    {
        public int GetWindow(out nint window)
        {
            window = isDesktop ? FindWindowW("Progman", null) : GetDesktopWindow();
            return ComCalls.Ok;
        }

        public int ContextSensitiveHelp(int isEntered) => ComCalls.NotImplemented;

        [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static partial nint FindWindowW(string className, string? title);
    }

    [GeneratedComClass]
    internal sealed partial class FolderView(Func<nint> folder) : IFolderView
    {
        public int GetCurrentViewMode(nint mode) => ComCalls.NotImplemented;

        public int SetCurrentViewMode(uint mode) => ComCalls.NotImplemented;

        public int GetFolder(in Guid interfaceId, out nint found)
        {
            found = 0;
            var item = folder();
            try
            {
                return item == 0 ? ComCalls.Failed : Marshal.QueryInterface(item, interfaceId, out found);
            }
            finally
            {
                if (item != 0)
                    Marshal.Release(item);
            }
        }

        public int Item(int index, nint item) => ComCalls.NotImplemented;

        public int ItemCount(uint kinds, nint count) => ComCalls.NotImplemented;

        public int Items(uint kinds, in Guid interfaceId, nint items) => ComCalls.NotImplemented;

        public int GetSelectionMarkedItem(nint index) => ComCalls.NotImplemented;

        public int GetFocusedItem(nint index) => ComCalls.NotImplemented;

        public int GetItemPosition(nint item, nint point) => ComCalls.NotImplemented;

        public int GetSpacing(nint point) => ComCalls.NotImplemented;

        public int GetDefaultSpacing(nint point) => ComCalls.NotImplemented;

        public int GetAutoArrange() => ComCalls.False;

        public int SelectItem(int index, uint how) => ComCalls.NotImplemented;

        public int SelectAndPositionItems(uint count, nint items, nint points, uint how) => ComCalls.NotImplemented;
    }
}
