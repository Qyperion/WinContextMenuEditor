using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

using WinContextMenuEditor.Application.Clicked;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Domain;

using WinRT;

namespace WinContextMenuEditor.Desktop.Looks;

internal sealed class ItemRequestedEventArgs(MenuItem item) : EventArgs
{
    public MenuItem Item => item;
}

/// <summary>Finds out how long the extensions and apps in the menu of a single thing keep it waiting, one after another, and says which is the
/// slowest. Each time stands in the line of its item too.</summary>
internal sealed partial class MeasureBar
{
    private const string MeasureGlyph = "\uE916"; // a stopwatch
    private const string StopGlyph = "\uE71A";

    private Looker? _looker;
    private Action<Notice>? _notify;
    private ClickedMenu? _menu;
    private CancellationTokenSource? _measuring;

    public MeasureBar() => InitializeComponent();

    /// <summary>Something new is known of an item.</summary>
    public event EventHandler? Looked;

    /// <summary>The user wants to see an item.</summary>
    public event EventHandler<ItemRequestedEventArgs>? ItemRequested;

    /// <summary>Null while not all of the menu was asked.</summary>
    public LookTotals? Totals => _menu is { } menu && _looker is { } looker ? LookTotals.Of(menu, looker.Known) : null;

    public void Initialize(Looker looker, Action<Notice> notify) => (_looker, _notify) = (looker, notify);

    /// <param name="menu">Null when there is none to look at.</param>
    public void Show(ClickedMenu? menu)
    {
        if (menu?.Thing != _menu?.Thing)
            _measuring?.Cancel();

        _menu = menu;
        ShowState();
    }

    /// <summary>What was found out is no longer sure to be so.</summary>
    public void Forget()
    {
        _measuring?.Cancel();
        _looker?.Forget();
        ShowState();
    }

    /// <summary>The same for what stands behind some of the items.</summary>
    public void Forget(IReadOnlyCollection<Guid> classes)
    {
        _looker?.Forget(classes);
        ShowState();
    }

    private void ShowState()
    {
        Visibility = _menu is { } menu && LookTotals.QuestionsOf(menu).Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        var isMeasuring = _measuring is not null;
        Progress.Visibility = isMeasuring ? Visibility.Visible : Visibility.Collapsed;
        var totals = isMeasuring ? null : Totals;
        MeasureIcon.Glyph = isMeasuring ? StopGlyph : MeasureGlyph;
        MeasureText.Text = isMeasuring ? UiText.StopMeasuring : totals is null ? UiText.Measure : UiText.MeasureAgain;
        AutomationProperties.SetName(MeasureButton, MeasureText.Text);

        Results.Visibility = totals is null ? Visibility.Collapsed : Visibility.Visible;
        MeaningButton.Visibility = totals?.Classic is null ? Visibility.Collapsed : Visibility.Visible;
        if (totals is null)
            return;

        Show(GoneText, totals.Gone is null ? "" : totals.Gone == _menu?.Thing ? UiText.ThingNotThere : UiText.TargetNotThere);
        Show(ModernText, totals.Modern is { } modern ? UiText.ModernMenuWaits(LookWording.Of(modern.Again), LookWording.Of(modern.First)) : "");
        Show(ClassicText, totals.Classic is { } classic ? UiText.ClassicMenuWaits(LookWording.Of(classic.Again), LookWording.Of(classic.First)) : "");
        Show(FailedText, totals.Failed.Count > 0 ? UiText.NotMeasured(LookWording.NamesOf(totals.Failed.Select(item => item.Name))) : "");
        NoneText.Visibility = totals is { Slowest: null, SlowestFirst: null, Failed.Count: 0, Gone: null } ? Visibility.Visible : Visibility.Collapsed;
        Show(SlowestButton, SlowestText, totals.Slowest, UiText.SlowestEachTime);
        Show(SlowestFirstButton, SlowestFirstText, totals.SlowestFirst, UiText.SlowestFirstTime);
    }

    private static void Show(TextBlock block, string text)
    {
        block.Text = text;
        block.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static void Show(HyperlinkButton button, TextBlock block, SlowItem? slow, Func<string, string, string> text)
    {
        block.Text = slow is null ? "" : text(slow.Item.Name, LookWording.Of(slow.Time));
        AutomationProperties.SetName(button, block.Text);
        button.Tag = slow?.Item;
        button.Visibility = slow is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void OnMeasureClick(object sender, RoutedEventArgs e)
    {
        if (_measuring is { } running)
        {
            await running.CancelAsync();
            return;
        }

        if (_looker is null || _menu is not { } menu)
            return;

        using var measuring = _measuring = new CancellationTokenSource();
        try
        {
            await MeasureAsync(_looker, menu, measuring.Token);
        }
        catch (OperationCanceledException)
        {
            // What is known by then stays.
        }
        catch (IOException exception)
        {
            _notify?.Invoke(ItemActions.Failure(exception));
        }

        _measuring = null;
        ShowState();
        if (Results.Visibility is Visibility.Visible)
            LookWording.Announce(MeasureButton, new[] { GoneText, ModernText, ClassicText, FailedText, NoneText, SlowestText, SlowestFirstText }.Where(text => text.Visibility is Visibility.Visible).Select(text => text.Text));
        Looked?.Invoke(this, EventArgs.Empty);
    }

    private async Task MeasureAsync(Looker looker, ClickedMenu menu, CancellationToken cancellation)
    {
        var asked = LookTotals.QuestionsOf(menu);
        (Bar.Maximum, Bar.Value) = (asked.Count, 0);
        ProgressText.Text = "";
        ShowState();
        await looker.AskAllAsync(menu, index =>
        {
            ProgressText.Text = UiText.MeasuringItem(index + 1, asked.Count, asked[index].Item.Name);
            Bar.Value = index;
            Looked?.Invoke(this, EventArgs.Empty);
        }, cancellation);
    }

    [DynamicWindowsRuntimeCast(typeof(HyperlinkButton))]
    private void OnSlowClick(object sender, RoutedEventArgs e)
    {
        if (sender is HyperlinkButton { Tag: MenuItem item })
            ItemRequested?.Invoke(this, new ItemRequestedEventArgs(item));
    }
}
