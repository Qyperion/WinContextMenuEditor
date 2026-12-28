using WinContextMenuEditor.Desktop.News;
using WinContextMenuEditor.Desktop.Removal;
using WinContextMenuEditor.Desktop.Watching;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.Infrastructure.Windows.Watching;

namespace WinContextMenuEditor.Desktop;

/// <summary>The app is a window, or the icon in the notification area. The icon runs for as long as the user is signed in, so it does without
/// WinUI, which alone takes many times the memory of all the rest.</summary>
internal static class Program
{
    /// <summary>What others tell the window of the app; null for a start that does its work without it.</summary>
    public static WindowCalls? Calls { get; private set; }

    [STAThread]
    private static int Main(string[] arguments)
    {
        switch (arguments)
        {
            // What an administrator starts, such as an update, may hand its rights on. No part of the app that stays runs with them: the icon is
            // back with the next sign-in.
            case [WatchIcon.Argument]:
                return Privileges.AreRaised ? 0 : IconProgram.Run();
            // These two are for the installer and the uninstaller.
            case [WatchIcon.EndArgument]:
                return EndIcons();
            case [QuietRemoval.EntriesOnly]:
                WatchIcon.OfThisApp.RemoveForAll();
                return 0;
            // The settings of Windows ask for the rights before they start it, and with them it leaves the data of the user alone: see QuietRemoval. The
            // uninstaller asks for them itself.
            case [QuietRemoval.Uninstall] when Uninstaller.OfThisApp.IsThere && DesktopUser.Start(Environment.ProcessPath!, $"{QuietRemoval.Uninstall} {QuietRemoval.AsUser}"):
                return 0;
        }

        if (OpensWindow(arguments))
        {
            // The window that is there has come to the front.
            Calls = WindowCalls.Open(arguments is [NewsActions.Argument] ? WindowCall.ShowNews : WindowCall.Show);
            if (Calls is null)
                return 0;
        }

        XamlGeneratedProgram.XamlGeneratedMain();
        return Environment.ExitCode;
    }

    /// <summary>False for what is started to do something else, with a window of its own or without any.</summary>
    private static bool OpensWindow(string[] arguments) => arguments switch
    {
        [HelperCheck.Argument] or [QuietRemoval.PackageOnly] => false,
        [QuietRemoval.Uninstall, ..] => !Uninstaller.OfThisApp.IsThere, // see App
        _ => true,
    };

    private static int EndIcons()
    {
        try
        {
            WatchIcon.OfThisApp.End();
            if (Environment.IsPrivilegedProcess)
                WatchIcon.OfThisApp.EndOfOthers();
            return 0;
        }
        catch (IOException)
        {
            return 1;
        }
    }
}
