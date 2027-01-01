using Microsoft.UI.Xaml;

using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Looks;

/// <summary>Shows how far the asking of extensions has come, and ends it when the user wants that.</summary>
internal sealed partial class AskBar
{
    private CancellationTokenSource? _asking;
    private bool _isClosed;

    public AskBar()
    {
        InitializeComponent();
        StopButton.Content = UiText.StopMeasuring;
    }

    /// <summary>One more has answered.</summary>
    public event EventHandler? Looked;

    public bool IsAsking => _asking is not null;

    /// <summary>True when the button to end it had the keyboard as it went.</summary>
    public bool HadKeyboard { get; private set; }

    public void FocusStop() => StopButton.Focus(FocusState.Programmatic);

    /// <param name="items">What is asked, in its order.</param>
    /// <param name="ask">Calls the action it gets before each of them.</param>
    /// <returns>False when it was ended before the last of them, or could not go on; the user was told of that.</returns>
    public async Task<bool> RunAsync(IReadOnlyList<MenuItem> items, Func<Action<int>, CancellationToken, Task> ask, Action<Notice> notify)
    {
        if (IsAsking)
            return false;

        using var asking = _asking = new CancellationTokenSource();
        (ProgressText.Text, Bar.Maximum, Bar.Value) = ("", items.Count, 0);
        Visibility = Visibility.Visible;
        try
        {
            await ask(Show, asking.Token);
            return true;
        }
        catch (OperationCanceledException)
        {
            // What is known by then stays.
            return false;
        }
        catch (IOException exception)
        {
            notify(ItemActions.Failure(exception));
            return false;
        }
        finally
        {
            _asking = null;
            if (!_isClosed)
            {
                HadKeyboard = VisualTree.HasFocusIn(this);
                Visibility = Visibility.Collapsed;
            }
        }

        void Show(int index)
        {
            if (_isClosed)
                return;

            ProgressText.Text = UiText.MeasuringItem(index + 1, items.Count, items[index].Name);
            Bar.Value = index;
            Looked?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Stop() => _asking?.Cancel();

    /// <summary>The window is gone.</summary>
    public void Close()
    {
        _isClosed = true;
        Stop();
    }

    private void OnStopClick(object sender, RoutedEventArgs e) => Stop();
}
