using System.Globalization;
using System.Text.Json;

using WinContextMenuEditor.Application.Changes;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>Keeps each change in a file of its own: one that is damaged takes no other with it.</summary>
public sealed class ChangeLogFolder(string path) : IChangeLog
{
    /// <summary>The folder of this app in the profile of the user.</summary>
    public static ChangeLogFolder OfUser { get; } = new(Path.Combine(AppFolder.OfUser, "history"));

    public ChangeHistory Read()
    {
        List<Change> changes = [];
        List<string> unreadable = [];
        string[] files;
        try
        {
            files = Files("*.json");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            files = [];
            unreadable.Add(path);
        }

        foreach (var file in files)
        {
            try
            {
                changes.Add(JsonSerializer.Deserialize(File.ReadAllBytes(file), ChangesJson.Default.Change) ?? throw new JsonException());
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
            {
                unreadable.Add(file);
            }
        }

        return new ChangeHistory(changes.OrderByDescending(change => change.Time).ToList(), unreadable);
    }

    public IReadOnlyList<Change> ReadSavedSince(DateTimeOffset time)
    {
        List<Change> changes = [];
        try
        {
            // To undo a change writes its record anew, so the time of the file tells when that was.
            foreach (var file in Files("*.json").Select(file => new FileInfo(file)).Where(file => file.LastWriteTimeUtc >= time.UtcDateTime).OrderBy(file => file.LastWriteTimeUtc))
            {
                try
                {
                    if (JsonSerializer.Deserialize(File.ReadAllBytes(file.FullName), ChangesJson.Default.Change) is { } change)
                        changes.Add(change);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
                {
                    // The history shows it as one that cannot be read.
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }

        return changes;
    }

    public DateTimeOffset? SavedAt(Guid id)
    {
        try
        {
            return Files($"*-{id:N}.json") is [var file, ..] ? new DateTimeOffset(File.GetLastWriteTimeUtc(file), TimeSpan.Zero) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void Save(Change change, DateTimeOffset? savedAt = null)
    {
        ArgumentNullException.ThrowIfNull(change);

        Directory.CreateDirectory(path);

        // Written aside first: a write that is cut short leaves the old record.
        var file = Path.Combine(path, string.Create(CultureInfo.InvariantCulture, $"{change.Time.UtcDateTime:yyyyMMdd-HHmmss}-{change.Id:N}.json"));
        var temporary = file + ".new";
        File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(change, ChangesJson.Default.Change));
        if (savedAt is { } time)
            File.SetLastWriteTimeUtc(temporary, time.UtcDateTime);
        AppFolder.Try(() =>
        {
            File.Move(temporary, file, overwrite: true);
            return true;
        });
    }

    public void Remove(Guid id)
    {
        foreach (var file in Files($"*-{id:N}.json"))
            File.Delete(file);
    }

    public void Clear()
    {
        // Those with another name were not made here.
        foreach (var file in Files("*.json").Concat(Files("*.json.new")))
            File.Delete(file);
        AppFolder.DeleteEmpty(path);
    }

    private string[] Files(string pattern)
    {
        try
        {
            return Directory.GetFiles(path, pattern);
        }
        catch (DirectoryNotFoundException)
        {
            return [];
        }
    }
}
