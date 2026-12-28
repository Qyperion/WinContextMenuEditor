using Microsoft.Windows.Storage.Pickers;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.OpenWith;
using WinContextMenuEditor.Application.Policies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Desktop.Commands;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Special;

/// <summary>A switch above the list that is about the whole of a menu.</summary>
/// <param name="isEnabled">False when there is nothing to switch yet.</param>
internal sealed partial class PageOption(string text, string hint, bool isOn, bool isEnabled, bool needsAdministrator, Func<bool, Task> change) : ObservableObject
{
    public string Text => text;

    public string Hint => hint;

    public bool IsOn => isOn;

    public bool IsEnabled => isEnabled;

    public bool NeedsAdministrator => needsAdministrator;

    public async Task ChangeAsync(bool wanted)
    {
        await change(wanted);

        // Back to what there is, when the change was not made. When it was, the switch is gone with the old list.
        Notify(nameof(IsOn));
    }
}

/// <summary>What can be done in the menus that are no right-click on something: New, Send to, Open with and Win+X.</summary>
internal sealed class SpecialMenus(CommandTools tools, IFileTypes types, IMenuFiles files, IShortcuts shortcuts)
{
    private ChangeActions Changes => tools.Changes;

    /// <summary>What the button for something new says; null on a page that has none of its own.</summary>
    public static string? AddTextOf(ShownPage page) => page switch
    {
        NewFilesPage => UiText.AddNewFile,
        SendToPage => UiText.AddSendTo,
        OpenWithPage => UiText.AddOpenWith,
        WinXPage => UiText.AddWinX,
        _ => null,
    };

    /// <summary>True for a menu Windows gives every new user something in.</summary>
    public static bool HasDefaults(ShownPage page) => page is SendToPage or WinXPage;

    public Task BringBackDefaultsAsync(ShownPage page) => Changes.MakeAsync(planner => page is WinXPage ? planner.WinX.BringBackDefaults() : planner.SendTo.BringBackDefaults());

    public Task AddAsync(ShownPage page) => page switch
    {
        NewFilesPage => EditNewFileAsync(item: null),
        SendToPage => EditShortcutAsync(item: null, isOfWinX: false),
        WinXPage => EditShortcutAsync(item: null, isOfWinX: true),
        OpenWithPage => AddProgramAsync(),
        _ => Task.CompletedTask,
    };

    public IEnumerable<PageOption> OptionsOf(ShownPage page, MenuCatalog catalog)
    {
        switch (page)
        {
            case NewFilesPage:
                yield return new PageOption(
                    UiText.KeepOrder, catalog.NewFiles.IsThere ? UiText.KeepOrderHint : UiText.NoOrderYetHint, catalog.NewFiles.IsKept, catalog.NewFiles.IsThere, needsAdministrator: false,
                    isKept => Changes.MakeAsync(planner => planner.NewFiles.KeepOrder(isKept)));
                break;
            case SendToPage:
                yield return PolicyOption(MenuPolicy.NoDrivesInSendTo, UiText.DrivesInSendTo, UiText.DrivesInSendToHint, catalog);
                break;
            case OpenWithPage:
                yield return PolicyOption(MenuPolicy.NoStoreInOpenWith, UiText.StoreInOpenWith, UiText.StoreInOpenWithHint, catalog);
                break;
        }
    }

    /// <summary>What can be done with an item beside what every item has.</summary>
    public IEnumerable<ItemAction> For(MenuItem item)
    {
        if (item.Lock is null && item is NewFileItem file)
            yield return new ItemAction(UiText.EditSettings, "\uE70F", () => EditNewFileAsync(file));

        // Windows gives its own items under Win+X their names, and most of them lead to no file.
        if (item.Lock is null && item is SendToItem or WinXItem { IsOfWindows: false })
            yield return new ItemAction(UiText.EditSettings, "\uE70F", () => EditShortcutAsync((FileItem)item, isOfWinX: item is WinXItem));

        foreach (var (step, text, glyph) in new[] { (-1, UiText.MoveItemUp, "\uE70E"), (1, UiText.MoveItemDown, "\uE70D") })
        {
            if (CanMove(item, step))
                yield return new ItemAction(text, glyph, () => MoveAsync(item, step));
        }
    }

    public bool CanMove(MenuItem item, int step) => item switch
    {
        NewFileItem file => new NewFilePlanner(tools.Registry, ItemsOf<NewFileItem>()).CanMove(file, step),
        WinXItem shortcut => WinX.CanMove(shortcut, step),
        _ => false,
    };

    public Task MoveAsync(MenuItem item, int step) => Changes.MakeAsync(planner => item switch
    {
        NewFileItem file => planner.NewFiles.Move(file, step),
        WinXItem shortcut => planner.WinX.Move(shortcut, step),
        _ => throw new ArgumentOutOfRangeException(nameof(item)),
    });

    private WinXPlanner WinX => new(tools.Registry, files, shortcuts, ItemsOf<WinXItem>());

    /// <summary>The switch says what the user sees, the policy what they do not.</summary>
    private PageOption PolicyOption(MenuPolicy policy, string text, string hint, MenuCatalog catalog) => new(
        text, hint, isOn: !catalog.Policies.Contains(policy), isEnabled: true, needsAdministrator: true, isShown => Changes.MakeAsync(planner => planner.Set(policy, !isShown)));

    private List<T> ItemsOf<T>()
        where T : MenuItem => [.. (Changes.Catalog?.Items ?? []).OfType<T>()];

    private async Task EditShortcutAsync(FileItem? item, bool isOfWinX)
    {
        var dialog = new ShortcutDialog(tools, item, item is null && isOfWinX ? WinX.Groups : null);
        if (!await Changes.AskAsync(dialog) || dialog.Settings is not { } settings)
            return;

        var group = dialog.Group;
        await Changes.MakeAsync(planner => item switch
        {
            SendToItem target => planner.SendTo.Edit(target, settings),
            WinXItem shortcut => planner.WinX.Edit(shortcut, settings),
            _ => isOfWinX ? planner.WinX.Add(settings, group) : planner.SendTo.Add(settings),
        });
    }

    private async Task AddProgramAsync()
    {
        var picker = new FileOpenPicker(tools.Window);
        picker.FileTypeFilter.Add(".exe");
        if (await picker.PickSingleFileAsync() is not { Path: var program })
            return;

        if (new OpenWithPlanner(tools.Registry).Has(program))
        {
            Changes.Tell(UiText.ProgramIsThere, UiText.ProgramIsThereHint(Path.GetFileName(program)));
            return;
        }

        var name = await Task.Run(() => tools.Files.Describe(program)?.Description) ?? Path.GetFileName(program);
        await Changes.MakeAsync(planner => planner.OpenWith.Add(program, name));
    }

    private async Task EditNewFileAsync(NewFileItem? item)
    {
        var dialog = new NewFileDialog(tools, item, ItemsOf<NewFileItem>().Select(other => other.Extension).Concat(ItemsOf<PackagedNewFile>().Select(other => other.Extension)).ToList(), Changes.Catalog?.Extensions ?? []);
        if (!await Changes.AskAsync(dialog) || dialog.Settings is not { } settings)
            return;

        var nameNow = dialog.TypeName;
        await Changes.MakeAsync(planner => item is null ? planner.NewFiles.Add(settings, types, nameNow) : planner.NewFiles.Edit(item, settings));
    }
}
