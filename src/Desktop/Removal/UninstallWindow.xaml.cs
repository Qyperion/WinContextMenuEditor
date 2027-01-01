using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Removal;
using WinContextMenuEditor.Application.Settings;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Infrastructure.Windows;

using Windows.Graphics;

using WinRT;

namespace WinContextMenuEditor.Desktop.Removal;

/// <summary>What Windows starts to remove the app. It runs as the user, so what goes is theirs even when another account gives the
/// rights for the rest; then the uninstaller takes the files away.</summary>
internal sealed partial class UninstallWindow
{
    private static readonly SizeInt32 StartSize = new(560, 560);
    private static readonly SizeInt32 SmallestSize = new(400, 360);

    private readonly OwnData _data;
    private readonly IMenuPackage _package;
    private readonly IWatchIcon _icon;
    private readonly Uninstaller _uninstaller;

    private bool _isAtWork;
    private bool _isCleanedUp;

    public UninstallWindow(OwnData data, IMenuPackage package, IWatchIcon icon, Uninstaller uninstaller, AppTheme theme)
    {
        (_data, _package, _icon, _uninstaller) = (data, package, icon, uninstaller);
        InitializeComponent();
        Back.Data = data;
        Back.ReadyChanged += (_, _) => UninstallButton.IsEnabled = Back.IsReady && !_isAtWork;

        (Title, Root.Language) = (UiText.AppName, UiText.Language);
        Root.RequestedTheme = theme switch
        {
            AppTheme.Light => ElementTheme.Light,
            AppTheme.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        AppWindow.TitleBar.PreferredTheme = theme switch
        {
            AppTheme.Light => TitleBarTheme.Light,
            AppTheme.Dark => TitleBarTheme.Dark,
            _ => TitleBarTheme.UseDefaultAppMode,
        };
        WindowIcon.Set(AppWindow);
        SetSizes();

        // Closed in the middle of the work, it would leave half of it.
        AppWindow.Closing += (_, args) => args.Cancel = _isAtWork;
        Root.Loaded += (_, _) => KeepButton.Focus(FocusState.Programmatic);

        // Windows has started it with these rights, and it could not be started without them. See QuietRemoval.
        if (Privileges.AreRaised)
        {
            DataBox.IsEnabled = Back.IsAllowed = false;
            Tell(InfoBarSeverity.Informational, UiText.DataStays, UiText.DataStaysAtUninstallHint);
        }
    }

    /// <summary>Shows it before the settings of Windows, where the user has pressed the button.</summary>
    public void Open()
    {
        Activate();
        SetForegroundWindow(Win32Interop.GetWindowFromWindowId(AppWindow.Id));
    }

    [DynamicWindowsRuntimeCast(typeof(OverlappedPresenter))]
    private void SetSizes()
    {
        var scale = GetDpiForWindow(Win32Interop.GetWindowFromWindowId(AppWindow.Id)) / 96d;
        AppWindow.Resize(Scaled(StartSize));
        if (AppWindow.Presenter is OverlappedPresenter presenter)
            (presenter.PreferredMinimumWidth, presenter.PreferredMinimumHeight) = (Scaled(SmallestSize).Width, Scaled(SmallestSize).Height);

        SizeInt32 Scaled(SizeInt32 size) => new((int)(size.Width * scale), (int)(size.Height * scale));
    }

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetDpiForWindow(nint window);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    private async void OnDataClick(object sender, RoutedEventArgs e)
    {
        DataPart.Visibility = DataBox.IsChecked is true ? Visibility.Visible : Visibility.Collapsed;
        if (DataBox.IsChecked is true && Data.Plan is null)
            await WorkAsync(() => Data.ReadAsync(_data));
    }

    private async void OnUninstallClick(object sender, RoutedEventArgs e) => await WorkAsync(async () =>
    {
        if (await Task.Run(OtherWindows.AreOpen))
        {
            Tell(InfoBarSeverity.Warning, UiText.NothingChanged, UiText.OtherWindowIsOpen);
            return;
        }

        if (Back.Wanted is { } back)
        {
            if (!await BringBackAsync(back))
                return;

            // The menus have more in them now than when the list was made.
            if (DataBox.IsChecked is true)
                await Data.ReadAsync(_data);
        }

        if (DataBox.IsChecked is true)
        {
            if (Data.Plan is not { } plan)
            {
                // The menus could not be read. The user sees what goes before they say it again.
                await Data.ReadAsync(_data);
                return;
            }

            try
            {
                await Task.Run(() => _data.Remove(plan));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // The menus may be written already. The next try is for what is left, and so is the list.
                await Data.ReadAsync(_data);
                throw;
            }

            // Should the uninstaller not start, there is nothing left to choose.
            DataBox.IsChecked = DataBox.IsEnabled = false;
            DataPart.Visibility = Visibility.Collapsed;
        }
        else
        {
            await Task.Run(_package.Remove);
            await Task.Run(_icon.Remove);
        }

        _isCleanedUp = true;
        await Task.Run(() => _uninstaller.Start(isQuiet: false));
        _isAtWork = false;
        Close();
    });

    /// <returns>False when not all of it came back: the user was told, and the history stays for the rest.</returns>
    private async Task<bool> BringBackAsync(SeveralPlan back)
    {
        var outcome = await Task.Run(() => _data.BringBack(back, _ => { }));
        if (RemovalActions.WhyNotAll(outcome) is not { } trouble)
        {
            // Should something fail after this, there is nothing left to bring back.
            Back.End();
            return true;
        }

        await Back.ReadAgainAsync();
        Tell(trouble.Severity, trouble.Title, trouble.Message);
        return false;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => Close();

    private async Task WorkAsync(Func<Task> work)
    {
        if (_isAtWork)
            return;

        (_isAtWork, WorkRing.IsActive, ErrorBar.IsOpen) = (true, true, false);
        UninstallButton.IsEnabled = KeepButton.IsEnabled = false;
        try
        {
            await work();
        }
        catch (HelperException) when (_isCleanedUp)
        {
            Tell(InfoBarSeverity.Warning, UiText.AppStays, UiText.AppStaysHint);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            var notice = ChangeActions.NoticeOf(exception);
            Tell(notice.Severity, notice.Title, notice.Message);
        }
        finally
        {
            (_isAtWork, WorkRing.IsActive) = (false, false);
            (UninstallButton.IsEnabled, KeepButton.IsEnabled) = (Back.IsReady, true);
        }
    }

    private void Tell(InfoBarSeverity severity, string title, string message) =>
        (ErrorBar.Severity, ErrorBar.Title, ErrorBar.Message, ErrorBar.IsOpen) = (severity, title, message, true);
}
