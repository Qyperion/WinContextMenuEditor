using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

using WinContextMenuEditor.Desktop.Changes;

namespace WinContextMenuEditor.Desktop.Arranging;

/// <summary>Where the modern menu has some commands, for the user to choose. Not there where there is nothing to choose.</summary>
internal sealed partial class PlaceChoice
{
    private const int MainMenu = 0;
    private const int AppExtensions = 1;

    private PlacedCommands? _commands;
    private ChangeActions? _changes;

    public PlaceChoice()
    {
        InitializeComponent();
        PlaceBox.Items.Add(UiText.InMainMenu);
        PlaceBox.Items.Add(UiText.UnderAppExtensions);
    }

    /// <summary>The user has chosen another place. Whatever came of it, the page shows what there is now.</summary>
    public event EventHandler? Changed;

    /// <param name="commands">Null for nothing to choose.</param>
    public void Show(PlacedCommands? commands, ChangeActions changes)
    {
        (_commands, _changes) = (commands, changes);
        Visibility = commands is null ? Visibility.Collapsed : Visibility.Visible;
        if (commands is null)
            return;

        PlaceBox.SelectedIndex = commands.IsInMainMenu ? MainMenu : AppExtensions;
        PlaceBox.IsEnabled = commands.CanBeMoved;
        HintText.Text = commands.Hint;
        HintText.Visibility = commands.Hint.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetHelpText(PlaceBox, commands.Hint);
        (ProblemText.Text, ProblemBar.IsOpen) = (commands.Problem, commands.Problem.Length > 0);

        // The box is passed over by the keyboard then, and with it the reason.
        AutomationProperties.SetHelpText(SettingsLink, commands.CanBeMoved ? "" : UiText.PlaceOnlyInWindows);
        SettingsLink.Visibility = commands.CanBeMoved ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void OnPlaceChanged(object sender, SelectionChangedEventArgs e)
    {
        var isInMainMenu = PlaceBox.SelectedIndex == MainMenu;
        if (_commands is not { } commands || isInMainMenu == commands.IsInMainMenu)
            return;

        _commands = commands with { IsInMainMenu = isInMainMenu };
        await commands.Move(isInMainMenu);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private async void OnPutRightClick(object sender, RoutedEventArgs e)
    {
        if (_commands is not { } commands)
            return;

        await commands.PutRight();
        Changed?.Invoke(this, EventArgs.Empty);

        // The button that was pressed is gone.
        PlaceBox.Focus(FocusState.Programmatic);
    }

    private async void OnMenuSettingsClick(object sender, RoutedEventArgs e)
    {
        if (_changes is not null)
            await _changes.AppExtensionsSettings.Run();
    }
}
