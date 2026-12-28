using System.ComponentModel;
using System.Diagnostics;
using System.Runtime;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Desktop.News;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows.Watching;

namespace WinContextMenuEditor.Desktop.Watching;

/// <summary>The icon in the notification area: it waits for changes of the menus, tells of new items and of those that were turned on again, and
/// turns them off when the user says so, right there or under Settings. For anything else it opens the window.</summary>
internal sealed partial class IconProgram : IDisposable
{
    private const string TurnOff = "off";
    private const string TurnOn = "on";

    /// <summary>What came of switching items without the window.</summary>
    private enum Outcome
    {
        Done,

        /// <summary>Done, but Explorer has to be started again before it shows.</summary>
        AfterRestart,

        /// <summary>Done, and the modern menu shows it. The classic one does so only after Explorer was started again.</summary>
        ClassicAfterRestart,

        /// <summary>There is something the user has to see first.</summary>
        NeedsWindow,
        Failed,
    }



    private readonly AppParts _parts = new();
    private readonly MenuWatch _changes;
    private readonly NewsWatch _watch;
    private readonly NotifyIcon _icon;
    private readonly IToasts _toasts;

    /// <summary>One change of the menus at a time.</summary>
    private readonly Lock _changing = new();

    private IconProgram()
    {
        _toasts = _parts.Toasts;
        _changes = _parts.NewWatch();
        _watch = new NewsWatch(_changes, TimeProvider.System, Look);
        _icon = new NotifyIcon(WatchIcon.WindowName, UiText.AppName, Commands);
    }

    /// <returns>The exit code.</returns>
    public static int Run()
    {
        // One is enough, whichever copy of the app it is of.
        if (MessageWindow.Find(WatchIcon.WindowName, hearsAll: true).Count > 0)
            return 0;

        using var program = new IconProgram();
        var watching = new Thread(program._watch.Run) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
        watching.Start();
        program._icon.Run();
        program._watch.Stop();
        program._toasts.Clear();

        // A change that is under way comes to its end, and no other begins. A look is only cut short: whoever installs a newer version waits
        // for this process.
        program._changing.Enter();
        return 0;
    }

    // The other thread may still wait for changes. What it holds goes with the process.
    public void Dispose() => _icon.Dispose();

    private IconCommand[] Commands()
    {
        TakeLanguage();
        return
        [
            new(UiText.OpenApp, () => Open(WindowCall.Show), IsDefault: true),
            new(UiText.PauseWatching, Pause, IsChecked: _watch.IsPaused),
            new(Text: null, Run: null),
            new(UiText.QuitIcon, _icon.Quit),
        ];
    }

    /// <summary>The user may have chosen another one since: this process goes on for days.</summary>
    private void TakeLanguage()
    {
        UiText.Speak(_parts.Settings.Load().Language);
        _icon.Post(ShowTip);
    }

    private void Pause()
    {
        _watch.IsPaused = !_watch.IsPaused;
        ShowTip();
    }

    private void ShowTip() => _icon.Tip = _watch.IsPaused ? UiText.IconPaused : UiText.AppName;

