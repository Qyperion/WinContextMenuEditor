using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using System.Globalization;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Settings;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Desktop.Arranging;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Desktop.Commands;
using WinContextMenuEditor.Desktop.Removal;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Settings;

/// <summary>A language as a line of the list.</summary>
/// <param name="Tag">Null for that of Windows.</param>
internal sealed partial record LanguageChoice(string? Tag, string Name)
{
    /// <summary>What the box shows, and what a screen reader says.</summary>
    public override string ToString() => Name;
}

internal sealed partial class SettingsPage
{
    private UserPreferences? _preferences;
    private ChangeActions? _changes;
    private MenuPackageActions? _package;
    private IconActions? _icon;
    private UpdateActions? _updates;
    private RemovalActions? _removal;
    private MenuKind? _firstMenu;
    private Func<Task<bool>>? _restart;
    private bool _isClosed;

    public SettingsPage()
    {
        InitializeComponent();

        // The window says the same once: see MainWindow.
        (LostClassicBar.Title, LostClassicText.Text) = (UiText.ClassicMenuLost, UiText.ClassicMenuLostHint);
        (ClassicFirstButton.Content, KeepModernButton.Content, DeveloperLink.Content) = (UiText.OpenClassicMenuFirst, UiText.KeepModernMenu, UiText.OpenDeveloperSettings);
    }

