using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Desktop.Items;

using IconSource = WinContextMenuEditor.Domain.IconSource;

namespace WinContextMenuEditor.Desktop.Commands;

/// <param name="Description">Tells apart what has the same title.</param>
internal sealed record Choice(object Value, string Title, string Description, IconSource? Icon);

internal sealed partial class ChoiceRow(Choice choice) : ObservableObject
{
    public Choice Choice => choice;

    public string Title => choice.Title;

    public string Description => choice.Description;

    public ImageSource? Icon { get; set => Set(ref field, value); }
}

/// <param name="ListName">What a screen reader calls the list.</param>
/// <param name="FilterName">And the box above it.</param>
internal sealed record ChoiceTexts(string Title, string Hint, string FilterName, string ListName, string Answer);

/// <summary>Lets the user choose one of many: a command of Windows, or an app.</summary>
internal sealed partial class ChoiceDialog
{
    private const int IconSize = 16;
    private const double WidestBody = 460;
    private const double RoomBesideBody = 80;

    private readonly List<ChoiceRow> _rows;
    private readonly IconImages _icons;

    public ChoiceDialog(ChoiceTexts texts, IEnumerable<Choice> choices, IconImages icons)
    {
        (_rows, _icons) = ([.. choices.Select(choice => new ChoiceRow(choice))], icons);
        InitializeComponent();

        (Title, PrimaryButtonText, CloseButtonText, HintText.Text) = (texts.Title, texts.Answer, UiText.Cancel, texts.Hint);
        AutomationProperties.SetName(FilterBox, texts.FilterName);
        AutomationProperties.SetName(List, texts.ListName);
        List.ItemsSource = _rows;
    }

    public object? Chosen => (List.SelectedItem as ChoiceRow)?.Choice.Value;

    /// <summary>The list has lines of every length, and the dialog must not change its width with each letter of the filter.</summary>
    private void OnSizeChanged(object sender, SizeChangedEventArgs e) => Body.Width = Math.Min(WidestBody, XamlRoot.Size.Width - RoomBesideBody);

    private void OnFilterChanged(object sender, TextChangedEventArgs e)
    {
        var query = SearchQuery.Parse(FilterBox.Text);
        List.ItemsSource = _rows.FindAll(row => query is null || query.Matches(row.Title, row.Description));
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e) => IsPrimaryButtonEnabled = Chosen is not null;

    private async void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.InRecycleQueue || args.Item is not ChoiceRow row)
            return;

        AutomationProperties.SetName(args.ItemContainer, $"{row.Title}, {row.Description}");
        if (row is { Icon: null, Choice.Icon: { } source })
            row.Icon = await _icons.LoadAsync(source, (int)Math.Round(IconSize * (XamlRoot?.RasterizationScale ?? 1)), ActualTheme is ElementTheme.Light);
    }
}
