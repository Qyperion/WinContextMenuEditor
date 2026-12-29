using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Desktop.Items;

using WinRT;

namespace WinContextMenuEditor.Desktop.Looks;

/// <summary>Finds what makes the menus slow, whatever is clicked, and turns off what the user can do without.</summary>
internal sealed partial class SpeedPage
{
    private const int IconSize = 24;

    /// <summary>What the user has ticked. It stays while the menus are read anew.</summary>
    private readonly HashSet<string> _ticked = new(StringComparer.OrdinalIgnoreCase);

    private ChangeActions? _changes;
    private IconImages? _icons;
    private MenuCatalogReader? _reader;
    private Looker? _looker;
    private Action<Notice>? _notify;
    private MenuCatalog? _catalog;
    private IReadOnlyList<SurveyQuestion>? _asked;
    private CancellationTokenSource? _measuring;

    public SpeedPage() => InitializeComponent();

    /// <inheritdoc cref="Advice.SuggestionsPage.BottomChanged"/>
    public event EventHandler? BottomChanged;

    /// <inheritdoc cref="Advice.SuggestionsPage.BottomHeight"/>
    public double BottomHeight => Bottom.Visibility is Visibility.Visible ? Bottom.Height : 0;

    private List<SlowRow> Rows => SlowList.ItemsSource as List<SlowRow> ?? [];

    public void Initialize(ChangeActions changes, IconImages icons, MenuCatalogReader reader, Looker looker, Action<Notice> notify)
    {
        (_changes, _icons, _reader, _looker, _notify) = (changes, icons, reader, looker, notify);
        ShowState();
    }

    public void ShowCatalog(MenuCatalog catalog)
    {
        _catalog = catalog;
        if (Visibility is Visibility.Visible)
            _ = ShowAsync();
    }

    /// <summary>Shows what is known by now. What was measured stays so when something is turned off: the rest waits as long as before.</summary>
    public async Task ShowAsync()
    {
        // Before the first time there is nothing to be shown anew, and while it is measured the end shows it all.
        if (_asked is not null && _measuring is null)
            await AskWhatThereIsAsync();
        ShowState();
    }

    /// <returns>False when the menus are not read yet, or were read anew meanwhile.</returns>
    private async Task<bool> AskWhatThereIsAsync()
    {
        if (_catalog is not { } catalog || _reader is not { } reader)
            return false;

        var asked = await Task.Run(() => MenuSurvey.QuestionsIn(catalog, reader));
        if (!ReferenceEquals(catalog, _catalog))
            return false;

        _asked = asked;
        return true;
    }

    private void ShowState()
    {
        var isMeasuring = _measuring is not null;
        var survey = isMeasuring || _asked is null || _looker is not { } looker ? null : MenuSurvey.Of(_asked, looker.Known);
        Progress.Visibility = isMeasuring ? Visibility.Visible : Visibility.Collapsed;
        MeasureIcon.Glyph = isMeasuring ? MeasureBar.StopGlyph : MeasureBar.MeasureGlyph;
        MeasureText.Text = isMeasuring ? UiText.StopMeasuring : survey is null ? UiText.MeasureMenus : UiText.MeasureAgain;
        AutomationProperties.SetName(MeasureButton, MeasureText.Text);

        Results.Visibility = survey is null ? Visibility.Collapsed : Visibility.Visible;
        MenuList.ItemsSource = survey?.Menus.Select(menu => new SurveyRow(menu)).ToList();
        SlowList.ItemsSource = survey?.Slow.Select(slow => new SlowRow(slow)).ToList();
        foreach (var row in Rows)
            row.IsTicked = row.CanBeTicked && _ticked.Contains(row.Id);
        SlowHint.Text = Rows.Count > 0 ? UiText.SlowItemsHint : UiText.NoSlowItems;
        FailedText.Text = survey is { Failed.Count: > 0 } ? UiText.NotMeasured(LookWording.NamesOf(survey.Failed.Select(item => item.Name))) : "";
        FailedText.Visibility = FailedText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Bottom.Visibility = Rows.Exists(row => row.CanBeTicked) ? Visibility.Visible : Visibility.Collapsed;
        ShowTicked();
        LoadIcons();
        BottomChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ShowTicked()
    {
        var ticked = Rows.Count(row => row.IsTicked is true);
        TickedText.Text = UiText.PickedCount(ticked, Rows.Count(row => row.CanBeTicked));
        TurnOffButton.Content = ticked == 0 ? UiText.TurnOff : UiText.TurnOffMany(ticked);
        TurnOffButton.IsEnabled = ticked > 0;
    }

    private async void OnMeasureClick(object sender, RoutedEventArgs e)
    {
        if (_measuring is { } running)
        {
            await running.CancelAsync();
            return;
        }

        if (_looker is not { } looker)
            return;

        using var measuring = _measuring = new CancellationTokenSource();
        try
        {
            Bar.IsIndeterminate = true;
            ProgressText.Text = "";
            ShowState();
            if (await AskWhatThereIsAsync() && _asked is { } asked)
            {
                (Bar.IsIndeterminate, Bar.Maximum, Bar.Value) = (false, asked.Count, 0);
                await looker.AskAllAsync(asked.Select(entry => entry.Question).ToList(), index =>
                {
                    ProgressText.Text = UiText.MeasuringItem(index + 1, asked.Count, asked[index].Item.Name);
                    Bar.Value = index;
                }, measuring.Token);
            }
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
        await ShowAsync();
        if (Results.Visibility is Visibility.Visible)
            LookWording.Announce(MeasureButton, new[] { SlowHint.Text }.Concat(Rows.Select(row => row.FullName)));
    }

    [DynamicWindowsRuntimeCast(typeof(CheckBox))]
    private void OnTickClick(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox { Tag: SlowRow row } box)
            return;

        row.IsTicked = box.IsChecked is true;
        if (row.IsTicked is true)
            _ticked.Add(row.Id);
        else
            _ticked.Remove(row.Id);
        ShowTicked();
    }

    private async void OnTurnOffClick(object sender, RoutedEventArgs e)
    {
        var items = Rows.Where(row => row.IsTicked is true).SelectMany(row => row.Items).ToList();
        if (_changes is { } changes && await changes.ChangeSeveralAsync(ChangeKind.TurnOff, items))
            _ticked.Clear();
    }

    private void LoadIcons()
    {
        var size = (int)Math.Round(IconSize * (XamlRoot?.RasterizationScale ?? 1));
        foreach (var row in Rows)
            _ = LoadIconAsync(row, size, ActualTheme is ElementTheme.Light);
    }

    private async Task LoadIconAsync(SlowRow row, int size, bool isOnLight)
    {
        if (row.Source is { } source && _icons is not null)
            row.Icon = await _icons.LoadAsync(source, size, isOnLight);
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args) => LoadIcons();
}
