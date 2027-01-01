using Microsoft.UI.Xaml;

using System.Globalization;

using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Changes;

namespace WinContextMenuEditor.Desktop.Changes;

/// <summary>Shows which changes are about to be undone together, and which stay and why. The user may leave those for all users: not everybody can give the rights for them.</summary>
internal sealed partial class UndoList
{
    private SeveralPlan? _whole;
    private SeveralPlan? _ofUser;
    private MenuArrangement? _arrangement;

    public UndoList() => InitializeComponent();

    public event EventHandler? PlanChanged;

    /// <summary>What the user wants to be undone; null while that is looked for, and when it cannot be told.</summary>
    public SeveralPlan? Plan => AllUsersBox.IsChecked is true ? _whole : _ofUser;

    /// <param name="plan">Plans it with what is for all users, or without. Not called on the thread of the window.</param>
    /// <param name="noteOnRights">What to say when the rights of an administrator are needed; null for nothing.</param>
    /// <exception cref="UnauthorizedAccessException"/>
    public async Task ReadAsync(Func<bool, SeveralPlan> plan, MenuArrangement? arrangement, string? noteOnRights = null)
    {
        (_whole, _ofUser, _arrangement) = (null, null, arrangement);
        NoteText.Text = noteOnRights ?? "";
        ReadingBar.Visibility = Visibility.Visible;
        try
        {
            _whole = await Task.Run(() => plan(true));
            _ofUser = _whole.NeedsAdministrator ? await Task.Run(() => plan(false)) : _whole;
        }
        finally
        {
            ReadingBar.Visibility = Visibility.Collapsed;
        }

        AllUsersBox.Content = UiText.UndoForAllUsers(_whole.Changes.Count(change => change.Writes.NeedAdministrator));
        AllUsersBox.Visibility = _whole.NeedsAdministrator ? Visibility.Visible : Visibility.Collapsed;
        Show();
    }

    private void Show()
    {
        if (Plan is not { } plan)
            return;

        NoteText.Visibility = plan.NeedsAdministrator && NoteText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        CountText.Text = plan.Changes.Count == 0 ? UiText.NothingToUndo : UiText.ChangesToUndo(plan.Changes.Count);
        List.Lines = [.. plan.Changes.Select(change => LineOf(change, change.Writes.NeedAdministrator ? UiText.ScopeAllUsers : ""))];
        LeftText.Text = UiText.ChangesThatStay(plan.Left.Count);
        LeftText.Visibility = plan.Left.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        LeftList.Lines = [.. plan.Left.Select(left => LineOf(left.Change, ChangeWording.Of(left.Because)))];
        PlanChanged?.Invoke(this, EventArgs.Empty);
    }

    private StepLine LineOf(Change change, string detail) => new(
        ChangeWording.Of(change, _arrangement), string.Join(" · ", new[] { ChangeWording.NamesOf(change), change.Time.LocalDateTime.ToString("g", CultureInfo.CurrentCulture) }.Where(text => text.Length > 0)), detail);

    private void OnAllUsersClick(object sender, RoutedEventArgs e) => Show();
}
