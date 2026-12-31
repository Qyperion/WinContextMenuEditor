using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Desktop.Arranging;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Desktop.Commands;
using WinContextMenuEditor.Desktop.Looks;
using WinContextMenuEditor.Desktop.Special;
using WinContextMenuEditor.Domain;

using WinRT;

namespace WinContextMenuEditor.Desktop.Items;

/// <param name="Open">Opens the key that holds the mark.</param>
internal sealed record MarkLine(string Text, string Place, ItemAction Open)
{
    /// <summary>False when nothing is written anywhere.</summary>
    public bool HasPlace => Place.Length > 0;
}

/// <summary>Everything known of one item, and what can be done with it.</summary>
internal sealed partial class ItemDetails
{
    private const string CopyGlyph = "\uE8C8";
    private const string DoneGlyph = "\uE73E";

    private static readonly TimeSpan DoneTime = TimeSpan.FromSeconds(1.5);

    private ItemActions? _actions;
    private ChangeActions? _changes;
    private bool _asksForTypes;

    public ItemDetails()
    {
        InitializeComponent();
        Entries.LostKeyboard += (_, _) => FocusFirst();
        SwitchedOff.LostKeyboard += (_, _) => FocusFirst();
    }

    public event EventHandler? CloseRequested;

    /// <summary>See <see cref="MeasureBar.Looked"/>.</summary>
    public event EventHandler? Looked;

    public ItemRow? Row { get; private set; }

    public bool HasFocus => VisualTree.HasFocusIn(this);

    private string Maker => Row is null ? "" : string.Join(" · ", new[] { Row.App, Row.Item.Owner.Publisher }.OfType<string>().Distinct(StringComparer.Ordinal));

    /// <summary>The other pages the switch acts on.</summary>
    private string Pages => Row is null ? "" : Wording.PagesOf(Row.Item);

    private bool HasPages => Pages.Length > 0;

    /// <summary>The lock of one that is protected says so already.</summary>
    private bool IsSwitchOfWindows => Row?.Item is SwitchedCommand { Lock: null };

    private string StateHint => Row?.Item.State is MenuItemState.Unknown ? UiText.StateUnknownHint : "";

    private bool HasStateHint => StateHint.Length > 0;

    private List<MarkLine> Marks { get; set; } = [];

    private bool HasMarks => Marks.Count > 0;

    private List<string> Problems { get; set; } = [];

    private bool HasProblems => Problems.Count > 0;

    private List<ItemField> Facts { get; set; } = [];

    private List<ItemField> Fields { get; set; } = [];

    private List<ItemAction> Actions { get; set; } = [];

    /// <summary>The lists whose lines have a button, with what tells one line from the others.</summary>
    private (ItemsControl List, List<string> Lines)[] Buttons =>
        [(MarkList, Marks.ConvertAll(mark => mark.Place)), (FieldList, Fields.ConvertAll(fact => fact.Label)), (ActionList, Actions.ConvertAll(action => action.Text))];

