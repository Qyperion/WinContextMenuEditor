using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

using System.Collections.ObjectModel;

using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Desktop.Items;

using WinRT;

namespace WinContextMenuEditor.Desktop.Arranging;

/// <summary>What is wrong with a switch.</summary>
internal sealed record ArrangeProblem(MenuSwitch Option, string Name, string Text)
{
    /// <summary>Several of them have the same button.</summary>
    public string ActionName => UiText.PutRight(Name);
}

/// <summary>How the modern menu is arranged. Not there where Windows has no menu that can be arranged.</summary>
internal sealed partial class ArrangeCard
{
    private readonly ObservableCollection<ArrangeProblem> _problems = [];
    private ChangeActions? _changes;

    public ArrangeCard()
    {
        InitializeComponent();
        Problems.ItemsSource = _problems;
        ProtectedText.Text = UiText.OnlyInWindows;
    }

    /// <summary>The user has moved a switch. Whatever came of it, the page shows what there is now.</summary>
    public event EventHandler? Changed;

    private List<ArrangeRow> Rows { get; } = [.. MenuSwitch.OfMenu.Select(option => new ArrangeRow(option))];

    /// <param name="isNeverSeen">True when a right-click opens the classic menu instead.</param>
    public void Show(MenuArrangement? arrangement, ChangeActions changes, bool isNeverSeen)
    {
        _changes = changes;
        Visibility = arrangement is null ? Visibility.Collapsed : Visibility.Visible;
        if (arrangement is null)
            return;

        foreach (var (row, state) in Rows.Zip(arrangement.Switches))
            (row.IsOn, row.IsEnabled) = (changes.WantedOf(row.Option) ?? state.IsOn, !arrangement.IsProtected);
        ProtectedPart.Visibility = arrangement.IsProtected ? Visibility.Visible : Visibility.Collapsed;

        // The keyboard passes over switches that cannot be moved, and with them the reason.
        foreach (var part in new UIElement[] { Section, SettingsLink })
            AutomationProperties.SetHelpText(part, arrangement.IsProtected ? UiText.OnlyInWindows : "");
        NotSeenText.Visibility = isNeverSeen ? Visibility.Visible : Visibility.Collapsed;

        // Whichever of them it is, the classic menu opens: here the user looks for the reason. But once they have closed the section they know of it.
        var hasNew = _problems.Renew(ProblemsIn(arrangement, changes));
        Problems.Visibility = _problems.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (hasNew)
            Section.IsExpanded = true;
    }

    /// <summary>None as long as the menus are being read: until then nobody knows what the commands are called, and nothing can be put right.</summary>
    private static List<ArrangeProblem> ProblemsIn(MenuArrangement arrangement, ChangeActions changes) =>
    [
        .. (changes.Catalog?.BrokenIn(arrangement) ?? [])
            .Select(broken => new ArrangeProblem(broken.Switch, broken.Name ?? (broken.Switch.FamilyName is null ? Wording.Of(broken.Switch) : UiText.YourCommands), UiText.ProblemBrokenSwitch(broken.Problem.Detail))),
    ];

    [DynamicWindowsRuntimeCast(typeof(ToggleSwitch))]
    private async void OnToggled(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleSwitch { Tag: ArrangeRow row } button || button.IsOn == row.IsOn || _changes is not { } changes)
            return;

        // Until it is done the switch stays where the user has put it.
        row.IsOn = button.IsOn;
        await changes.SwitchAsync(row.Option, row.IsOn);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    [DynamicWindowsRuntimeCast(typeof(Button))]
    private async void OnPutRightClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ArrangeProblem problem } || _changes is not { } changes)
            return;

        await changes.PutRightAsync(problem.Option);
        Changed?.Invoke(this, EventArgs.Empty);

        // The button that was pressed is gone.
        Section.Focus(FocusState.Programmatic);
    }

    private async void OnMenuSettingsClick(object sender, RoutedEventArgs e)
    {
        if (_changes is not null)
            await _changes.MenuSettings.Run();
    }
}
