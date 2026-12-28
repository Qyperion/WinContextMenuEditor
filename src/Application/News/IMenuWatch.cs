namespace WinContextMenuEditor.Application.News;

public enum WatchSignal
{
    /// <summary>Something has changed in the keys or the folders of the menus. It may have nothing to do with their items.</summary>
    Changed,

    /// <summary>Somebody has called <see cref="IMenuWatch.Wake"/>.</summary>
    Woken,

    TimeIsOver,
}

/// <summary>Has Windows tell when something changes where the items of the menus are kept. Nothing is looked at meanwhile.</summary>
public interface IMenuWatch
{
    /// <summary>Waits until something changes, or has changed since this returned last.</summary>
    /// <param name="time">Null to wait for as long as it takes.</param>
    WatchSignal Wait(TimeSpan? time);

    /// <summary>Ends the waiting. It may be called from any thread.</summary>
    void Wake();
}