    /// <param name="asksForTypes">See <see cref="ChangeActions.SwitchAsync(MenuItem, bool, bool)"/>.</param>
    public void Show(ItemRow row, ItemActions actions, ChangeActions changes, ICommandPages pages, SpecialMenus special, bool asksForTypes)
    {
        _asksForTypes = asksForTypes;
        // Read anew, they must not slip away from under the keyboard.
        var staysInPlace = Row?.Item.IsSameAs(row.Item) is true && HasFocus;
        var focused = staysInPlace ? FocusedLine() : null;
        (Row, _actions, _changes) = (row, actions, changes);
        Marks = [.. row.Item.DisableMarks.Select(mark => new MarkLine(Wording.Of(mark), Wording.PlaceOf(mark), actions.OpenRegistryEditor(mark.Key)))];
        // What is wrong with the place is said beside it, with a way to put that right.
        Problems = [.. Wording.WarningsOf(row.Item with { Problems = row.Item.Problems.Where(problem => problem.Kind is not ReadProblemKind.BrokenPlace).ToList() })];
        Facts =
        [
            new ItemField(UiText.FactKind, Wording.KindOf(row.Item)),
            .. row.Item.Places.Count > 0 ? [new ItemField(UiText.FactPlaces, Wording.PlacesOf(row.Item, isWhole: true))] : Array.Empty<ItemField>(),
            new ItemField(UiText.FactScope, Wording.ScopeOf(row.Item)),
            .. pages.WhyNotModern(row.Item) is { } reason ? [new ItemField(UiText.ModernMenu, reason)] : Array.Empty<ItemField>(),
            .. row.Item.AsAdministrator ? [new ItemField(UiText.FactRights, UiText.RunsAsAdministrator)] : Array.Empty<ItemField>(),
        ];
        Fields = ItemActions.FieldsOf(row.Item);
        Actions = [.. pages.For(row.Item), .. special.For(row.Item), .. actions.For(row.Item), .. changes.For(row.Item)];

        Entries.Show(row.Item, changes);
        PlacePart.Show(PlacedCommands.With(row.Item, changes), changes);
        Bindings.Update();
        _ = Elsewhere.ShowAsync(row.Item, asksForTypes ? changes : null);
        _ = SwitchedOff.ShowAsync(row.Item, changes);
        _ = Signature.ShowAsync(row.Item, actions.Signatures);
        if (!staysInPlace)
            Scroller.ChangeView(horizontalOffset: null, verticalOffset: 0, zoomFactor: null, disableAnimation: true);
        if (focused is var (list, line))
            ReturnFocus(list, line);
    }

    /// <summary>The line whose button has the keyboard.</summary>
    [DynamicWindowsRuntimeCast(typeof(ContentPresenter))]
    private (ItemsControl List, string Line)? FocusedLine()
    {
        foreach (var (list, lines) in Buttons)
        {
            var index = Enumerable.Range(0, lines.Count).FirstOrDefault(index => list.ContainerFromIndex(index) is ContentPresenter line && VisualTree.HasFocusIn(line), -1);
            if (index >= 0)
                return (list, lines[index]);
        }

        return null;
    }

    /// <summary>The button with the keyboard is gone with the old lines: its place is taken by the same one among the new, if it is there.</summary>
    private void ReturnFocus(ItemsControl list, string line)
    {
        list.UpdateLayout();
        var index = Buttons.Single(buttons => buttons.List == list).Lines.IndexOf(line);
        if (index < 0 || list.ContainerFromIndex(index) is not { } container || VisualTree.FindIn<Button>(container)?.Focus(FocusState.Programmatic) is not true)
            FocusFirst();
    }

    /// <param name="question">What the code behind the item can be asked; null when there is nothing to ask.</param>
    public void ShowLook(LookQuestion? question, Looker looker, Action<Notice> notify) => Look.Show(question, isOff: Row?.Item.State is MenuItemState.Disabled, looker, notify);

    /// <summary>More may be known of what the item adds.</summary>
    public void RefreshLook() => Look.Refresh();

    public void FocusFirst() => CloseButton.Focus(FocusState.Programmatic);

    private async void OnToggled(object sender, RoutedEventArgs e)
    {
        if (Row is { } row && _changes is not null && Switch.IsOn != row.IsOn)
            await _changes.SwitchAsync(row.Item, Switch.IsOn, _asksForTypes);
    }

    private void OnLooked(object? sender, EventArgs e) => Looked?.Invoke(this, e);

    private void OnCloseClick(object sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);

    [DynamicWindowsRuntimeCast(typeof(Button))]
    private async void OnActionClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ItemAction action })
            await action.Run();
    }

    [DynamicWindowsRuntimeCast(typeof(Button))]
    [DynamicWindowsRuntimeCast(typeof(FontIcon))]
    private async void OnCopyClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ItemField field, Content: FontIcon icon } button || _actions is null || !await _actions.CopyAsync(field.Value))
            return;

        icon.Glyph = DoneGlyph;
        FrameworkElementAutomationPeer.FromElement(button)?.RaiseNotificationEvent(
            AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.ImportantMostRecent, UiText.Copied, nameof(OnCopyClick));
        await Task.Delay(DoneTime);
        icon.Glyph = CopyGlyph;
    }
}
