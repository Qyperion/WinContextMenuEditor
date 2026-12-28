using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

using System.Globalization;

using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Changes;

using WinRT;

namespace WinContextMenuEditor.Desktop.Changes;

/// <summary>A change as a line of the history.</summary>
/// <param name="arrangement">See <see cref="ChangeWording.Of(Change, MenuArrangement?)"/>.</param>
internal sealed partial class ChangeRow(Change change, MenuArrangement? arrangement)
{
    private const double UndoneOpacity = 0.55;

    public Change Change => change;

    public string Id => change.Id.ToString();

    public string Title => ChangeWording.Of(change, arrangement);

    public string Description => string.Join(" · ", new[] { change.Time.LocalDateTime.ToString("g", CultureInfo.CurrentCulture), State }.Where(text => text.Length > 0));

    /// <summary>What the items of a change of several are called.</summary>
    public string Names => ChangeWording.NamesOf(change);

    public bool HasNames => Names.Length > 0;

    public string FullName => string.Join(", ", new[] { Title, Names, Description }.Where(text => text.Length > 0));

    public string Glyph => ChangeWording.GlyphOf(change.Kind);

    public double Opacity => IsUndone ? UndoneOpacity : 1;

    public bool NeedsAdministrator => change.Writes.NeedAdministrator;

    public string Scope => NeedsAdministrator ? UiText.NeedsAdministrator : "";

    public bool CanBeUndone => change.CanBeUndone;

    public string Action => IsUndone ? UiText.Redo : UiText.Undo;

    public string ActionName => IsUndone ? UiText.RedoChange(Title) : UiText.UndoChange(Title);

    /// <summary>Taken together only when the line is opened.</summary>
    public List<StepLine> Lines => ChangeWording.LinesOf(change.Writes);

    /// <summary>Older versions called that undone too which cannot be.</summary>
    private bool IsUndone => CanBeUndone && change.State is ChangeState.Undone;

    private string State => change.State switch
    {
        _ when !CanBeUndone => UiText.ChangeStays,
        ChangeState.Undone => UiText.ChangeUndone,
        ChangeState.Started => UiText.ChangeUnfinished,
        _ => "",
    };
}

/// <summary>Everything the app has changed, with a way back from each of it.</summary>
internal sealed partial class HistoryPage
{
    private ChangeActions? _changes;
    private IChangeLog? _log;

    public HistoryPage() => InitializeComponent();

    public void Initialize(ChangeActions changes, IChangeLog log) => (_changes, _log) = (changes, log);

    public async Task ShowAsync()
    {
        if (_log is not { } log)
            return;

        var focused = FocusedChange();
        var history = await Task.Run(log.Read);
        List.ItemsSource = history.Changes.Select(change => new ChangeRow(change, _changes?.Arrangement)).ToList();
        ReturnFocus(history.Changes.Select(change => (Guid?)change.Id).ToList().IndexOf(focused));
        EmptyState.Visibility = history.Changes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UnreadableBar.Title = UiText.HistoryUnreadable(history.Unreadable.Count);
        UnreadableBar.Message = string.Join(Environment.NewLine, history.Unreadable);
        UnreadableBar.IsOpen = history.Unreadable.Count > 0;
    }

    /// <summary>The change whose button has the keyboard.</summary>
    [DynamicWindowsRuntimeCast(typeof(Button))]
    private Guid? FocusedChange() => XamlRoot is not null && FocusManager.GetFocusedElement(XamlRoot) is Button { Tag: ChangeRow row } ? row.Change.Id : null;

    /// <summary>The button is gone with the old list: its place is taken by the line of the same change in the new one.</summary>
    [DynamicWindowsRuntimeCast(typeof(Expander))]
    private void ReturnFocus(int index)
    {
        if (index < 0)
            return;

        List.UpdateLayout();
        if (List.GetOrCreateElement(index) is Expander line)
            line.Focus(FocusState.Programmatic);
    }

    [DynamicWindowsRuntimeCast(typeof(Button))]
    private async void OnReplayClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ChangeRow row } && _changes is not null)
            await _changes.ReplayAsync(row.Change);
    }
}
