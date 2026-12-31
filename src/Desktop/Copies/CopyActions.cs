using Microsoft.UI;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

using System.Globalization;

using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Desktop.Commands;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows.Copies;

namespace WinContextMenuEditor.Desktop.Copies;

/// <summary>Makes copies of the menus and restores from them. Nothing of it is done in the thread of the window.</summary>
internal sealed class CopyActions(
    IRegistry registry, IMenuFiles files, IShortcuts shortcuts, IFileTypes types, MenuCatalogReader reader, AppMenuSettings appMenus, IAppIcons icons, ChangeActions changes, MenuPackageActions package, IShell shell, WindowId window, Action<Notice> notify)
{
    private const int MostNames = 8;

    private readonly CopyComparer _comparer = new(registry, files, shortcuts, types, reader, appMenus, ThisComputer.Profile, icons);

    /// <summary>What decides whether commands can go to the modern menu.</summary>
    public MenuPackageActions Package => package;

    /// <returns>Null when the user chose no file.</returns>
    public Task<string?> PickNewAsync() => PickNewAsync(UiText.CopyFileName(DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));

    private async Task<string?> PickNewAsync(string name)
    {
        var picker = new FileSavePicker(window)
        {
            SuggestedFileName = name,
            DefaultFileExtension = MenuCopyFile.Extension,
        };
        picker.FileTypeChoices.Add(UiText.CopyFileKind, [MenuCopyFile.Extension]);
        return (await picker.PickSaveFileAsync())?.Path;
    }

    /// <inheritdoc cref="PickNewAsync"/>
    public async Task<string?> PickAsync()
    {
        var picker = new FileOpenPicker(window);
        picker.FileTypeFilter.Add(MenuCopyFile.Extension);
        return (await picker.PickSingleFileAsync())?.Path;
    }

    public async Task MakeAsync(string path)
    {
        try
        {
            var made = await Task.Run(() =>
            {
                var copy = new CopyMaker(registry, files, shortcuts, appMenus, ThisComputer.Profile).Make(reader.Read(new CatalogScope(HasAllTypes: true)), ThisComputer.Origin(TimeProvider.System));
                MenuCopyFile.Write(path, copy.Copy);
                return copy;
            });
            var text = UiText.CopyMadeHint(made.Copy.Items.Count, path);
            notify(new Notice(
                made.LeftOut.Count > 0 ? InfoBarSeverity.Warning : InfoBarSeverity.Success,
                UiText.CopyMade,
                made.LeftOut.Count > 0 ? $"{text}{Environment.NewLine}{UiText.CopyLeftOut(UiText.Listed(made.LeftOut.Take(MostNames)) + (made.LeftOut.Count > MostNames ? "…" : ""))}" : text,
                new ItemAction(UiText.ShowInFolder, "", () => ShowInFolderAsync(path))));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            notify(new Notice(InfoBarSeverity.Error, UiText.CopyNotMade, ErrorWording.Of(exception)));
        }
    }

    /// <summary>Writes commands of the user to a file for others, or for another computer.</summary>
    /// <returns>False when the user chose no file, or was told why there is none.</returns>
    public async Task<bool> SaveAsync(IReadOnlyList<OwnCommand> commands)
    {
        var name = commands.Count > 1 ? UiText.MyCommands : commands[0].Name;
        if (await PickNewAsync(string.Concat(name.Split(Path.GetInvalidFileNameChars()))) is not { } path)
            return false;

        try
        {
            await Task.Run(() => MenuCopyFile.Write(path, new CopyMaker(registry, files, shortcuts, appMenus, ThisComputer.Profile).MakeOf(commands, ThisComputer.Origin(TimeProvider.System))));
            notify(new Notice(InfoBarSeverity.Success, commands.Count > 1 ? UiText.CommandsSaved(commands.Count) : UiText.CommandSaved(commands[0].Name), UiText.CommandSavedHint, new ItemAction(UiText.ShowInFolder, "", () => ShowInFolderAsync(path))));
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            notify(ItemActions.Failure(exception));
            return false;
        }
    }

    /// <returns>Null when the file is no copy or could not be read; the user was told.</returns>
    public Task<OpenedCopy?> OpenAsync(string path) => TryAsync(() => MenuCopyFile.Read(path));

    /// <inheritdoc cref="OpenAsync"/>
    public Task<CopyComparison?> CompareAsync(OpenedCopy copy) => TryAsync(() => _comparer.Compare(copy.Copy, copy.IsOwn));

    /// <returns>False when nothing was changed; the user was told why.</returns>
    public async Task<bool> RestoreAsync(CopyComparison comparison, IReadOnlyCollection<CopyDifference> picked)
    {
        // Without the package a command in the modern menu would be a promise nobody keeps. But what else a whole copy brings back does not depend on it.
        if (picked.Any(difference => difference is { Copied: CopiedModern, Kind: DifferenceKind.Gone or DifferenceKind.NotHere }))
        {
            if (comparison.Copy.IsPartial && !await package.EnsureAsync())
                return false;
            if (!comparison.Copy.IsPartial && package.CanBeRegistered)
                await package.EnsureAsync();
        }

        return await changes.MakeAsync(_ => _comparer.Plan(comparison, picked, CopyWording.SubjectOf(comparison.Copy)));
    }

    private async Task ShowInFolderAsync(string path)
    {
        try
        {
            await Task.Run(() => shell.ShowInFolder(path));
        }
        catch (IOException exception)
        {
            notify(ItemActions.Failure(exception));
        }
    }

    private async Task<T?> TryAsync<T>(Func<T> action)
        where T : class
    {
        try
        {
            return await Task.Run(action);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            notify(new Notice(InfoBarSeverity.Error, UiText.CopyNotOpened, ErrorWording.Of(exception)));
            return null;
        }
    }
}
