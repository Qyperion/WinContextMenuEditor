using System.ComponentModel;
using System.Diagnostics;

using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>The program that the installer leaves beside the app to take it away again. A copy that was not installed has none.</summary>
public sealed class Uninstaller(string folder)
{
    /// <summary>Tells it that the app has cleaned up for the user. It waits for the app to end.</summary>
    private const string FromApp = "/FROMAPP=1";

    private const int CancelledByUser = 1223;

    public static Uninstaller OfThisApp { get; } = new(AppContext.BaseDirectory);

    /// <summary>True when the app was installed.</summary>
    public bool IsThere => File.Exists(Program);

    private string Program => Path.Combine(folder, "unins000.exe");

    /// <summary>Starts it. The app has to end then: its files are deleted.</summary>
    /// <param name="isQuiet">True to show nothing at all.</param>
    /// <exception cref="HelperException">The user gave no administrator rights, or it could not be started.</exception>
    public void Start(bool isQuiet)
    {
        try
        {
            Process.Start(new ProcessStartInfo(Program, $"{(isQuiet ? "/VERYSILENT" : "/SILENT")} /SUPPRESSMSGBOXES /NORESTART {FromApp}")
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = Environment.SystemDirectory,
            })?.Dispose();
        }
        catch (Win32Exception exception)
        {
            throw new HelperException(exception.NativeErrorCode == CancelledByUser ? HelperFailure.Declined : HelperFailure.Unavailable, exception);
        }
    }
}
