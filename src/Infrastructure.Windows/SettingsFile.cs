using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using WinContextMenuEditor.Application.Settings;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <param name="path">The file of the settings. What else is kept lies beside it.</param>
public sealed partial class SettingsFile(string path) : ISettingsStore
{
    /// <summary>The file of this app in the profile of the user.</summary>
    public static SettingsFile OfUser { get; } = new(Path.Combine(AppFolder.OfUser, "settings.json"));

    private string Folder => Path.GetDirectoryName(path)!; // a file always has a folder

    private string PlacePath => Path.Combine(Folder, "window.json");

    public UserSettings Load() => Read(path, SettingsJson.Default.UserSettings) ?? new UserSettings();

    public void Save(UserSettings settings) => Write(path, settings, SettingsJson.Default.UserSettings);

    public WindowPlace? LoadPlace() => Read(PlacePath, SettingsJson.Default.WindowPlace);

    public void SavePlace(WindowPlace place) => Write(PlacePath, place, SettingsJson.Default.WindowPlace);

    public void Clear()
    {
        if (!Directory.Exists(Folder))
            return;

        foreach (var file in new[] { path, PlacePath })
        {
            File.Delete(file);
            File.Delete(Aside(file));
        }

        if (!Directory.EnumerateFileSystemEntries(Folder).Any())
            Directory.Delete(Folder);
    }

    private static T? Read<T>(string file, JsonTypeInfo<T> type)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllBytes(file), type);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private void Write<T>(string file, T kept, JsonTypeInfo<T> type)
    {
        Directory.CreateDirectory(Folder);

        // Written aside first: a write that is cut short leaves what was there.
        File.WriteAllBytes(Aside(file), JsonSerializer.SerializeToUtf8Bytes(kept, type));
        File.Move(Aside(file), file, overwrite: true);
    }

    private static string Aside(string file) => file + ".new";

    [JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true, RespectRequiredConstructorParameters = true)]
    [JsonSerializable(typeof(UserSettings))]
    [JsonSerializable(typeof(WindowPlace))]
    private sealed partial class SettingsJson : JsonSerializerContext;
}
