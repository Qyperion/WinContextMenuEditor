namespace WinContextMenuEditor.Application.Settings;

public interface ISettingsStore
{
    /// <returns>The defaults when nothing was saved, or what was saved cannot be read.</returns>
    UserSettings Load();

    /// <exception cref="IOException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    void Save(UserSettings settings);

    /// <summary>Tells where the window was when it was closed last. That is kept apart from the settings: nobody waits for the end of what is written while
    /// the window closes, so it must not be able to harm them.</summary>
    /// <returns>Null when nothing was kept, or it cannot be read.</returns>
    WindowPlace? LoadPlace();

    /// <exception cref="IOException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    void SavePlace(WindowPlace place);

    /// <summary>Forgets all that was saved, and leaves nothing of it behind.</summary>
    /// <exception cref="IOException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    void Clear();
}
