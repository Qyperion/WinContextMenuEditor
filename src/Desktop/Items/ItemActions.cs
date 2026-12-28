using Microsoft.UI;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

using System.Runtime.InteropServices;
using System.Text;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Export;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

using Windows.ApplicationModel.DataTransfer;

namespace WinContextMenuEditor.Desktop.Items;

internal sealed record ItemAction(string Text, string Glyph, Func<Task> Run);

/// <summary>A value worth copying.</summary>
internal sealed record ItemField(string Label, string Value)
{
    public string CopyText => UiText.CopyField(Label);
}

internal sealed record Notice(InfoBarSeverity Severity, string Title, string Message, params List<ItemAction> Links);

/// <summary>What the user can do with an item without changing it.</summary>
internal sealed class ItemActions(IShell shell, IMenuFiles files, ISignatures signatures, RegistryExport export, WindowId window, Action<Notice> notify)
{
    private const int MostTries = 5;
    private static readonly TimeSpan TimeBetweenTries = TimeSpan.FromMilliseconds(40);

    public ISignatures Signatures => signatures;

    public static List<ItemField> FieldsOf(MenuItem item) =>
    [
        .. Field(UiText.FieldRegisteredName, item.KnownAs is null ? null : item.RegisteredName),
        .. Field(UiText.FieldOtherName, item.OtherName),
        .. Field(UiText.FieldCommand, (item.Parts[0] as IKeyedCommand)?.Command is { } command ? CommandLine.AsWritten(command) : null),
        .. Field(UiText.FieldCommand, (item as OpenWithItem)?.Command),
        .. Field(UiText.FieldLeadsTo, (item as FileItem)?.Target),
        .. Field(UiText.FieldArguments, (item as FileItem)?.Arguments),
        .. Field(UiText.FieldNewFile, ((item as NewFileItem)?.Template ?? (item as PackagedNewFile)?.Template) is { } template ? Wording.Of(template) : null),
        .. Field(UiText.FieldCondition, (item.Parts[0] as ShellVerb)?.Condition ?? (item.Parts[^1] as ModernVerb)?.NamePattern),
        .. Field(UiText.FieldFile, item.Owner.File),
        .. Field(UiText.FieldKey, string.Join(Environment.NewLine, item.AllKeys.Where(key => key != item.OtherKey))),
        .. Field(UiText.FieldOtherKey, item.OtherKey?.ToString()),
        .. Field(UiText.FieldFileOfMenu, (item as FileItem)?.File.ToString()),
        .. Field(UiText.FieldClass, item.ClassOfCode is { } classId ? ClassIds.Text(classId) : null),
        .. Field(UiText.FieldPackage, (item as IOfPackage)?.Package.FullName),
    ];

    /// <returns>False when another program kept the clipboard to itself; the user was told.</returns>
    public async Task<bool> CopyAsync(string text)
    {
        var content = new DataPackage();
        content.SetText(text);
        if (!await TryClipboardAsync(() => Clipboard.SetContent(content)))
        {
            notify(new Notice(InfoBarSeverity.Error, UiText.ActionFailed, UiText.ClipboardInUse));
            return false;
        }

        // Without it the text would go with the app.
        _ = await TryClipboardAsync(Clipboard.Flush);
        return true;
    }

    /// <summary>One program at a time has the clipboard, and some look into it as soon as it changes.</summary>
    private static async Task<bool> TryClipboardAsync(Action action)
    {
        for (var tries = 0; tries < MostTries; tries++)
        {
            try
            {
                action();
                return true;
            }
            catch (Exception exception) when (exception is COMException or UnauthorizedAccessException or InvalidOperationException)
            {
                await Task.Delay(TimeBetweenTries);
            }
        }

        return false;
    }