    /// <param name="restart">Starts the app anew, so that what is read only at the start takes effect. False when this window stays.</param>
    public void Initialize(UserPreferences preferences, ChangeActions changes, MenuPackageActions package, IconActions icon, UpdateActions updates, RemovalActions removal, Func<Task<bool>> restart)
    {
        AboutText.Text = UiText.AboutVersion(updates.Version);
        foreach (var choice in UiText.Languages.Select(language => new LanguageChoice(language, NameOf(language))).OrderBy(choice => choice.Name, StringComparer.CurrentCulture).Prepend(new LanguageChoice(Tag: null, UiText.LanguageOfWindows)))
            LanguageBox.Items.Add(choice);
        ShowPreferences();
        (_preferences, _changes, _package, _icon, _updates, _removal, _restart) = (preferences, changes, package, icon, updates, removal, restart);
        preferences.Changed += (_, _) => ShowPreferences();
        ShowUpdate();

        void ShowPreferences()
        {
            (ThemeBox.SelectedIndex, NewsBox.IsChecked, TurnOffBox.IsChecked, TurnOffAgainBox.IsChecked, UpdateBox.IsChecked) =
                ((int)preferences.Current.Theme, !preferences.Current.IgnoresNewItems, preferences.Current.TurnsOffNewItems, preferences.Current.TurnsOffAgain, preferences.Current.ChecksForUpdates);
            LanguageBox.SelectedItem = LanguageBox.Items.OfType<LanguageChoice>().FirstOrDefault(choice => string.Equals(choice.Tag, preferences.Current.Language, StringComparison.OrdinalIgnoreCase)) ?? LanguageBox.Items[0];
            LanguageWaits.Visibility = UiText.LanguageFor(preferences.Current.Language) == UiText.Language ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>What the language calls itself, as the beginning of a line.</summary>
    private static string NameOf(string language)
    {
        var culture = CultureInfo.GetCultureInfo(language);
        var name = culture.IsNeutralCulture ? culture.NativeName : culture.Parent.NativeName;
        return culture.TextInfo.ToUpper(name[0]) + name[1..];
    }

    /// <summary>The window is closed. What is read for the page by then has no controls to be shown in: to touch them ends the app with an error.</summary>
    public void Close() => _isClosed = true;

    /// <summary>Another program may have switched the menu since the page was last seen.</summary>
    public async Task ShowAsync()
    {
        ShowUpdate();
        await ShowIconAsync();
        await ShowFirstMenuAsync();
        await ShowPackageAsync();
    }

    private async Task ShowFirstMenuAsync()
    {
        if (_changes is null)
            return;

        var first = await _changes.FirstMenuAsync();
        if (_isClosed)
            return;

        var isSetByOther = first is { IsSetByStartAllBack: true };
        _firstMenu = first?.Menu;
        FirstMenuBox.SelectedIndex = _firstMenu is { } menu ? (int)menu : -1;
        FirstMenuBox.IsEnabled = _firstMenu is not null && !isSetByOther;
        FirstMenuHint.Visibility = isSetByOther ? Visibility.Collapsed : Visibility.Visible;
        StartAllBackHint.Visibility = isSetByOther ? Visibility.Visible : Visibility.Collapsed;
        LostClassicBar.Visibility = first is { IsClassicLost: true } ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Shows how the modern menu is arranged, and whether the commands of the user are in it.</summary>
    private async Task ShowPackageAsync()
    {
        if (_package is not { } package || _changes is not { } changes)
            return;

        await package.ReadAsync();
        var arrangement = await changes.ArrangementAsync(package.FamilyName);
        if (_isClosed)
            return;

        ArrangePart.Show(arrangement, changes, isNeverSeen: _firstMenu is MenuKind.Classic);
        OwnPlace.Show(PlacedCommands.OfUser(arrangement, changes), changes);

        // That menu asks each time it opens which commands of apps are turned off.
        RestartHint.Visibility = arrangement is null ? Visibility.Visible : Visibility.Collapsed;
        RestartArrangedHint.Visibility = arrangement is null ? Visibility.Collapsed : Visibility.Visible;

        PackageText.Text = arrangement is { OwnCommands.Place: ArrangedPlace.Nowhere } ? PlacedCommands.OwnNotShown(arrangement) : package.StateText;
        PackageButton.Content = package switch
        {
            { IsLetIn: true } => UiText.RemovePackage,
            { State: MenuPackageState.NeedsDeveloperMode } => UiText.OpenDeveloperSettings,
            _ => UiText.RegisterPackage,
        };
        BehindPart.Visibility = package.State is MenuPackageState.Behind ? Visibility.Visible : Visibility.Collapsed;
        PackageButton.Visibility = package.State is MenuPackageState.NotIncluded or MenuPackageState.ForOtherProcessor ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void OnArranged(object? sender, EventArgs e) => await ShowAsync();

    private async Task ShowIconAsync()
    {
        if (_icon is not { } icon)
            return;

        await icon.ReadAsync();
        if (_isClosed)
            return;

        IconBox.IsChecked = TurnOffBox.IsEnabled = TurnOffAgainBox.IsEnabled = icon.State is not WatchIconState.Off;
        NotStartedPart.Visibility = icon.State is WatchIconState.NotStarted ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnIconBoxClick(object sender, RoutedEventArgs e)
    {
        if (_icon is not { } icon)
            return;

        // It takes a moment, and a second press in between would be for what is not there yet.
        IconBox.IsEnabled = false;
        await icon.SwitchAsync(IconBox.IsChecked is true);
        IconBox.IsEnabled = true;
        await ShowIconAsync();
        IconBox.Focus(FocusState.Programmatic);
    }

    private void OnTurnOffBoxClick(object sender, RoutedEventArgs e) =>
        _preferences?.Change(settings => settings with { TurnsOffNewItems = TurnOffBox.IsChecked is true });

    private void OnTurnOffAgainBoxClick(object sender, RoutedEventArgs e) =>
        _preferences?.Change(settings => settings with { TurnsOffAgain = TurnOffAgainBox.IsChecked is true });

    private void OnStartupSettingsClick(object sender, RoutedEventArgs e) => _icon?.OpenStartupSettings();

    private async void OnPackageClick(object sender, RoutedEventArgs e)
    {
        switch (_package)
        {
            case { IsLetIn: true } package:
                await package.RemoveAsync();
                break;
            case { State: MenuPackageState.NeedsDeveloperMode } package:
                package.OpenDeveloperSettings();
                break;
            case { } package:
                await package.RegisterAsync();
                break;
        }

        await ShowPackageAsync();
    }

    private void OnDeveloperSettingsClick(object sender, RoutedEventArgs e) => _package?.OpenDeveloperSettings();

    private void OnThemeChanged(object sender, SelectionChangedEventArgs e) =>
        _preferences?.Change(settings => settings with { Theme = (AppTheme)ThemeBox.SelectedIndex });

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (LanguageBox.SelectedItem is LanguageChoice { Tag: var language })
            _preferences?.Change(settings => settings with { Language = language });
    }

    private async void OnRestartAppClick(object sender, RoutedEventArgs e)
    {
        if (_restart is not { } restart)
            return;

        // It may take a while, and each press would open another window.
        RestartAppButton.IsEnabled = false;
        if (await restart())
            return;

        RestartAppButton.IsEnabled = true;
        RestartAppButton.Focus(FocusState.Programmatic);
    }

    private async void OnFirstMenuChanged(object sender, SelectionChangedEventArgs e)
    {
        var chosen = (MenuKind)FirstMenuBox.SelectedIndex;
        if (_changes is null || _firstMenu is null || chosen == _firstMenu)
            return;

        await OpenFirstAsync(chosen);
    }

    private async void OnClassicFirstClick(object sender, RoutedEventArgs e) => await SettleLostClassicAsync(MenuKind.Classic);

    private async void OnKeepModernClick(object sender, RoutedEventArgs e) => await SettleLostClassicAsync(MenuKind.Modern);

    private async Task SettleLostClassicAsync(MenuKind menu)
    {
        await OpenFirstAsync(menu);

        // The button that was pressed is gone.
        if (!_isClosed && LostClassicBar.Visibility is Visibility.Collapsed)
            FirstMenuBox.Focus(FocusState.Programmatic);
    }

    private async Task OpenFirstAsync(MenuKind menu)
    {
        if (_changes is null)
            return;

        await _changes.OpenFirstAsync(menu);

        // Whatever came of it, the page shows what the registry holds.
        await ShowAsync();
    }

    private void ShowUpdate()
    {
        if (_updates is not { } updates)
            return;

        UpdateText.Text = updates.StateText;
        UpdateButton.Content = updates.HasNewer ? UiText.OpenReleasePage : UiText.CheckForUpdates;
    }

    private async void OnUpdateClick(object sender, RoutedEventArgs e)
    {
        if (_updates is not { } updates)
            return;

        if (updates.HasNewer)
        {
            await updates.OpenPageAsync();
            return;
        }

        var asking = updates.AskAsync();
        ShowUpdate();
        await asking;
        ShowUpdate();
    }

    private void OnNewsBoxClick(object sender, RoutedEventArgs e) =>
        _preferences?.Change(settings => settings with { IgnoresNewItems = NewsBox.IsChecked is not true });

    private void OnUpdateBoxClick(object sender, RoutedEventArgs e) =>
        _preferences?.Change(settings => settings with { ChecksForUpdates = UpdateBox.IsChecked is true });

    private async void OnRemoveClick(object sender, RoutedEventArgs e)
    {
        if (_removal is not null)
            await _removal.RemoveAsync();
    }

    private void OnPageLinkClick(object sender, RoutedEventArgs e) => _updates?.Open(OwnRepository.Page);

    private void OnLicenseLinkClick(object sender, RoutedEventArgs e) => _updates?.Open(FileBesideApp("LICENSE.txt"));

    private void OnNoticesLinkClick(object sender, RoutedEventArgs e) => _updates?.Open(FileBesideApp("THIRD-PARTY-NOTICES.txt"));

    private static Uri FileBesideApp(string name) => new(Path.Combine(AppContext.BaseDirectory, name));

    private async void OnRestartClick(object sender, RoutedEventArgs e)
    {
        if (_changes is not null)
            await _changes.RestartExplorerAsync();
    }
}
