using Microsoft.UI.Xaml;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>Saves the list beside it to a file.</summary>
internal sealed partial class SaveListButton
{
    private ListActions? _actions;
    private Func<ShownList?>? _shown;

    public SaveListButton() => InitializeComponent();

    /// <param name="shown">Tells what there is to save; null while the menus are read.</param>
    public void Initialize(ListActions actions, Func<ShownList?> shown) => (_actions, _shown) = (actions, shown);

    private void OnOpening(object? sender, object e)
    {
        var list = _shown?.Invoke();
        ShownItem.IsEnabled = list?.Groups.Count > 0;
        AllItem.IsEnabled = list is not null;
    }

    private async void OnSaveShownClick(object sender, RoutedEventArgs e)
    {
        if (_shown?.Invoke() is { } list && _actions is not null)
            await _actions.SaveShownAsync(list);
    }

    private async void OnSaveAllClick(object sender, RoutedEventArgs e)
    {
        if (_shown?.Invoke() is { } list && _actions is not null)
            await _actions.SaveAllAsync(list);
    }
}
