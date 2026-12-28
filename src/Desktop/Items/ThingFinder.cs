using Microsoft.UI;
using Microsoft.Windows.Storage.Pickers;

using WinContextMenuEditor.Application.Clicked;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>Finds what the user wants to see the menu of.</summary>
internal sealed class ThingFinder(ClickedThings things, WindowId window)
{
    /// <summary>A server that is gone may take a minute to say so. Nobody waits for that.</summary>
    private static readonly TimeSpan TimeToAnswer = TimeSpan.FromSeconds(2);

    /// <returns>Null when the user chose none.</returns>
    public async Task<string?> PickAsync(bool isFolder)
    {
        if (isFolder)
            return (await new FolderPicker(window).PickSingleFolderAsync())?.Path;

        var picker = new FileOpenPicker(window);
        picker.FileTypeFilter.Add("*");
        return (await picker.PickSingleFileAsync())?.Path;
    }

    /// <param name="isFolder">Null when nobody knows.</param>
    /// <returns>Null when there is nothing at the path.</returns>
    public async Task<ClickedThing?> LookAsync(string path, bool? isFolder)
    {
        var look = Task.Run(() => things.Look(path));
        return await Task.WhenAny(look, Task.Delay(TimeToAnswer)) == look ? await look : ClickedThings.ByName(path, isFolder);
    }
}