    private void Open(WindowCall call)
    {
        // After a second click there may be a second start, which leaves it to the window of the first.
        if (WindowCalls.Tell(call))
            return;

        try
        {
            using var _ = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, call is WindowCall.ShowNews ? NewsActions.Argument : "") { UseShellExecute = false });
        }
        catch (Win32Exception exception)
        {
            TakeLanguage();
            Say(UiText.ActionFailed, ErrorWording.Of(exception));
        }
    }

    /// <summary>Runs on the thread that watches.</summary>
    private NewsLook Look(bool waitsForPrograms)
    {
        try
        {
            var look = _parts.NewNews().Look(waitsForPrograms);
            if (look.Untold.Count > 0)
            {
                TakeLanguage();
                Tell(look);
                WindowCalls.Tell(WindowCall.MenusChanged);
            }

            // Only whether there was something counts from here on, and the menus take a lot of room.
            return look with { Catalog = new MenuCatalog([], []) };
        }
        catch (Exception exception) when (exception is not (IOException or UnauthorizedAccessException))
        {
            // Whatever is wrong with one item of the menus, the icon does not end over it: the next change is another chance.
            throw new IOException(exception.Message, exception);
        }
        finally
        {
            // It is minutes or days until the next look.
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        }
    }

    private void Tell(NewsLook look)
    {
        var (items, news) = (MenuNews.ById(look.Catalog), look.Untold);
        var decision = _parts.NewNews().Decide(look, _parts.Settings.Load());
        NewsEntry[] off = [.. TurnedOff(decision.New), .. TurnedOff(decision.Again)];
        var (title, text) = NewsWording.Of(news, off, decision.LeftOn, items);
        if (off.Length > 0)
            Say(title, text, new ToastButton(off is [_] ? UiText.LeaveItOn : UiText.LeaveThemOn, TurnOn), off);
        else
            Say(title, text, CanBeTurnedOffHere(news, items) ? new ToastButton(UiText.TurnOff, TurnOff) : null, news);

        // One that cannot be changed is named with the news all the same, but not with those that are off.
        IReadOnlyList<NewsEntry> TurnedOff(IReadOnlyList<NewsEntry> waiting) =>
            waiting.Count > 0 && Switch(waiting, isOn: false, out var left, look.Catalog) is Outcome.Done or Outcome.ClassicAfterRestart ? MenuNews.Without(left, look.Catalog, waiting) : [];
    }

    /// <summary>What is turned off for all users is for the window: a question for administrator rights must not come out of nowhere.</summary>
    private static bool CanBeTurnedOffHere(IReadOnlyList<NewsEntry> news, IReadOnlyDictionary<string, MenuItem> items) =>
        news.Select(entry => entry.App).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1
        && news.All(entry => items.GetValueOrDefault(entry.Id) is { CanBeSwitched: true, NeedsAdministrator: false });

    private void Say(string title, string text, ToastButton? button = null, IReadOnlyList<NewsEntry>? news = null)
    {
        var buttons = new[] { button, news is null ? null : new ToastButton(UiText.ShowNews, "") }.OfType<ToastButton>().ToArray();
        if (!_toasts.Show(title, text, buttons, answer => OnAnswer(answer, news ?? [])))
            _icon.Post(() => _icon.Say(title, text, () => Open(news is null ? WindowCall.Show : WindowCall.ShowNews)));
    }

    /// <summary>Runs on a thread of Windows.</summary>
    private void OnAnswer(string answer, IReadOnlyList<NewsEntry> news)
    {
        TakeLanguage();
        var outcome = answer is TurnOff or TurnOn ? Switch(news, isOn: answer is TurnOn, out _) : Outcome.NeedsWindow;
        if (outcome is Outcome.Done or Outcome.AfterRestart or Outcome.ClassicAfterRestart)
        {
            if (answer is TurnOn)
                Forget(news);
            WindowCalls.Tell(WindowCall.MenusChanged);
        }

        switch (outcome)
        {
            case Outcome.NeedsWindow:
                _icon.Post(() => Open(news.Count > 0 ? WindowCall.ShowNews : WindowCall.Show));
                break;
            case Outcome.Failed:
                Say(UiText.NothingChanged, UiText.AccessDenied, news: news);
                break;
            case Outcome.AfterRestart or Outcome.ClassicAfterRestart:
                Say(TitleOf(news, isOn: answer is TurnOn), outcome is Outcome.AfterRestart ? UiText.AfterExplorerRestart : UiText.ClassicAfterExplorerRestart);
                break;
        }
    }

    /// <summary>Nothing is turned off for anybody else here.</summary>
    private static string TitleOf(IReadOnlyList<NewsEntry> news, bool isOn) => news switch
    {
        [var only] => isOn ? UiText.TurnedOn(NewsWording.NameOf(only)) : UiText.TurnedOffForUser(NewsWording.NameOf(only)),
        [{ App: { } app }, ..] => isOn ? UiText.AppTurnedOn(app, news.Count) : UiText.AppTurnedOffForUser(app, news.Count),
        _ => isOn ? UiText.SeveralTurnedOn(news.Count) : UiText.SeveralTurnedOffForUser(news.Count),
    };

    /// <summary>What the user has just allowed is nothing to look at any more, and the window does not offer to turn it off.</summary>
    private void Forget(IReadOnlyList<NewsEntry> news)
    {
        try
        {
            _parts.NewNews().Forget(news);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Then it stays in the list.
        }
    }

    /// <param name="left">What could not be changed, when the user was not asked about any of it.</param>
    /// <param name="catalog">The menus as they are when nobody was asked; null to read them, for an answer of the user.</param>
    private Outcome Switch(IReadOnlyList<NewsEntry> news, bool isOn, out IReadOnlyList<MenuItem> left, MenuCatalog? catalog = null)
    {
        var isAnswer = catalog is null;
        left = [];
        lock (_changing)
        {
            try
            {
                catalog ??= _parts.Reader.Read(new CatalogScope(HasAllTypes: true));
                var items = MenuNews.ById(catalog);
                List<MenuItem> there = [.. news.Select(entry => items.GetValueOrDefault(entry.Id)).OfType<MenuItem>()];
                var planner = new ChangePlanner(_parts.Registry, _parts.MenuFiles, _parts.Shortcuts, _parts.Types, catalog);
                var subject = there is [var only] ? only.Name : news.Select(entry => entry.App).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1 ? "" : news[0].App ?? "";
                var plan = isOn ? planner.TurnOn(there, subject) : news.All(entry => entry.WasOffByUser) ? planner.TurnOffAgain(there) : planner.ForSeveral(ChangeKind.TurnOff, there, subject);
                left = plan.LeftAlone;

                // Whoever has pressed the button for all of it is told in the window what stays.
                if (plan.NeedsAdministrator || plan.ReachesOtherApps || plan.LeftOut.Count > 0 || (isAnswer && left.Count > 0))
                    return Outcome.NeedsWindow;
                if (plan.Writes.Count == 0)
                    return Outcome.Done;

                var change = _parts.Runner.Make(plan);
                _parts.Shell.AnnounceMenusChanged();
                return change.RestartNeedIn(catalog) switch
                {
                    RestartNeed.None => Outcome.Done,
                    RestartNeed.OnlyForClassicMenu => Outcome.ClassicAfterRestart,
                    _ => Outcome.AfterRestart,
                };
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return Outcome.Failed;
            }
        }
    }
}
