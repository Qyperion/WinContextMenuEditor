using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;

using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Desktop.Items;

namespace WinContextMenuEditor.Desktop.Looks;

/// <summary>What the code of an extension or an app adds to the menu, once the user asks for it.</summary>
internal sealed partial class LookCard
{
    private Looker? _looker;
    private LookQuestion? _question;
    private bool _isOff;
    private List<LookLine> _lines = [];
    private Action<Notice>? _notify;

    public LookCard() => InitializeComponent();

    /// <summary>The item was asked.</summary>
    public event EventHandler? Looked;

    /// <param name="question">Null hides the card.</param>
    /// <param name="isOff">True for an item that no menu asks now.</param>
    public void Show(LookQuestion? question, bool isOff, Looker looker, Action<Notice> notify)
    {
        (_looker, _question, _isOff, _notify) = (looker, question, isOff, notify);
        Visibility = question is null ? Visibility.Collapsed : Visibility.Visible;
        if (question is not null)
            Show(looker.Known(question), question, looker.TimeToAnswer);
    }

    /// <summary>Shows what is known by now: it may have been asked with the others of its menu.</summary>
    public void Refresh()
    {
        if (_question is { } question && _looker is { } looker && AskingPanel.Visibility is Visibility.Collapsed)
            Show(looker.Known(question), question, looker.TimeToAnswer);
    }

    private void Show(Look? look, LookQuestion question, TimeSpan timeToAnswer)
    {
        AskingPanel.Visibility = Visibility.Collapsed;
        AskButton.IsEnabled = true;
        AskText.Text = look is null ? UiText.LookAsk : UiText.LookAskAgain;
        AutomationProperties.SetName(AskButton, AskText.Text);
        SubjectText.Text = look is null ? UiText.LookHint(LookWording.SubjectOf(question))
            : look is { Outcome: LookOutcome.Answered, Answer.AddsNothing: true } ? UiText.LookNothing(LookWording.SubjectOf(question))
            : UiText.LookFor(LookWording.SubjectOf(question));

        var trouble = look is null ? null : LookWording.TroubleOf(look, question.Code, timeToAnswer);
        TroubleBar.Message = trouble ?? "";
        TroubleBar.IsOpen = trouble is not null;

        (_lines, var leftOut) = LookLine.Of(look?.Answer?.Lines ?? []);
        LineList.ItemsSource = _lines;
        LeftOutText.Text = leftOut > 0 ? UiText.LookLinesLeftOut(leftOut) : "";
        LeftOutText.Visibility = leftOut > 0 ? Visibility.Visible : Visibility.Collapsed;
        MenuPanel.Visibility = _lines.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        TimeText.Text = look is null ? "" : LookWording.TimeOf(look, question.Code, _isOff);
        TimeText.Visibility = TimeText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnAskClick(object sender, RoutedEventArgs e)
    {
        if (_looker is not { } looker || _question is not { } question)
            return;

        // The keyboard stays on the button: turned off, it would lose it.
        if (AskingPanel.Visibility is Visibility.Visible)
            return;

        AskingPanel.Visibility = Visibility.Visible;
        Look? look = null;
        try
        {
            look = await looker.AskAsync(question, CancellationToken.None);
        }
        catch (IOException exception)
        {
            _notify?.Invoke(ItemActions.Failure(exception));
        }
        catch (OperationCanceledException)
        {
            // The window is closing.
            return;
        }

        // The user may have gone on to another item.
        if (_question == question)
        {
            Show(look ?? looker.Known(question), question, looker.TimeToAnswer);
            if (look is not null)
                LookWording.Announce(AskButton, new[] { SubjectText.Text, LookWording.NamesOf(_lines.Where(line => line.IsTopItem).Select(line => line.FullText)), TroubleBar.Message, TimeText.Text });
        }

        Looked?.Invoke(this, EventArgs.Empty);
    }
}
