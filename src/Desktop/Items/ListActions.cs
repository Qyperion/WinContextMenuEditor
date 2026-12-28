using Microsoft.UI;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Export;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Infrastructure.Windows.Copies;

namespace WinContextMenuEditor.Desktop.Items;

/// <param name="FirstMenu">See <see cref="Wording.HintOf(MenuKind, MenuKind?, MenuArrangement?, bool)"/>.</param>
internal sealed record ShownList(ShownPage Page, List<RowGroup> Groups, MenuCatalog Catalog, MenuKind? FirstMenu);

/// <summary>Saves lists of items to files for people: to look through, to compare or to send to somebody who helps.</summary>
internal sealed class ListActions(MenuCatalogReader reader, IShell shell, WindowId window, Action<Notice> notify)
{
    private const string Table = ".csv";
    private const string Page = ".html";

    public Task SaveShownAsync(ShownList list) => SaveAsync(ListWording.TitleOf(list.Page), () => list.Groups);

    /// <summary>Saves what all menus have, whatever the window shows of it.</summary>
    public Task SaveAllAsync(ShownList list) => SaveAsync(UiText.AllMenus, () =>
    {
        // Those of single types of files are read only for those who ask, and that takes seconds.
        notify(new Notice(InfoBarSeverity.Informational, UiText.SavingList, UiText.ReadingMenus));
        return [.. CatalogPage.OfAll(reader.With(list.Catalog, new CatalogScope(HasAllTypes: true))).Groups.Select(group => RowGroup.Of(group, list.Catalog, list.FirstMenu))];
    });

    private async Task SaveAsync(string title, Func<List<RowGroup>> groups)
    {
        if (await PickAsync(MenuList.FileNameFor(title, DateTime.Now)) is not { } path)
            return;

        await TryAsync(() =>
        {
            var list = ListWording.Of(title, groups(), ThisComputer.Origin(TimeProvider.System));
            if (string.Equals(Path.GetExtension(path), Page, StringComparison.OrdinalIgnoreCase))
                File.WriteAllText(path, list.ToHtml(UiText.Language));
            else
                // Without the mark at its start Excel takes the file for one in an older encoding.
                File.WriteAllText(path, list.ToCsv(CultureInfo.CurrentCulture.TextInfo.ListSeparator), Encoding.UTF8);
            notify(new Notice(InfoBarSeverity.Success, UiText.ListSaved, UiText.ListSavedHint(path), new ItemAction(UiText.ShowInFolder, "", () => TryAsync(() => shell.ShowInFolder(path)))));
        });
    }

    /// <returns>Null when the user chose no file.</returns>
    private async Task<string?> PickAsync(string name)
    {
        try
        {
            var picker = new FileSavePicker(window) { SuggestedFileName = name, DefaultFileExtension = Table };
            picker.FileTypeChoices.Add(UiText.TableFile, [Table]);
            picker.FileTypeChoices.Add(UiText.WebPageFile, [Page]);
            return (await picker.PickSaveFileAsync())?.Path;
        }
        // Windows opens the dialog, and passes on whatever kept it from that. Nobody else would catch it, and the app would end.
        catch (Exception exception) when (exception is COMException or IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            notify(ItemActions.Failure(exception));
            return null;
        }
    }

    private async Task TryAsync(Action action)
    {
        try
        {
            await Task.Run(action);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            notify(ItemActions.Failure(exception));
        }
    }
}
