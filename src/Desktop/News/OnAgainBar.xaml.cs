using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.News;

/// <summary>Says that something else has turned on what the user had turned off, and turns all of it off again with one press.</summary>
internal sealed partial class OnAgainBar
{
    private ChangeActions? _changes;
    private IReadOnlyList<MenuItem> _items = [];
    private IReadOnlySet<string> _forAll = new HashSet<string>();

    public OnAgainBar()
    {
        InitializeComponent();
        TurnOffButton.Content = UiText.TurnOffAgain;
        ToolTipService.SetToolTip(Shield, UiText.NeedsAdministrator);
    }

    /// <summary>True while the button has the keyboard.</summary>
    public bool IsFocused => Visibility is Visibility.Visible && TurnOffButton.FocusState is not FocusState.Unfocused;

    public void Initialize(ChangeActions changes) => _changes = changes;

    /// <param name="items">Without any there is nothing to be seen.</param>
    /// <param name="forAll">The ids of those that the user had turned off for all users.</param>
    public void Show(IReadOnlyList<MenuItem> items, IReadOnlySet<string> forAll)
    {
        (_items, _forAll) = (items, forAll);
        Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (items.Count == 0)
            return;

        TitleText.Text = items is [var only] ? UiText.ItemBackTitle(only.Name) : UiText.ItemsBackTitle(items.Count);
        NamesText.Text = items is [_] ? UiText.BackHint : Wording.NamesOf(items.Select(item => item.Name));
        var needsAdministrator = items.Any(item => item.NeedsAdministrator || (forAll.Contains(item.Id) && item.CanBeTurnedOffForAll));
        Shield.Visibility = needsAdministrator ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetHelpText(TurnOffButton, needsAdministrator ? $"{TitleText.Text}. {UiText.NeedsAdministrator}" : TitleText.Text);
    }

    private async void OnClick(object sender, RoutedEventArgs e)
    {
        if (_changes is not null)
            await _changes.TurnOffAgainAsync(_items, _forAll);
    }
}
