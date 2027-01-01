using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.Infrastructure.Windows.Com;

namespace WinContextMenuEditor.ExplorerCommand;

/// <summary>A line of the menu as Explorer asks for it.</summary>
internal abstract class MenuLine
{
    protected const uint Shown = 0; // ECS_ENABLED
    protected const uint LeftOut = 2; // ECS_HIDDEN
    private const uint HasEntries = 1; // ECF_HASSUBCOMMANDS

    private nint _site;

    /// <summary>Where the menu is opened. Explorer gives another one, and to the chosen line itself, before a command is started.</summary>
    internal virtual nint Site => _site;

    /// <summary>True for the empty space of a folder.</summary>
    protected bool IsForSpace { get; set; }

    /// <summary>What the line shows; null when there is nothing to show.</summary>
    protected abstract ModernEntry? EntryFor(nint items);

    public int SetSite(nint site)
    {
        if (site != 0)
            Marshal.AddRef(site);
        if (_site != 0)
            Marshal.Release(_site);
        _site = site;
        return ComCalls.Ok;
    }

    public int GetSite(in Guid interfaceId, out nint site)
    {
        site = 0;
        return _site == 0 ? ComCalls.Failed : Marshal.QueryInterface(_site, interfaceId, out site);
    }

    protected int TitleOf(nint items, out nint title)
    {
        nint text = 0;
        // A menu that asks for the title before it asks whether there is anything gets one.
        var result = ComCalls.Guard(() => (text = ComCalls.Text(EntryFor(items)?.Title ?? "")) == 0 ? ComCalls.Failed : ComCalls.Ok);
        title = text;
        return result;
    }

    protected int IconOf(nint items, out nint icon)
    {
        nint text = 0;
        var result = ComCalls.Guard(() => EntryFor(items)?.IconFor(WindowsTheme.IsDark) is { } path && (text = ComCalls.Text(path)) != 0 ? ComCalls.Ok : ComCalls.NotImplemented);
        icon = text;
        return result;
    }

    protected int StateOf(nint items, out uint state)
    {
        var found = LeftOut;
        // Whatever is wrong with the commands, the menu is shown without them and without a word.
        _ = ComCalls.Guard(() =>
        {
            found = EntryFor(items) is null ? LeftOut : Shown;
            return ComCalls.Ok;
        });
        state = found;
        return ComCalls.Ok;
    }

    protected int FlagsOf(out uint flags)
    {
        var found = 0u;
        _ = ComCalls.Guard(() =>
        {
            found = EntryFor(0) is { Entries.Count: > 0 } ? HasEntries : 0;
            return ComCalls.Ok;
        });
        flags = found;
        return ComCalls.Ok;
    }

    protected int EntriesOf(out nint commands)
    {
        nint made = 0;
        var result = ComCalls.Guard(() => EntryFor(0) is { Entries: { Count: > 0 } entries }
            ? ComCalls.Give(new MenuEntries(entries, 0, this, IsForSpace), typeof(IEnumExplorerCommand).GUID, out made)
            : ComCalls.NotImplemented);
        commands = made;
        return result;
    }

    protected int Start(nint items) => ComCalls.Guard(() =>
    {
        // The menu itself may have looked at a part of what was clicked. The program gets all of it.
        if (EntryFor(items) is { Settings: { } settings } && Clicked.Find(items, Site, isWhole: true, IsForSpace) is { } selection)
            ShellStart.All(Launch.Of(settings, selection), Clicked.WindowOf(Site));

        return ComCalls.Ok;
    });
}

/// <summary>What Explorer makes for a menu: the user's single command for what was clicked, or a submenu with all of them.</summary>
[GeneratedComClass]
internal sealed partial class MenuRoot : MenuLine, IExplorerCommand, IObjectWithSite
{
    private bool _isRead;
    private bool _isAskedForState;
    private bool _isInClassicMenu;
    private ModernEntry? _entry;

    public int GetTitle(nint items, out nint title) => TitleOf(items, out title);

    public int GetIcon(nint items, out nint icon) => IconOf(items, out icon);

    public int GetToolTip(nint items, out nint text)
    {
        text = 0;
        return ComCalls.NotImplemented;
    }

