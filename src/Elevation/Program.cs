using System.Globalization;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.Infrastructure.Windows.Elevation;

namespace WinContextMenuEditor.Elevation;

/// <summary>Writes to the menus of all users for the window, which has no rights to. It is started by the window with the id of
/// its process and the id of the pipe to talk through, and ends with it.</summary>
/// <remarks>This process is where the rights of the app begin, so it takes nothing on trust: neither who started it, nor who
/// opens the pipe, nor what comes through it.</remarks>
internal static class Program
{
    private static readonly TimeSpan TimeToConnect = TimeSpan.FromSeconds(30);

    private static int Main(string[] arguments) => (int)Run(arguments);

    internal static HelperExit Run(string[] arguments)
    {
        if (arguments is not [var window, var pipe]
            || !int.TryParse(window, NumberStyles.None, CultureInfo.InvariantCulture, out var windowId)
            || !Guid.TryParseExact(pipe, "N", out var pipeId))
        {
            return HelperExit.BadArguments;
        }

        using var process = WindowProcess.Open(windowId);
        if (process is null || !process.IsOfThisApp)
            return HelperExit.ForeignWindow;

        if (WindowsRegistryEditor.PastRights() is not { } registry)
            return HelperExit.NoRights;

        var working = new Lock();
        EndRequests.Listen(() =>
        {
            working.Enter();
            Environment.Exit((int)HelperExit.WindowClosed);
        });
        return new HelperServer(new RequestHandler(registry, new ChangeWriter(registry)), working).Run(HelperProtocol.PipeName(pipeId), process.Id, process.User, TimeToConnect);
    }
}
