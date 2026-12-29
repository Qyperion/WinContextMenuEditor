using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Changes;

namespace WinContextMenuEditor.Desktop.Items;

/// <param name="kind">See <see cref="ChangePlanner.ForSeveral(ChangeKind, IReadOnlyList{Domain.MenuItem}, string?)"/>.</param>
internal sealed class PickedActionEventArgs(ChangeKind kind) : EventArgs
{
    public ChangeKind Kind => kind;
}

/// <summary>How many items are picked, and what can be done with all of them.</summary>
internal sealed partial class PickBar
{
    private const double WidthWithoutLabel = 44;
    private const double Spacing = 16;
    private const double SpacingWithoutLabels = 8;

    /// <summary>What the number of picked items may grow by.</summary>
    private const double RoomToCount = 24;

    private (int Picked, int All) _count;
    private bool _isAllPicked;
    private bool _showsAlways;

    public PickBar() => InitializeComponent();

    /// <summary>The room it takes at the bottom of a page.</summary>
    public double RoomNeeded => Visibility is Visibility.Visible ? Root.Height : 0;

    public bool HasFocus => VisualTree.HasFocusIn(this);

    public event EventHandler? AllRequested;

    public event EventHandler? NoneRequested;

    public event EventHandler<PickedActionEventArgs>? ActionRequested;

    /// <summary>The user wants the picked commands in a file.</summary>
    public event EventHandler? SaveRequested;

    public event EventHandler? EndRequested;

    /// <summary>True where all there is to pick are commands of the user.</summary>
    public bool CanSave
    {
        get => SaveButton.Visibility is Visibility.Visible;
        set
        {
            SaveButton.Visibility = value ? Visibility.Visible : Visibility.Collapsed;

            // These have it in their settings, and are there for all users only where the user has said so.
            ShiftButton.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <param name="possible">How many of the listed items can be picked.</param>
    public void Show(PickedItems picked, int possible)
    {
        _isAllPicked = picked.Items.Count == possible && possible > 0;
        AllBox.IsEnabled = possible > 0;
        AllBox.IsChecked = _isAllPicked ? true : picked.Items.Count == 0 ? false : null;
        _count = (picked.Items.Count, possible);
        AutomationProperties.SetName(CountText, UiText.PickedCount(picked.Items.Count, possible));
        TurnOnButton.IsEnabled = picked.CanBeTurnedOn;
        TurnOffButton.IsEnabled = picked.CanBeTurnedOff;
        TurnOffForAllButton.IsEnabled = picked.CanBeTurnedOffForAll;

        // It says what it would do, and goes the other way once all of them need Shift.
        _showsAlways = picked is { CanBeShownOnlyWithShift: false, CanBeShownAlways: true };
        ShiftButton.IsEnabled = picked.CanBeShownOnlyWithShift || _showsAlways;
        (SaveButton.Label, SaveButton.IsEnabled) = (UiText.SaveCommand, picked.Items.Count > 0);
        ShiftButton.Label = _showsAlways ? UiText.ShowAlways : UiText.PickOnlyWithShift;
        FitLabels(ActualWidth);
        DeleteButton.IsEnabled = picked.CanBeDeleted;
    }

    private void OnAllClick(object sender, RoutedEventArgs e) => (_isAllPicked ? NoneRequested : AllRequested)?.Invoke(this, EventArgs.Empty);

    private void OnTurnOnClick(object sender, RoutedEventArgs e) => Request(ChangeKind.TurnOn);

    private void OnTurnOffClick(object sender, RoutedEventArgs e) => Request(ChangeKind.TurnOff);

    private void OnShiftClick(object sender, RoutedEventArgs e) => Request(_showsAlways ? ChangeKind.ShowAlways : ChangeKind.ShowOnlyWithShift);

    private void OnSaveClick(object sender, RoutedEventArgs e) => SaveRequested?.Invoke(this, EventArgs.Empty);

    private void OnTurnOffForAllClick(object sender, RoutedEventArgs e) => Request(ChangeKind.TurnOffForAllUsers);

    private void OnDeleteClick(object sender, RoutedEventArgs e) => Request(ChangeKind.Delete);

    private void Request(ChangeKind kind) => ActionRequested?.Invoke(this, new PickedActionEventArgs(kind));

    private void OnEndClick(object sender, RoutedEventArgs e) => EndRequested?.Invoke(this, EventArgs.Empty);

    private void OnEscapeInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = Visibility is Visibility.Visible;
        if (args.Handled)
            EndRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e) => FitLabels(e.NewSize.Width);

    private void FitLabels(double room)
    {
        // How wide the labels are depends on the language, and is only known once they are there.
        CountText.Text = UiText.PickedCount(_count.Picked, _count.All);
        ShowLabels(true);
        if (!Fits())
            ShowLabels(false);
        if (!Fits())
            CountText.Text = UiText.PickedCountInShort(_count.Picked, _count.All);

        bool Fits() =>
            room >= VisualTree.WidthOf(AllBox) + VisualTree.WidthOf(CountText) + RoomToCount + (2 * Root.ColumnSpacing) + Root.Padding.Left + Root.Padding.Right + VisualTree.WidthOf(Commands);

        void ShowLabels(bool areShown)
        {
            Root.ColumnSpacing = areShown ? Spacing : SpacingWithoutLabels;
            Commands.DefaultLabelPosition = areShown ? CommandBarDefaultLabelPosition.Right : CommandBarDefaultLabelPosition.Collapsed;
            foreach (var button in new[] { TurnOnButton, TurnOffButton, ShiftButton, TurnOffForAllButton, SaveButton, DeleteButton, EndButton })
            {
                button.Width = areShown ? double.NaN : WidthWithoutLabel;
                ToolTipService.SetToolTip(button, areShown ? null : button.Label);
            }
        }
    }
}
