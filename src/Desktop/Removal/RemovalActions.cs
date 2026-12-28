using Microsoft.UI.Xaml.Controls;

using WinContextMenuEditor.Application.Removal;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Infrastructure.Windows;

namespace WinContextMenuEditor.Desktop.Removal;

/// <summary>Removes what the app keeps, from its own window: for a copy that was not installed there is nothing else that would.</summary>
internal sealed class RemovalActions(OwnData data, Uninstaller uninstaller, ChangeActions changes, UserPreferences preferences, Action<Notice> notify, Func<Task> refresh)
{
    public Task RemoveAsync() => changes.ExclusivelyAsync(async () =>
    {
        // See QuietRemoval.
        if (Privileges.AreRaised)
        {
            notify(new Notice(InfoBarSeverity.Warning, UiText.DataStays, UiText.DataStaysHint));
            return;
        }

        var list = new RemovalList();
        var dialog = new RemovalDialog(list);
        var reading = list.ReadAsync(data, await changes.NoteOnRightsAsync(needsAdministrator: true));
        var isWanted = await changes.AskAsync(dialog);
        await reading;
        if (!isWanted || list.Plan is not { } plan)
            return;

        await Task.Run(() => data.Remove(plan));
        preferences.Reload();
        await refresh();
        notify(new Notice(InfoBarSeverity.Success, UiText.DataRemoved, uninstaller.IsThere ? UiText.DataRemovedInstalled : UiText.DataRemovedPortable));
    });
}
