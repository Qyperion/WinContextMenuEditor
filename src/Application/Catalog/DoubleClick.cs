using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>Finds the command that a double-click runs. It is the default command of the first class that has one, by the rules seen on
/// the menu of Windows 11 24H2: the first that its <c>shell</c> key names, else <c>open</c>, else the first by name, passing over what is not
/// shown. A class whose <c>shell</c> key names only what is not there has none, and neither has one whose default command is told never to be it:
/// Windows does not look for another there.</summary>
internal static class DoubleClick
{
    public const string Open = "open";

    private const string Never = "NeverDefault";

    /// <summary>What turns a command off that a class makes: see <see cref="StoredCommand"/>.</summary>
    private static readonly string[] WhatTurnsOff = [VerbMarks.Handler, VerbMarks.HideByFeature];

    /// <summary>What Windows opens a shortcut with, and one to a page. The second adds its own "Open" to the menu, and that one is the default there, not what the keys have.</summary>
    private static readonly Guid[] ShortcutClasses = [new("00021401-0000-0000-C000-000000000046"), new("FBF23B40-E3F0-101B-8488-00AA003E56F8")];

    private static readonly string[] Classes = RegistryLocation.Classes.Split('\\');

    /// <summary>What folders and drives are opened by: Windows tells the first two to have no such command, so it is that of all folders.</summary>
    public static IReadOnlyList<MenuPlace> OfFolders { get; } = [MenuPlace.Directory, MenuPlace.Drive, MenuPlace.Folder];

    /// <summary>True for a place that is opened by a command of its own or by that of all folders. Nothing is clicked in an empty space, and
    /// what all files have comes after the program that opens them.</summary>
    public static bool Opens(MenuPlace place) => !place.IsFileType && !place.IsBackground && place != MenuPlace.AllFiles && place != MenuPlace.AllObjects;

