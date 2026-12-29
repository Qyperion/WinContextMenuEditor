using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Browsing;

/// <summary>Finds what removed apps have left behind in the menus.</summary>
public static class Leftovers
{
    /// <summary>What an item is a leftover for: its program, its library or its class is certainly not there any more, or all that an uninstaller has left of it is a
    /// key with a text.</summary>
    /// <returns>Null for any other item. One of Windows itself is none, and neither is one whose file is only out of reach, or one that works for
    /// everybody but this user.</returns>
    public static ReadProblem? ReasonOf(MenuItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        // Of a command of the user the whole goes, so nothing of it may work.
        var reasons = item.Parts.Select(ReasonOfPart).ToList();
        return reasons.TrueForAll(reason => reason is not null) ? reasons[0] : null;
    }

    private static ReadProblem? ReasonOfPart(MenuItem item) =>
        item.Owner.IsWindows || item.WorksAlone ? null : item.Problems.FirstOrDefault(problem => problem.Kind switch
        {
            ReadProblemKind.FileMissing => true,

            // A package that names a class and brings none is installed, whatever is wrong with it.
            ReadProblemKind.ClassNotRegistered => item is not PackagedItem,

            // Its text may be that of an app that is there: then it is no more than a command that does nothing.
            ReadProblemKind.NoAction => item is ShellVerb && item.Owner.Name is null,
            _ => false,
        });

    /// <summary>All of them by the folder that what is gone was in: an app has several files, but seldom several folders.</summary>
    internal static IEnumerable<LeftoverGroup> In(IEnumerable<MenuItem> items) => items
        .Select(item => (Item: item, Reason: ReasonOf(item))).Where(found => found.Reason is not null)
        .Select(found => new Leftover(found.Item, found.Reason!))
        .GroupBy(leftover => FolderOf(leftover.Reason), StringComparer.OrdinalIgnoreCase)
        .OrderBy(group => group.Key is null).ThenBy(group => group.Key, StringComparer.CurrentCultureIgnoreCase)
        .Select(group => new LeftoverGroup(group.Key, [.. group.OrderBy(leftover => leftover.Item.Menu).ThenBy(leftover => leftover.Item.Name, StringComparer.CurrentCultureIgnoreCase)]));

    private static string? FolderOf(ReadProblem reason) =>
        reason.Kind is ReadProblemKind.FileMissing && Path.GetDirectoryName(Environment.ExpandEnvironmentVariables(reason.Detail)) is { Length: > 0 } folder ? folder : null;
}

/// <param name="Reason">What of it is gone.</param>
public sealed record Leftover(MenuItem Item, ReadProblem Reason);

/// <param name="Folder">Null when only the name of what is gone is known.</param>
public sealed record LeftoverGroup(string? Folder, IReadOnlyList<Leftover> Leftovers) : ItemGroup([.. Leftovers.Select(leftover => leftover.Item)])
{
    /// <summary>Folders inside that of an app, whose names tell nothing of it.</summary>
    private static readonly HashSet<string> Inner = new(StringComparer.OrdinalIgnoreCase) { "app", "bin", "lib", "shell", "win32", "win64", "x64", "x86", "arm64" };

    /// <summary>What the folder is called, which is most often the name of the app.</summary>
    public string? Name
    {
        get
        {
            var names = Folder?.Split('\\', StringSplitOptions.RemoveEmptyEntries);
            return names?.LastOrDefault(name => !Inner.Contains(name) && !name.EndsWith(':')) ?? Folder;
        }
    }
}
