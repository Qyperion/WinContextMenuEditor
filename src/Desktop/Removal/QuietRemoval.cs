using WinContextMenuEditor.Application.Removal;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Infrastructure.Windows;

namespace WinContextMenuEditor.Desktop.Removal;

/// <summary>Removes the app without a window, for programs that manage others, and does the part of the uninstaller that is the app's.</summary>
internal static class QuietRemoval
{
    /// <summary>What Windows starts to uninstall the app.</summary>
    public const string Uninstall = "--uninstall";

    /// <summary>Added to it, asks nothing.</summary>
    public const string Quiet = "--quiet";

    /// <summary>Added to both, removes the user's commands, the history and the settings as well. It takes a process without administrator rights.</summary>
    public const string WithData = "--with-data";

    /// <summary>Added to it when the app starts itself again without the rights of an administrator, so that it does so once and no more.</summary>
    public const string AsUser = "--as-user";

    /// <summary>What the uninstaller starts when it was not started by the app: the package and the icon of the account it runs as go.</summary>
    public const string PackageOnly = "--remove-package";

    /// <summary>What it starts in any case: nothing is to start the app any more when somebody else signs in.</summary>
    public const string EntriesOnly = "--remove-entries";

    private const int Failed = 1;
    private const int InUse = 2;
    private const int HasRights = 3;

    /// <param name="data">Null to leave it.</param>
    /// <param name="package">Goes in any case, as does the icon.</param>
    /// <param name="uninstaller">Null when it waits for this.</param>
    /// <returns>The exit code: 0 when all is done that was asked for.</returns>
    public static int Run(OwnData? data, IMenuPackage package, IWatchIcon icon, Uninstaller? uninstaller)
    {
        // Any program of the user could have put a link to another folder in the place of the one that is deleted.
        if (data is not null && Privileges.AreRaised)
            return HasRights;

        try
        {
            if (uninstaller is not null && OtherWindows.AreOpen())
                return InUse;

            if (data is not null)
            {
                data.Remove(data.Plan(ofAllUsers: true));
            }
            else
            {
                package.Remove();
                icon.Remove();
            }

            uninstaller?.Start(isQuiet: true);
            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failed;
        }
    }
}