    /// <summary>True for the command that opens folders, drives and the rest of what is no file.</summary>
    public static bool OpensFolders(IRegistry registry, ShellVerb verb)
    {
        if (!Opens(verb.Place))
            return false;

        try
        {
            return Opening.IsNamed(verb, Open) || MenuKeys.IsNamedToOpen(registry, verb.Key)
                || (verb.Place == MenuPlace.Folder && OfClass(registry, KeysOf(verb.Place)) is { } command && Opening.IsNamed(verb, command));
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <summary>The same as <see cref="Of"/> for those that may not be able to read one of the keys.</summary>
    /// <returns>Null when no command opens them.</returns>
    public static Opening? Read(IRegistry registry, IReadOnlyList<MenuPlace> classes)
    {
        try
        {
            return Of(registry, classes) is { } found ? new Opening([found.Class], found.Command) : null;
        }
        catch (UnauthorizedAccessException)
        {
            return new Opening(classes, Command: null);
        }
    }

    /// <param name="classes">In the order Windows asks them.</param>
    /// <returns>Null when none of them has a command.</returns>
    public static (MenuPlace Class, string Command)? Of(IRegistry registry, IReadOnlyList<MenuPlace> classes)
    {
        foreach (var place in classes)
        {
            if (OfClass(registry, KeysOf(place)) is { } command)
                return (place, command);
        }

        // With no default at all Windows takes the first of the menu, also one that is told never to be it.
        return classes.Where(place => !IsOpenedByItsClass(registry, KeysOf(place))).Select(place => (Class: place, Command: CommandsOf(registry, KeysOf(place)).Find(command => IsShown(registry, KeysOf(place), command))))
            .FirstOrDefault(found => found.Command is not null)
            is { Command: { } first } found ? (found.Class, first) : null;
    }

    /// <param name="shells">The <c>shell</c> key of a class in each hive that counts, that of the user first.</param>
    /// <returns>Null when the class leaves it to the next one.</returns>
    public static string? OfClass(IRegistry registry, params IReadOnlyList<RegistryLocation> shells)
    {
        if (IsOpenedByItsClass(registry, shells))
            return null;

        var commands = CommandsOf(registry, shells);
        List<string> named = [];
        if (shells.Select(shell => registry.Read(shell)?.Values.GetValueOrDefault("")?.Text).FirstOrDefault(text => text is not null) is { } names && !string.IsNullOrWhiteSpace(names))
        {
            named = [.. names.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries).Select(Find).OfType<string>()];
            if (named.Count == 0)
                return null;
        }

        var found = named.Concat(new[] { Find(Open) }.OfType<string>()).Concat(commands).FirstOrDefault(command => IsShown(registry, shells, command));
        return found is null || Has(registry, shells, found, Never) ? null : found;

        string? Find(string name) => commands.Find(command => string.Equals(command, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>True when a double-click on files, or on a folder of a kind, does the same after the writes, whatever they are for. What opens the other folders
    /// and the drives is known and left alone, so these are looked at only for what is hidden there from the user: for all users the helper does it.</summary>
    /// <exception cref="ChangeConflictException">The registry is not as the writes take it.</exception>
    public static bool IsKept(IRegistry registry, IReadOnlyList<ChangeWrite> writes)
    {
        var shells = writes.OfType<RegistryWrite>().Select(write => ShellOf(write.Key)).OfType<RegistryLocation>().DistinctBy(shell => shell.Path, StringComparer.OrdinalIgnoreCase)
            .Where(shell => !IsBesideTheProgram(shell) && (!OfFolders.Contains(PlaceOf(shell)) || writes.Any(write => HidesForUser(registry, write, shell)))).ToList();
        if (shells.Count == 0)
            return true;

        var after = new WriteList(registry);
        foreach (var write in writes.OfType<RegistryWrite>())
            after.Add(write);

        try
        {
            return shells.TrueForAll(shell =>
            {
                // What this user has of their own says nothing of the others: for them only that of all users counts.
                var ofAll = shell.In(Hive.LocalMachine);
                return (IsSameOf([shell.In(Hive.CurrentUser), ofAll]) && IsSameOf([ofAll])) || (!OfFolders.Contains(PlaceOf(shell)) && !IsOfFiles(registry, PlaceOf(shell).ClassKey));
            });
        }
        catch (UnauthorizedAccessException)
        {
            // Nobody can tell then, and what is known to open files is not switched anyway.
            return true;
        }

        bool IsSameOf(RegistryLocation[] keys)
        {
            var command = OfClass(registry, keys);
            return string.Equals(command, OfClass(after.Registry, keys), StringComparison.OrdinalIgnoreCase)
                // Without its class the command is still the one, but does nothing. A mark that the menu passes over beside a class may still mean something to whoever else starts it.
                && (command is null || WhatTurnsOff.All(name => ValueOf(registry, keys, command, name) == ValueOf(after.Registry, keys, command, name)));
        }
    }

    /// <summary>True for a write that turns a command of all users off for this one, or has it shown only with Shift: a double-click passes over it either way. One that
    /// something else has hidden may come back.</summary>
    private static bool HidesForUser(IRegistry registry, ChangeWrite write, RegistryLocation shell) =>
        write is ValueWrite { Key: { Hive: Hive.CurrentUser } key } value && string.Equals(key.Parent?.Path, shell.Path, StringComparison.OrdinalIgnoreCase)
        && (UserMarks.Hides(key, value.Name, value.After) || (value.After is not null && UserMarks.AsksForShift(key, value.Name))) && registry.Read(key.In(Hive.LocalMachine)) is not null;

    /// <summary>The class whose commands the files of a class have. Where that one names its current version, Windows takes them from there, but only when there are some: seen on
    /// its menu.</summary>
    public static string CurrentOf(IRegistry registry, string name) =>
        MergedKey.Read(registry, $@"{RegistryLocation.Classes}\{name}\CurVer").Text("") is { Length: > 0 } current && MergedKey.Read(registry, $@"{RegistryLocation.Classes}\{current}\shell").Exists ? current : name;

    /// <summary>True for a class that files have. Others are only named by a submenu, which has its entries there, or are something else altogether.</summary>
    private static bool IsOfFiles(IRegistry registry, string name)
    {
        if (name.StartsWith('.') || FileType.Of(new MenuPlace(name)) is not null)
            return true;

        var chosen = new RegistryLocation(Hive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts");
        return new[] { Hive.CurrentUser, Hive.LocalMachine }.Select(hive => new RegistryLocation(hive, RegistryLocation.Classes))
            .SelectMany(classes => (registry.Read(classes)?.SubKeys ?? []).Where(key => key.StartsWith('.')).Select(classes.Child))
            .Any(extension => Is(registry.Read(extension)?.Values.GetValueOrDefault("")?.Text) || registry.Read(extension.Child("OpenWithProgids"))?.Values.Keys.Any(Is) is true)
            || (registry.Read(chosen)?.SubKeys ?? []).Any(extension => Is(registry.Read(chosen.Child(extension).Child("UserChoice"))?.Values.GetValueOrDefault("ProgId")?.Text));

        bool Is(string? other) => !string.IsNullOrEmpty(other) && (string.Equals(other, name, StringComparison.OrdinalIgnoreCase) || string.Equals(CurrentOf(registry, other), name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The key with the commands of a class that a double-click may take one from; null for anything else.</summary>
    public static RegistryLocation? ShellOf(RegistryLocation key)
    {
        var names = key.Path.Split('\\');
        var shell = Array.FindIndex(names, name => string.Equals(name, "shell", StringComparison.OrdinalIgnoreCase));
        if (shell <= Classes.Length || !names.AsSpan(0, Classes.Length).SequenceEqual(Classes, StringComparer.OrdinalIgnoreCase))
            return null;

        // What all files have comes after the program that opens them, and nothing is clicked in an empty space.
        var place = new MenuPlace(string.Join('\\', names[Classes.Length..shell]));
        return place.IsFileType || OfFolders.Contains(place) ? key with { Path = string.Join('\\', names[..(shell + 1)]) } : null;
    }

    /// <summary>True for what a type has beside its program: nothing of it is ever run by a double-click. A kind of folders comes before all others.</summary>
    public static bool IsBesideTheProgram(RegistryLocation shell) =>
        FileType.Of(PlaceOf(shell)) is { } own && !own.IsKindOfFolder && !FileType.Special.Contains(own);

    private static MenuPlace PlaceOf(RegistryLocation shell) => new(shell.Parent!.Path[(RegistryLocation.Classes.Length + 1)..]);

    /// <summary>True for shortcuts: what one leads to is opened, whichever commands they have, also when there is only one.</summary>
    public static bool IsOpenedByItsClass(IRegistry registry, params IReadOnlyList<RegistryLocation> shells) =>
        shells.Any(shell => registry.Read(shell.Parent!)?.Values.ContainsKey("IsShortcut") is true)
        && shells.Select(shell => registry.Read(shell.Parent!.Child("CLSID"))?.Values.GetValueOrDefault("")?.Text).FirstOrDefault(text => text is not null) is { } text && ClassIds.Parse(text) is { } itsClass && ShortcutClasses.Contains(itsClass);

    private static bool IsShown(IRegistry registry, IReadOnlyList<RegistryLocation> shells, string command)
    {
        var values = shells.Select(shell => registry.Read(shell.Child(command))?.Values).OfType<IReadOnlyDictionary<string, RegistryValue>>().ToList();
        return !values.Exists(all => all.ContainsKey(CommandValues.Shift)) && !VerbMarks.AreIn(name => values.Select(all => all.GetValueOrDefault(name)).FirstOrDefault(value => value is not null));
    }

    private static RegistryValue? ValueOf(IRegistry registry, IReadOnlyList<RegistryLocation> shells, string command, string name) =>
        shells.Select(shell => registry.Read(shell.Child(command))?.Values.GetValueOrDefault(name)).FirstOrDefault(value => value is not null);

    private static bool Has(IRegistry registry, IReadOnlyList<RegistryLocation> shells, string command, string name) =>
        shells.Any(shell => registry.Read(shell.Child(command))?.Values.ContainsKey(name) is true);

    private static List<string> CommandsOf(IRegistry registry, IReadOnlyList<RegistryLocation> shells) =>
        [.. shells.SelectMany(shell => registry.Read(shell)?.SubKeys ?? []).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];

    public static RegistryLocation[] KeysOf(MenuPlace place) =>
        [.. new[] { Hive.CurrentUser, Hive.LocalMachine }.Select(hive => new RegistryLocation(hive, $@"{RegistryLocation.Classes}\{place.ClassKey}\shell"))];
}

/// <summary>The command that a double-click runs.</summary>
/// <param name="Classes">Where it is.</param>
/// <param name="Command">Null when it may be any of them: a key that decides it could not be read.</param>
internal sealed record Opening(IReadOnlyList<MenuPlace> Classes, string? Command)
{
    public bool IsIt(ClassicMenuItem item) => item is ShellVerb && Classes.Contains(item.Place) && (Command is null || IsNamed(item, Command));

    public static bool IsNamed(ClassicMenuItem item, string command) => string.Equals(item.Key.Name, command, StringComparison.OrdinalIgnoreCase);
}
