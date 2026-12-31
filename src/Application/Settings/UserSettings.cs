namespace WinContextMenuEditor.Application.Settings;

public enum AppTheme
{
    System,
    Light,
    Dark,
}

/// <summary>How the user wants to see the window.</summary>
public sealed record UserSettings
{
    public AppTheme Theme { get; init; }

    /// <summary>The one the app speaks, such as "uk-UA"; null for that of Windows. One it has no texts in counts as null.</summary>
    public string? Language { get; init; }

    /// <summary>One line per item instead of two.</summary>
    public bool IsCompact { get; init; }

    public bool HidesTurnedOff { get; init; }

    /// <summary>The app asks for a newer version each time it starts. Without it nothing is sent unless the user presses a button.</summary>
    public bool ChecksForUpdates { get; init; }

    /// <summary>The app does not look for new items when it starts. Each setting is off when nothing says otherwise: a file of an older
    /// version does not have them all.</summary>
    public bool IgnoresNewItems { get; init; }

    /// <summary>The icon in the notification area turns new items off as soon as it finds them, those that <see cref="News.MenuNews.CanWait"/>
    /// allows it for.</summary>
    public bool TurnsOffNewItems { get; init; }

    /// <summary>The icon turns off again what the user had turned off, as soon as it finds that something else has turned it on: see
    /// <see cref="News.MenuNews.CanBeTurnedOffAgain"/>.</summary>
    public bool TurnsOffAgain { get; init; }

    /// <summary>The version of the app that has told the user that it could not renew its part for the modern menu; null for none. It goes on to try.</summary>
    public string? NotRenewedIn { get; init; }

    /// <summary>The user has been told that the classic menu does not open first any more: see <see cref="Changes.FirstMenu.IsClassicLost"/>.</summary>
    public bool HasToldOfLostClassic { get; init; }
}
