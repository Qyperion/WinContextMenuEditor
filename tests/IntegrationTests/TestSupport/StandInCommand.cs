using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

using WinContextMenuEditor.Infrastructure.Windows.Com;

namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>A class that gives a command its text, and writes down what it is asked.</summary>
[GeneratedComClass]
internal sealed partial class StandInCommand : IExplorerCommand, IInitializeCommand, IObjectWithSite
{
    public const string Text = "Named by code";

    private const uint OpensSubmenu = 1; // ECF_HASSUBCOMMANDS

    private readonly List<string> _asked = [];
    private uint _flags = OpensSubmenu;

    /// <param name="isSubmenu">False for one that does something itself.</param>
    /// <returns>What it was asked while the action ran.</returns>
    public static List<string> Of(Guid classId, Action action, bool isSubmenu = true)
    {
        var command = new StandInCommand { _flags = isSubmenu ? OpensSubmenu : 0 };
        StandIn.For(classId, command, action);
        return command._asked;
    }

    public int SetSite(nint site) => Note(StandIn.SiteOf(site));

    public int GetSite(in Guid interfaceId, out nint site)
    {
        site = 0;
        return ComCalls.Failed;
    }

    public int Initialize(nint name, nint values) => Note($"it is '{Marshal.PtrToStringUni(name)}', whose key is {Word(values)}");

    public int GetFlags(out uint flags)
    {
        flags = _flags;
        return Note("flags");
    }

    public int GetTitle(nint items, out nint title)
    {
        title = ComCalls.Text(Text);
        return Note($"text, items {Word(items)}");
    }

    public int GetIcon(nint items, out nint icon)
    {
        icon = 0;
        Note($"icon, items {Word(items)}");
        return ComCalls.NotImplemented;
    }

    public int GetState(nint items, int mayBeSlow, out uint state)
    {
        state = 0;
        return Note($"state, items {Word(items)}, may be slow: {mayBeSlow}");
    }

    public int EnumSubCommands(out nint commands)
    {
        commands = 0;
        Note("entries");
        return ComCalls.NotImplemented;
    }

    public int GetToolTip(nint items, out nint text)
    {
        text = 0;
        return ComCalls.NotImplemented;
    }

    public int GetCanonicalName(out Guid name)
    {
        name = Guid.Empty;
        return ComCalls.NotImplemented;
    }

    public int Invoke(nint items, nint context) => Note("start");

    private int Note(string asked)
    {
        _asked.Add(asked);
        return ComCalls.Ok;
    }

    private static string Word(nint pointer) => pointer == 0 ? "none" : "there";
}
