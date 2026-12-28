using Microsoft.UI.Xaml;
using Microsoft.Windows.Globalization;

using WinContextMenuEditor.Application.Updates;
using WinContextMenuEditor.Desktop.News;
using WinContextMenuEditor.Desktop.Removal;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.Infrastructure.Windows.Updates;
using WinContextMenuEditor.Infrastructure.Windows.Watching;

namespace WinContextMenuEditor.Desktop;

public sealed partial class App
{
    private Window? _window;

    public App()
    {
        UiText.Speak(SettingsFile.OfUser.Load().Language);

        // The controls of Windows bring their own texts in the user's language: with one that has no translation here, or another one chosen
        // under Settings, the window would speak two languages at once. The texts of the markup follow this too.
        ApplicationLanguages.PrimaryLanguageOverride = UiText.Language;
        InitializeComponent();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        string[] arguments = [.. Environment.GetCommandLineArgs().Skip(1)];
        if (arguments is [HelperCheck.Argument])
        {
            Environment.Exit(await Task.Run(HelperCheck.Run));
            return;
        }

        var parts = new AppParts();
        if (arguments is [QuietRemoval.PackageOnly])
        {
            Environment.Exit(await Task.Run(() => QuietRemoval.Run(data: null, parts.Package, parts.Icon, uninstaller: null)));
            return;
        }

        // Without an uninstaller the app is a folder that the user deletes, and what else there is to remove is under Settings.
        if (arguments is [QuietRemoval.Uninstall, ..] && parts.Uninstaller.IsThere)
        {
            if (arguments.Contains(QuietRemoval.Quiet, StringComparer.Ordinal))
            {
                Environment.Exit(await Task.Run(() => QuietRemoval.Run(arguments.Contains(QuietRemoval.WithData, StringComparer.Ordinal) ? parts.OwnData : null, parts.Package, parts.Icon, parts.Uninstaller)));
                return;
            }

            var question = new UninstallWindow(parts.OwnData, parts.Package, parts.Icon, parts.Uninstaller, parts.Settings.Load().Theme);
            _window = question;
            question.Open();
            return;
        }

        var window = new MainWindow(parts, Program.Calls ?? WindowCalls.Again(), new UpdateCheck(new GitHubReleases(new SocketsHttpHandler { UseCookies = false }), typeof(App).Assembly.GetName().Version ?? new Version()));
        _window = window;
        window.Open();
        await window.StartAsync(showsNews: arguments is [NewsActions.Argument]);
    }
}
