using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;

using WinContextMenuEditor.Application.News;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>What the app has seen of the menus, in a file. Whatever is not exactly as it is written here counts as nothing: the app then
/// starts anew with the next look, and tells nobody of it.</summary>
/// <param name="path">The file. Beside it lies another one for as long as somebody changes it.</param>
public sealed partial class SeenMenusFile(string path) : ISeenMenus
{
    /// <summary>Raised when the same menus would be told of by other ids or in another way, or more of them is read: what an older version kept is no use
    /// then. On Windows for ARM64 the first version of this app took other items for turned off than the menu does, so the numbers there are others.</summary>
    private static readonly int Version = RuntimeInformation.OSArchitecture is Architecture.Arm64 ? 1003 : 3;

    /// <summary>The file of this app in the profile of the user.</summary>
    public static SeenMenusFile OfUser { get; } = new(Path.Combine(AppFolder.OfUser, "menus.json"));

    private string Folder => Path.GetDirectoryName(path)!; // a file always has a folder

    private string Temporary => path + ".new";

    public SeenMenus? Read()
    {
        try
        {
            var bytes = AppFolder.Try(() => File.Exists(path) ? File.ReadAllBytes(path) : null);
            return bytes is not null && JsonSerializer.Deserialize(bytes, SeenJson.Default.KeptMenus) is { } kept && kept.Version == Version ? kept.Menus : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public void Change(Func<SeenMenus?, SeenMenus?> change)
    {
        ArgumentNullException.ThrowIfNull(change);

        Directory.CreateDirectory(Folder);
        using (Lock())
        {
            if (change(Read()) is not { } changed)
                return;

            // Written aside first: a write that is cut short leaves what was there.
            File.WriteAllBytes(Temporary, JsonSerializer.SerializeToUtf8Bytes(new KeptMenus(Version, changed), SeenJson.Default.KeptMenus));
            AppFolder.Try(() =>
            {
                File.Move(Temporary, path, overwrite: true);
                return true;
            });
        }
    }

    public void Clear()
    {
        if (!Directory.Exists(Folder))
            return;

        using (Lock())
        {
            File.Delete(path);
            File.Delete(Temporary);
        }

        if (!Directory.EnumerateFileSystemEntries(Folder).Any())
            Directory.Delete(Folder);
    }

    /// <summary>A file that only one program can have open, and that is gone as soon as it lets go, also when it ends in the middle.</summary>
    private FileStream Lock() => AppFolder.Try(() => new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, bufferSize: 1, FileOptions.DeleteOnClose));

    private sealed record KeptMenus(int Version, SeenMenus Menus);

    [JsonSourceGenerationOptions(
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault, RespectNullableAnnotations = true, UseStringEnumConverter = true)]
    [JsonSerializable(typeof(KeptMenus))]
    private sealed partial class SeenJson : JsonSerializerContext;
}
