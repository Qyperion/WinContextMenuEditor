using Microsoft.UI.Xaml.Controls;

using WinContextMenuEditor.Application.Changes;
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
        var note = await changes.NoteOnRightsAsync(needsAdministrator: true);
        (dialog.BringBack.Data, dialog.BringBack.Arrangement, dialog.BringBack.NoteOnRights) = (data, changes.Arrangement, note);
        var reading = list.ReadAsync(data, note);
        var isWanted = await changes.AskAsync(dialog);
        await reading;
        if (!isWanted || list.Plan is not { } plan)
            return;

        if (dialog.BringBack.Wanted is { } back)
        {
            var outcome = await changes.RunSeveralAsync(UiText.UndoingChanges, back.Changes.Count, next => data.BringBack(back, next));
            if (WhyNotAll(outcome) is { } trouble)
            {
                // Without the history the rest could not be brought back any more.
                await refresh();
                notify(trouble);
                return;
            }

            var isOfAllUsers = list.IsOfAllUsers; // only the thread of the window may ask
            plan = await Task.Run(() => data.Plan(isOfAllUsers));
        }

        await Task.Run(() => data.Remove(plan));
        preferences.Reload();
        await refresh();
        notify(new Notice(InfoBarSeverity.Success, UiText.DataRemoved, uninstaller.IsThere ? UiText.DataRemovedInstalled : UiText.DataRemovedPortable));
    });

    /// <returns>Null when all came back that could. What the user has seen in the list before is no part of the outcome.</returns>
    public static Notice? WhyNotAll(SeveralOutcome outcome)
    {
        if (outcome.StoppedBy is { } reason)
        {
            var notice = ChangeActions.NoticeOf(reason);
            return notice with { Title = outcome.Done.Count > 0 ? UiText.NotAllCameBack : notice.Title, Message = UiText.Sentences(notice.Message, UiText.NothingRemovedYet) };
        }

        return outcome.Left is [var left, ..] ? new Notice(InfoBarSeverity.Warning, UiText.NotAllCameBack, $"{ChangeWording.Of(left.Because)}{Environment.NewLine}{UiText.NothingRemovedYet}") : null;
    }
}
