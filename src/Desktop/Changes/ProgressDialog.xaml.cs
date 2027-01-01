using Microsoft.UI.Xaml.Controls;

namespace WinContextMenuEditor.Desktop.Changes;

/// <summary>Shows how far many changes have come. It has no button: what was begun goes on to its end, and each of them can be undone or made again afterwards.</summary>
internal sealed partial class ProgressDialog
{
    private readonly TaskCompletionSource _opened = new();

    private bool _isDone;

    public ProgressDialog(string title, int all)
    {
        InitializeComponent();
        (Title, Bar.Maximum) = (title, all);
        Show(0);
        Opened += (_, _) => _opened.TrySetResult();
    }

    public void Show(int index) => (CountText.Text, Bar.Value) = (UiText.PickedCount(index, (int)Bar.Maximum), index);

    /// <summary>Takes it away, once it is open: before that there is nothing to hide.</summary>
    /// <param name="shown">Ends with the dialog, also when it was never opened.</param>
    public async Task EndAsync(Task shown)
    {
        _isDone = true;
        if (await Task.WhenAny(_opened.Task, shown) == _opened.Task)
            Hide();
        await shown;
    }

    private void OnClosing(ContentDialog sender, ContentDialogClosingEventArgs args) => args.Cancel = !_isDone;
}
