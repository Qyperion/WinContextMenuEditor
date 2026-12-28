using Microsoft.UI.Xaml.Controls;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Application.Updates;
using WinContextMenuEditor.Desktop.Items;

namespace WinContextMenuEditor.Desktop.Settings;

/// <summary>Asks for a newer version and leads to its page. Nothing is asked before the user wants it.</summary>
internal sealed class UpdateActions(UpdateCheck check, IShell shell, Action<Notice> notify)
{
    private UpdateAnswer? _answer;
    private Task<UpdateAnswer>? _asking;

    public string Version => check.Own.ToString();

    /// <summary>True when a newer version is known of.</summary>
    public bool HasNewer => _answer is { State: UpdateState.Newer };

    public string StateText => this switch
    {
        { _asking: not null } => UiText.UpdateAsking,
        { _answer: { State: UpdateState.Newer, Version: { } version } } => UiText.NewerVersion(version.ToString()),
        { _answer.State: UpdateState.Current } => UiText.UpdateCurrent,
        { _answer.State: UpdateState.NoRelease } => UiText.UpdateNoRelease,
        { _answer.State: UpdateState.Unknown } => UiText.UpdateUnknown,
        _ => UiText.UpdateNotAsked,
    };

    public async Task AskAsync()
    {
        // Off the thread of the window from the start: to look for the proxy of the network may take a while.
        _asking ??= Task.Run(check.AskAsync);
        _answer = await _asking;
        _asking = null;
    }

    /// <summary>Says something only when there is a newer version: nobody asked for anything else.</summary>
    public async Task AskAtStartAsync()
    {
        await AskAsync();
        if (HasNewer)
            notify(new Notice(InfoBarSeverity.Informational, StateText, UiText.NewerVersionHint, new ItemAction(UiText.OpenReleasePage, "", OpenPageAsync)));
    }

    public Task OpenPageAsync()
    {
        if (_answer?.Page is { } page)
            Open(page);
        return Task.CompletedTask;
    }

    public void Open(Uri link)
    {
        try
        {
            shell.OpenLink(link);
        }
        catch (IOException exception)
        {
            notify(ItemActions.Failure(exception));
        }
    }
}