    public IEnumerable<ItemAction> For(MenuItem item)
    {
        if (item.RegisteredIn is { } key)
        {
            yield return OpenRegistryEditor(key);
            yield return new ItemAction(UiText.Export, "\uEDE1", () => ExportAsync(item.AllKeys));
        }

        if (item.Owner.File is { } file && !IsMissing(item, file))
        {
            yield return new ItemAction(UiText.ShowFile, "\uE838", () => TryAsync(() => shell.ShowInFolder(file)));
            yield return new ItemAction(UiText.FileProperties, "\uE946", () => ShowProperties(file));
        }

        if (item is FileItem { File: var ofMenu })
            yield return new ItemAction(UiText.ShowMenuFile, "\uE8B7", () => TryAsync(() => shell.ShowInFolder(files.PathOf(ofMenu))));

        if (item is IOfPackage { Package: var package })
        {
            if (package.InstallPath is { } folder)
                yield return new ItemAction(UiText.OpenPackageFolder, "\uE8B7", () => TryAsync(() => shell.OpenFolder(folder)));

            yield return Link(UiText.AppSettings, "\uE713", ItemLinks.SettingsOf(package));
            if (ItemLinks.StorePageOf(package) is { } page)
                yield return Link(UiText.StorePage, "\uE719", page);
        }
        else if (!item.Owner.IsWindows)
        {
            yield return Link(UiText.InstalledApps, "\uE71D", ItemLinks.InstalledApps);
        }

        if (item is SwitchedCommand or ActionsMenu)
            yield return Link(UiText.OpenMenuSettings, "\uE713", item is ActionsMenu ? ItemLinks.Actions : ItemLinks.MenuSettings);

        yield return Link(UiText.WebSearch, "\uE774", ItemLinks.SearchFor(item));
    }

    public ItemAction OpenRegistryEditor(RegistryLocation key) =>
        new(UiText.OpenRegistryEditor, "\uE8A7", () => TryAsync(() => shell.OpenRegistryEditor(key)));

    private static bool IsMissing(MenuItem item, string file) => item.Problems.Any(problem => problem.Kind is ReadProblemKind.FileMissing or ReadProblemKind.FileOutOfReach && problem.Detail == file);

    private static List<ItemField> Field(string label, string? value) => string.IsNullOrWhiteSpace(value) ? [] : [new ItemField(label, value)];

    private ItemAction Link(string text, string glyph, Uri link) => new(text, glyph, () => TryAsync(() => shell.OpenLink(link)));

    private Task ShowProperties(string file)
    {
        // The dialog belongs to this app and opens only from the thread of a window.
        try
        {
            shell.ShowProperties(file);
        }
        catch (IOException exception)
        {
            notify(Failure(exception));
        }

        return Task.CompletedTask;
    }

    private async Task ExportAsync(IReadOnlyList<RegistryLocation> keys)
    {
        var picker = new FileSavePicker(window) { SuggestedFileName = FileNameFor(keys[0]), DefaultFileExtension = ".reg" };
        picker.FileTypeChoices.Add(UiText.RegistrationFile, [".reg"]);
        if (await picker.PickSaveFileAsync() is not { Path: var path })
            return;

        await TryAsync(() =>
        {
            if (export.TextOf(keys) is not { } text)
                throw new KeyGoneException(keys[0]);

            // The Registry Editor writes its files in this encoding, and older ones read no other.
            File.WriteAllText(path, text, Encoding.Unicode);
            return new Notice(
                InfoBarSeverity.Success, UiText.Exported, path, new ItemAction(UiText.ShowInFolder, "", () => TryAsync(() => shell.ShowInFolder(path))));
        });
    }

    private static string FileNameFor(RegistryLocation key) => string.Join('_', key.Name.Split(Path.GetInvalidFileNameChars()));

    public static Notice Failure(Exception exception) => new(InfoBarSeverity.Error, UiText.ActionFailed, ErrorWording.Of(exception));

    private Task TryAsync(Action action) => TryAsync(() =>
    {
        action();
        return null;
    });

    /// <summary>Another program answers in its own time, so it is not asked in the thread of the window.</summary>
    private async Task TryAsync(Func<Notice?> action)
    {
        try
        {
            if (await Task.Run(action) is { } notice)
                notify(notice);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            notify(Failure(exception));
        }
    }
}
