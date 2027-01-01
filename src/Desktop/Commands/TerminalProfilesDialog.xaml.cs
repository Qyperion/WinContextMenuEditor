using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Desktop.Items;

using IconSource = WinContextMenuEditor.Domain.IconSource;

namespace WinContextMenuEditor.Desktop.Commands;

/// <param name="description">Which of two terminals has it, and whether a command opens it already; empty for neither.</param>
internal sealed partial class TerminalProfileRow(TerminalEdition edition, TerminalProfile profile, string description, IconSource? source) : ObservableObject
{
    public TerminalEdition Edition => edition;

    public TerminalProfile Profile => profile;

    public string Name => profile.Name;

    public string Description => description;

    public bool HasDescription => description.Length > 0;

    public IconSource? Source => source;

    public ImageSource? Icon { get; set => Set(ref field, value); }
}

/// <summary>Lets the user choose with which profiles the terminal is to open.</summary>
internal sealed partial class TerminalProfilesDialog
{
    private const int IconSize = 16;

    private readonly IconImages _icons;

    /// <param name="editions">The terminals that are there.</param>
    /// <param name="isAdded">Whether a command of the user opens the profile already.</param>
    public TerminalProfilesDialog(IReadOnlyList<TerminalEdition> editions, Func<TerminalEdition, TerminalProfile, bool> isAdded, CommandReader reader, IconImages icons)
    {
        _icons = icons;
        InitializeComponent();

        (Title, PrimaryButtonText, CloseButtonText) = (UiText.TerminalProfilesTitle, UiText.Add, UiText.Cancel);
        HintText.Text = UiText.TerminalProfilesHint(UiText.ReadyMade(ReadyMade.TerminalProfile.Id));
        AutomationProperties.SetName(List, UiText.TerminalProfilesList);

        var hasBoth = editions.Count > 1;
        List<TerminalProfileRow> rows =
        [
            .. editions.SelectMany(edition => edition.Profiles.Select(profile => new TerminalProfileRow(
                edition, profile,
                string.Join(" · ", new[] { hasBoth ? NameOf(edition) : "", isAdded(edition, profile) ? UiText.ProfileIsAdded : "" }.Where(text => text.Length > 0)),
                profile.Picture?.Image ?? reader.FindIcon(profile.Icon.Length > 0 ? profile.Icon : ReadyMade.TerminalProfile.Command.Settings.Icon)))),
        ];
        List.ItemsSource = rows;
        List.Visibility = AdministratorChoice.Visibility = rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        List<string> states = [.. editions.Select(StateOf).Where(text => text.Length > 0)];
        if (rows.Count == 0 && states.Count == 0)
            states.Add(UiText.NoTerminalProfiles);
        StateText.Text = string.Join(Environment.NewLine, states);
        StateText.Visibility = states.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>In the order of the list, and not in that of the clicks.</summary>
    public IReadOnlyList<(TerminalEdition Edition, TerminalProfile Profile)> Chosen =>
        (List.ItemsSource as List<TerminalProfileRow> ?? []).Where(List.SelectedItems.Contains).Select(row => (row.Edition, row.Profile)).ToList();

    public bool AsAdministrator => AdministratorChoice.IsChecked is true;

    private static string NameOf(TerminalEdition edition) => edition.IsPreview ? UiText.TerminalPreviewName : UiText.TerminalName;

    private static string StateOf(TerminalEdition edition) => edition.State switch
    {
        TerminalSettingsState.NeverOpened => UiText.TerminalNeverOpened(NameOf(edition)),
        TerminalSettingsState.Unreadable => UiText.TerminalUnreadable(NameOf(edition)),
        _ => "",
    };

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var count = List.SelectedItems.Count;
        var isTooMuch = count > CommandReader.MostEntries;
        IsPrimaryButtonEnabled = count > 0 && !isTooMuch;
        LimitText.Text = isTooMuch ? UiText.TooManyProfiles(CommandReader.MostEntries, count) : "";
        LimitText.Visibility = isTooMuch ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.InRecycleQueue || args.Item is not TerminalProfileRow row)
            return;

        AutomationProperties.SetName(args.ItemContainer, row.HasDescription ? $"{row.Name}, {row.Description}" : row.Name);
        if (row is { Icon: null, Source: { } source })
            row.Icon = await _icons.LoadAsync(source, (int)Math.Round(IconSize * (XamlRoot?.RasterizationScale ?? 1)), ActualTheme is ElementTheme.Light);
    }
}
