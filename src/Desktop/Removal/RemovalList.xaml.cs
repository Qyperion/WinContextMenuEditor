using Microsoft.UI.Xaml;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Removal;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Removal;

/// <summary>Shows what goes from the menus with the data of the app, and lets the user leave what is there for others too.</summary>
internal sealed partial class RemovalList
{
    private ChangePlan? _whole;
    private ChangePlan? _ofUser;

    public RemovalList() => InitializeComponent();

    /// <summary>What the user wants to be deleted; null as long as the menus are read, or when they cannot be.</summary>
    public ChangePlan? Plan => IsOfAllUsers ? _whole : _ofUser;

    /// <summary>False when the user leaves what is there for others too.</summary>
    public bool IsOfAllUsers => AllUsersBox.IsChecked is true;

    /// <param name="noteOnRights">What to say when the rights of an administrator are needed; null for nothing.</param>
    /// <exception cref="UnauthorizedAccessException"/>
    public async Task ReadAsync(OwnData data, string? noteOnRights = null)
    {
        (_whole, _ofUser) = (null, null);
        NoteText.Text = noteOnRights ?? "";
        ReadingBar.Visibility = Visibility.Visible;
        try
        {
            (_whole, _ofUser) = await Task.Run(() => (data.Plan(ofAllUsers: true), data.Plan(ofAllUsers: false)));
        }
        finally
        {
            ReadingBar.Visibility = Visibility.Collapsed;
        }

        var others = _whole.Items.Count(item => item.IsOfAllUsers);
        AllUsersBox.Content = UiText.RemoveForAllUsers(others);
        AllUsersBox.Visibility = _whole.NeedsAdministrator ? Visibility.Visible : Visibility.Collapsed;
        Show();
    }

    private void Show()
    {
        if (Plan is not { } plan)
            return;

        NoteText.Visibility = plan.NeedsAdministrator && NoteText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        CountText.Text = plan.Items.Count == 0 ? UiText.NothingInMenus : UiText.RemovedFromMenus(plan.Items.Count);
        List.Lines = [.. plan.Items.Select(LineOf), .. plan.Writes.Any(write => write is RightsWrite) ? [new StepLine(UiText.OrderLetGo, "", "")] : Array.Empty<StepLine>()];
    }

    private static StepLine LineOf(MenuItem item) => new(
        item.Name, item is NewFileItem { Extension: var extension } ? $"{UiText.NewFiles} › {extension}" : Wording.PlacesOf(item, isWhole: true), item.IsOfAllUsers ? UiText.ScopeAllUsers : "");

    private void OnAllUsersClick(object sender, RoutedEventArgs e) => Show();
}
