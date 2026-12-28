using Microsoft.UI.Xaml.Controls;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.News;

/// <summary>Looks for what other programs have added to the menus, says so once, and keeps the list of it until the user has looked at
/// it.</summary>
/// <param name="show">Shows the page with the list.</param>
internal sealed class NewsActions(MenuNews news, ChangeActions changes, TimeProvider clock, Action<Notice> notify, Func<Task> show)
{
    /// <summary>What the app is started with to show the list first.</summary>
    public const string Argument = "--news";

    private readonly NewsList _list = new();

    public event EventHandler? Changed;

    /// <inheritdoc cref="NewsList"/>
    public IReadOnlyList<NewsEntry> Entries => _list.Entries;

    /// <inheritdoc cref="NewsList.Count"/>
    public int Count => _list.Count;

    /// <summary>Compares the menus with what the app has seen last. The window stays usable meanwhile.</summary>
    public async Task LookAsync()
    {
        NewsLook look;
        try
        {
            look = await Task.Run(() => news.Look(waitsForPrograms: false));
        }
        catch (Exception)
        {
            // Whatever it was, nobody asked for this, and all the menus are in the window anyway.
            return;
        }

        Tell(_list.Take(look.News));
        if (look.Untold.Count > 0)
            notify(NoticeOf(look));
    }

    /// <summary>Takes what another part of the app has found.</summary>
    public async Task ReloadAsync()
    {
        var catalog = changes.Catalog;
        Tell(_list.Take(await Task.Run(() => catalog is null ? news.Read() : news.AsLeft(catalog, news.Read()))));
    }

    /// <summary>Finds out what the user has turned on since, in this window or elsewhere, before the menus are shown that have it on.</summary>
    public async Task RenewAsync(MenuCatalog catalog)
    {
        var entries = Entries;
        Tell(_list.Renew(await Task.Run(() => news.AsLeft(catalog, entries))));
    }

    /// <summary>The user looks at the list.</summary>
    public async Task LookedAsync()
    {
        var fresh = _list.Look();
        if (fresh.Count == 0)
            return;

        Changed?.Invoke(this, EventArgs.Empty);
        try
        {
            await Task.Run(() => news.Forget(fresh));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Then it is in the list again next time.
        }
    }

    private void Tell(bool hasChanged)
    {
        if (hasChanged)
            Changed?.Invoke(this, EventArgs.Empty);
    }

    private Notice NoticeOf(NewsLook look)
    {
        var items = MenuNews.ById(look.Catalog);
        var notice = new Notice(InfoBarSeverity.Informational, NewsWording.TitleSince(look.Untold, clock.GetUtcNow()), NewsWording.TextOf(look.Untold, items), new ItemAction(UiText.ShowNews, "", show));

        var again = MenuNews.OnAgain(look.Catalog, look.Untold);
        if (again.Count > 0)
        {
            var forAll = MenuNews.OnAgainForAll(look.Catalog, look.Untold);
            notice.Links.Add(new ItemAction(UiText.TurnOffAgain, "", () => changes.TurnOffAgainAsync(again, forAll)));
            return notice;
        }

        // Of several apps the user should see first what is whose.
        List<MenuItem> toTurnOff = [.. look.Untold.Select(entry => items.GetValueOrDefault(entry.Id)).OfType<MenuItem>().Where(item => item.CanBeSwitched)];
        if (toTurnOff.Count > 0 && look.Untold.Select(entry => entry.App).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1)
        {
            notice.Links.Add(toTurnOff is [var only]
                ? new ItemAction(UiText.TurnOff, "", () => changes.SwitchAsync(only, isOn: false))
                : new ItemAction(UiText.TurnAllOff, "", () => changes.SwitchAppAsync(look.Untold[0].App, toTurnOff, isOn: false)));
        }

        return notice;
    }
}
