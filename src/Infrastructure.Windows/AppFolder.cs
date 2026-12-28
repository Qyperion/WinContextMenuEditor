using System.Diagnostics;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>The folder of this app in the profile of the user, and what is common to all that lies in it.</summary>
/// <remarks>The window and the icon write and read there at the same time.</remarks>
internal static class AppFolder
{
    private static readonly TimeSpan TimeToWait = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan TimeBetweenTries = TimeSpan.FromMilliseconds(20);

    /// <summary>Names another folder, so that a check of the app leaves the one of the user alone.</summary>
    private const string OtherFolder = "WINCONTEXTMENUEDITOR_DATA";

    public static string OfUser { get; } = Environment.GetEnvironmentVariable(OtherFolder) is { Length: > 0 } other
        ? Path.GetFullPath(other)
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinContextMenuEditor");

    /// <summary>Waits while another copy of the app has the file. Windows also refuses a file that is about to be gone.</summary>
    public static T Try<T>(Func<T> action)
    {
        for (var since = Stopwatch.GetTimestamp(); ;)
        {
            try
            {
                return action();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException && Stopwatch.GetElapsedTime(since) < TimeToWait)
            {
                Thread.Sleep(TimeBetweenTries);
            }
        }
    }

    /// <summary>Deletes the folder and the one it lies in, each only when nothing is left there.</summary>
    public static void DeleteEmpty(string folder)
    {
        foreach (var path in new[] { folder, Path.GetDirectoryName(folder) }.OfType<string>())
        {
            if (!Directory.Exists(path) || Directory.EnumerateFileSystemEntries(path).Any())
                return;

            Directory.Delete(path);
        }
    }
}
