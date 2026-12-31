using Microsoft.UI.Xaml;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>Says below the switch for which other files the item is there, before anybody uses it.</summary>
internal sealed partial class ElsewhereLine
{
    private MenuItem? _item;

    public ElsewhereLine() => InitializeComponent();

    /// <param name="changes">Null where the switch asks nobody about other types.</param>
    public async Task ShowAsync(MenuItem item, ChangeActions? changes)
    {
        if (_item?.IsSameAs(item) is not true || changes is null)
            Visibility = Visibility.Collapsed;
        _item = item;
        if (changes is null)
            return;

        await Task.Delay(SignatureLine.TimeToPassBy);
        if (_item != item || changes is not { Catalog: { } catalog, Elsewhere: { } elsewhere })
            return;

        var same = await elsewhere.OfAsync(catalog, item);
        if (_item != item)
            return;

        ElsewhereText.Text = same is { Others.Count: > 0 } ? TypesWording.WhereElse(same) : "";
        Visibility = ElsewhereText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