    public int GetCanonicalName(out Guid name)
    {
        name = Domain.OwnPackage.Class;
        return ComCalls.Ok;
    }

    public int GetState(nint items, int mayBeSlow, out uint state)
    {
        // The menu that asks may be another one than before.
        (_isRead, _isAskedForState) = (false, true);
        return StateOf(items, out state);
    }

    public int Invoke(nint items, nint context) => Start(items);

    public int GetFlags(out uint flags) => FlagsOf(out flags);

    public int EnumSubCommands(out nint commands) => EntriesOf(out commands);

    protected override ModernEntry? EntryFor(nint items)
    {
        if (_isRead)
            return _entry;

        _isRead = true;
        _entry = null;
        _isInClassicMenu |= Clicked.IsInClassicMenu(Site, isAskedInItsOrder: !_isAskedForState);
        if (!_isInClassicMenu && Clicked.Find(items, Site, isWhole: false, isSpace: false) is { } selection)
            (_entry, IsForSpace) = (ModernEntries.For(new WindowsRegistry(), selection), selection.IsBackground);
        return _entry;
    }
}

/// <summary>An entry of the submenu.</summary>
/// <remarks>Not every program that shows menus gives a site to the entry that is chosen, so it looks at the one of the submenu. It keeps the submenu and not that site: a reference to
/// a site that nobody takes back would last as long as the process.</remarks>
[GeneratedComClass]
internal sealed partial class MenuEntry : MenuLine, IExplorerCommand, IObjectWithSite
{
    private readonly ModernEntry _entry;
    private readonly MenuLine _submenu;

    public MenuEntry(ModernEntry entry, MenuLine submenu, bool isForSpace) => (_entry, _submenu, IsForSpace) = (entry, submenu, isForSpace);

    internal override nint Site => base.Site is not 0 and var own ? own : _submenu.Site;

    public int GetTitle(nint items, out nint title) => TitleOf(items, out title);

    public int GetIcon(nint items, out nint icon) => IconOf(items, out icon);

    public int GetToolTip(nint items, out nint text)
    {
        text = 0;
        return ComCalls.NotImplemented;
    }

    public int GetCanonicalName(out Guid name)
    {
        name = Guid.Empty;
        return ComCalls.Ok;
    }

    public int GetState(nint items, int mayBeSlow, out uint state) => StateOf(items, out state);

    public int Invoke(nint items, nint context) => Start(items);

    public int GetFlags(out uint flags) => FlagsOf(out flags);

    public int EnumSubCommands(out nint commands)
    {
        commands = 0;
        return ComCalls.NotImplemented;
    }

    protected override ModernEntry? EntryFor(nint items) => _entry;
}

[GeneratedComClass]
internal sealed unsafe partial class MenuEntries(IReadOnlyList<ModernEntry> entries, int next, MenuLine submenu, bool isForSpace) : IEnumExplorerCommand
{
    private int _next = next;

    public int Next(uint count, nint* commands, uint* fetched)
    {
        var given = 0u;
        try
        {
            while (given < count && _next < entries.Count)
            {
                var result = ComCalls.Give(new MenuEntry(entries[_next], submenu, isForSpace), typeof(IExplorerCommand).GUID, out commands[given]);
                if (result != ComCalls.Ok)
                    break;

                _next++;
                given++;
            }
        }
        catch (Exception exception)
        {
            return exception.HResult;
        }
        finally
        {
            if (fetched != null)
                *fetched = given;
        }

        return given == count ? ComCalls.Ok : ComCalls.False;
    }

    public int Skip(uint count)
    {
        _next = (int)Math.Min(entries.Count, _next + count);
        return _next < entries.Count ? ComCalls.Ok : ComCalls.False;
    }

    public int Reset()
    {
        _next = 0;
        return ComCalls.Ok;
    }

    public int Clone(out nint copy)
    {
        nint made = 0;
        var result = ComCalls.Guard(() => ComCalls.Give(new MenuEntries(entries, _next, submenu, isForSpace), typeof(IEnumExplorerCommand).GUID, out made));
        copy = made;
        return result;
    }
}
