using WinContextMenuEditor.Application.Settings;

namespace WinContextMenuEditor.UnitTests.TestSupport;

internal sealed class FakeSettings : ISettingsStore
{
    public UserSettings? Saved { get; private set; }

    /// <summary>True when nothing can be saved.</summary>
    public bool IsLocked { get; set; }

    public UserSettings Load() => Saved ?? new UserSettings();

    public void Save(UserSettings settings) => Saved = IsLocked ? throw new IOException("It is locked.") : settings;

    public WindowPlace? Place { get; private set; }

    public WindowPlace? LoadPlace() => Place;

    public void SavePlace(WindowPlace place) => Place = IsLocked ? throw new IOException("It is locked.") : place;

    public void Clear() => (Saved, Place) = (null, null);
}
