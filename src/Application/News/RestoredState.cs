using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.OpenWith;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.News;

/// <summary>Tells whether an item is turned off once it was restored from a copy: in one are items that were on and items that were off, so the kind of
/// the change does not say it.</summary>
internal static class RestoredState
{
    /// <summary>What one key, value or file says of the item. Of several the last one here counts.</summary>
    private enum Sign
    {
        /// <summary>A mark, or the key beside the one where Windows looks, is not there.</summary>
        NotOff,

        /// <summary>One of them is, or the item is gone from where Windows looks.</summary>
        Off,

        /// <summary>The item is where Windows looks, whatever lies beside it.</summary>
        On,

        /// <summary>The user has a key that hides it, wherever it is.</summary>
        Hidden,
    }

    private static readonly IReadOnlyList<string> Marks = [.. VerbMarks.Names, CommandValues.TurnedOff, OpenWithPrograms.Mark];

    /// <param name="writes">Those to the item as a whole, in the order they were made.</param>
    /// <returns>Null when they turn nothing on or off.</returns>
    public static bool? IsOffAfter(IEnumerable<ChangeWrite> writes)
    {
        // The copy may have another mark than the item had, so one that is taken away does not say that the item is on.
        var signs = new Dictionary<string, Sign>(StringComparer.OrdinalIgnoreCase);
        foreach (var (place, sign) in writes.SelectMany(SignsOf))
            signs[place] = sign;
        return signs.Count == 0 ? null : signs.Values.Max() is Sign.Off or Sign.Hidden;
    }

    /// <summary>True for a write that puts a key where Windows does not look.</summary>
    public static bool PutsAside(ChangeWrite write) => write is KeyWrite { After: not null, Key: var key } && IsAside(key) is true;

    private static IEnumerable<(string Place, Sign Sign)> SignsOf(ChangeWrite write) => write switch
    {
        FileWrite { File.Path: var path, After: var content } =>
            [(write.Place, content is null ? Sign.NotOff : content.IsHidden || FileItemReader.ActivePathOf(path) != path ? Sign.Off : Sign.On)],
        ValueWrite { Key.IsBlockedClasses: true, After: var after } value => [(PlaceOf(value.Key, value.Name), after is null ? Sign.NotOff : Sign.Off)],
        ValueWrite { Key: { Hive: Hive.CurrentUser } key, Name: "", After: var after, Before: var before } when IsAside(key) is false && (UserMarks.Hides(key, "", after) || UserMarks.Hides(key, "", before)) =>
            [(PlaceOf(key, ""), after is null ? Sign.NotOff : UserMarks.Hides(key, "", after) ? Sign.Hidden : Sign.On)],
        KeyWrite { Key: { Hive: Hive.CurrentUser } key, After: var tree, Before: var old } when IsAside(key) is false && UserMarks.AreAll(key, (tree ?? old)!) =>
            [(PlaceOf(key, ""), tree?.Values.Any(value => UserMarks.Hides(key, value.Name, value.Value)) is true ? Sign.Hidden : Sign.NotOff)],
        RegistryWrite { Key: var key } when IsAside(key) is { } isAside =>
            [(write.Place, write is KeyWrite { After: null } ? (isAside ? Sign.NotOff : Sign.Off) : isAside ? Sign.Off : Sign.On)],
        ValueWrite { Key: var key, Name: var name } value when TurnsOff(key, name, value.Before) || TurnsOff(key, name, value.After) =>
            [(PlaceOf(key, name), TurnsOff(key, name, value.After) ? Sign.Off : Sign.NotOff)],
        KeyWrite { Key: var key, After: var tree } =>
            Marks.Select(name => (PlaceOf(key, name), tree?.Values.Any(value => TurnsOff(key, value.Name, value.Value) && Same(value.Name, name)) is true ? Sign.Off : Sign.NotOff)),
        _ => [],
    };

    /// <returns>Null for a key that is turned off by a value in it, and not by its place.</returns>
    private static bool? IsAside(RegistryLocation key) =>
        Same(key.Name, NewFileKeys.Template) || Same(key.Name, NewFileKeys.Aside) ? Same(key.Name, NewFileKeys.Aside)
        : key.Parent is { Name: var folder } && HandlerFolder.IsOne(folder) ? folder != HandlerFolder.Active(folder)
        : null;

    private static bool TurnsOff(RegistryLocation key, string name, RegistryValue? value) =>
        Same(key.Parent?.Path, RegistryLocation.ModernCommands.Path) ? value is not null && Same(name, CommandValues.TurnedOff)
        : Same(key.Parent?.Path, OpenWithPrograms.Root) ? value is not null && Same(name, OpenWithPrograms.Mark)
        : Same(key.Parent?.Path, RegistryLocation.CommandStore) && Same(name, VerbMarks.Handler) ? value is not null && ClassIds.Parse(value.Text) is null
        : VerbMarks.Hides(name, value);

    private static string PlaceOf(RegistryLocation key, string name) => $@"{key}\{name}";

    private static bool Same(string? one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);
}
