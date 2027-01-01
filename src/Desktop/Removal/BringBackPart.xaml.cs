using Microsoft.UI.Xaml;

using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Removal;

namespace WinContextMenuEditor.Desktop.Removal;

/// <summary>Lets the user have back what they had turned off or deleted, before the history that knows of it goes with the app.</summary>
internal sealed partial class BringBackPart
{
    private bool _isRead;
    private bool _isReading;

    public BringBackPart() => InitializeComponent();

    public OwnData? Data { get; set; }

    public MenuArrangement? Arrangement { get; set; }

    /// <summary>What to say when the rights of an administrator are needed; null for nothing.</summary>
    public string? NoteOnRights { get; set; }

    public bool IsAllowed { set => Box.IsEnabled = value; }

    /// <summary>Tells that <see cref="IsReady"/> is another now.</summary>
    public event EventHandler? ReadyChanged;

    /// <summary>False until the user can see what comes back and what does not: after this nothing of it can be undone by hand any more.</summary>
    public bool IsReady => Box.IsChecked is not true || (_isRead && !_isReading);

    /// <summary>What to undo first; null when the user does not want it, or there is nothing.</summary>
    public SeveralPlan? Wanted => Box.IsChecked is true && List.Plan is { Changes.Count: > 0 } plan ? plan : null;

    /// <summary>Looks anew at what there is to be undone: the last try may have come to a part of it.</summary>
    public Task ReadAgainAsync()
    {
        _isRead = false;
        return Box.IsChecked is true ? ReadAsync() : Task.CompletedTask;
    }

    /// <summary>It is done.</summary>
    public void End() => (Box.IsChecked, Box.IsEnabled, Part.Visibility) = (false, false, Visibility.Collapsed);

    private async Task ReadAsync()
    {
        if (Data is not { } data || _isReading)
            return;

        _isReading = true;
        FailedText.Visibility = Visibility.Collapsed;
        ReadyChanged?.Invoke(this, EventArgs.Empty);
        try
        {
            await List.ReadAsync(data.PlanToBringBack, Arrangement, NoteOnRights);
            _isRead = true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Who wants to go on all the same takes the mark out of the box.
            (FailedText.Text, FailedText.Visibility) = (ErrorWording.Of(exception), Visibility.Visible);
        }
        finally
        {
            _isReading = false;
            ReadyChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private async void OnClick(object sender, RoutedEventArgs e)
    {
        Part.Visibility = Box.IsChecked is true ? Visibility.Visible : Visibility.Collapsed;
        ReadyChanged?.Invoke(this, EventArgs.Empty);
        if (Box.IsChecked is true && !_isRead)
            await ReadAsync();
    }
}
