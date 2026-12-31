using WinContextMenuEditor.Application.Settings;

namespace WinContextMenuEditor.Desktop;

/// <summary>The settings in use. They hold for this run even when they could not be saved.</summary>
internal sealed class UserPreferences(ISettingsStore store, Action<Exception> savingFailed)
{
    private readonly List<Func<UserSettings, UserSettings>> _unsaved = [];
    private bool _isForgotten;

    public event EventHandler? Changed;

    public UserSettings Current { get; private set; } = store.Load();

    /// <summary>Where the window was when it was closed last; null when nobody knows.</summary>
    public WindowPlace? Place { get; } = store.LoadPlace();

    /// <summary>Takes the settings anew after what was saved is gone.</summary>
    public void Reload()
    {
        _isForgotten = true;
        _unsaved.Clear();
        Current = store.Load();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Whether to tell the user that the part for the modern menu could not be renewed. It is tried at each start, and they can do nothing about it.</summary>
    /// <returns>True only once for each version of the app.</returns>
    public bool TellsNotRenewed(string version)
    {
        if (Current.NotRenewedIn == version)
            return false;

        Change(settings => settings with { NotRenewedIn = version });
        return true;
    }

    /// <summary>Whether to tell the user that the classic menu does not open first any more. The page Settings goes on to say so.</summary>
    /// <returns>True only once.</returns>
    public bool TellsLostClassic()
    {
        if (Current.HasToldOfLostClassic)
            return false;

        Change(settings => settings with { HasToldOfLostClassic = true });
        return true;
    }

    /// <summary>Keeps where the window is, for the next start. It is about to close, so there is nobody to tell when that fails. Once the user has had
    /// removed what the app keeps, it leaves nothing new behind.</summary>
    public void Leave(WindowPlace place)
    {
        if (_isForgotten)
            return;

        try
        {
            store.SavePlace(place);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    public void Change(Func<UserSettings, UserSettings> change)
    {
        if (change(Current) == Current)
            return;

        // Another window may have saved settings of its own since: only what was changed in this one takes their place.
        _unsaved.Add(change);
        Current = _unsaved.Aggregate(store.Load(), (settings, unsaved) => unsaved(settings));
        Changed?.Invoke(this, EventArgs.Empty);
        try
        {
            store.Save(Current);
            _isForgotten = false;
            _unsaved.Clear();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            savingFailed(exception);
        }
    }
}
