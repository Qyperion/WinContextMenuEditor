using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.OpenWith;

/// <summary>The programs that are registered by the names of their files. Windows offers each of them for any file, unless its key says
/// not to.</summary>
internal sealed class OpenWithPrograms(IRegistry registry, ItemTexts texts, FileOwners owners)
{
    public const string Folder = "Applications";
    public const string Mark = "NoOpenWith";
    public const string Root = $@"{RegistryLocation.Classes}\{Folder}";

    private const string Command = "command";

    /// <summary>Only those Windows can start: many keys are there for nothing but to keep a program out.</summary>
    /// <param name="gaps">Takes the keys that could not be read.</param>
    public IEnumerable<OpenWithItem> Read(List<ReadProblem> gaps)
    {
        var programs = MergedKey.Read(registry, Root);
        gaps.AddRange(programs.Problems);
        return programs.SubKeys.Distinct(StringComparer.OrdinalIgnoreCase).Select(name => Program(name, gaps)).OfType<OpenWithItem>();
    }

    /// <returns>Null when nothing is registered to start.</returns>
    public string? NameOf(string file) => Program(file, [])?.Name;

    /// <summary>The key by which a program is offered.</summary>
    public static RegistryLocation KeyOf(string file, Hive hive) => new(hive, $@"{Root}\{Path.GetFileName(file)}");

    /// <summary>True for a program that is there only because the user has opened a file with it: Windows registers it then, with nothing
    /// but its command. Programs tell more of themselves.</summary>
    public static bool IsPickedByUser(IRegistry registry, OpenWithItem program) =>
        program is { Key.Hive: Hive.CurrentUser, OtherHiveKey: null } && registry.Read(program.Key) is { Values.Count: 0, SubKeys: [_] }
        && registry.Read(program.Key.Child("shell")) is { Values.Count: 0, SubKeys: [_] };

    /// <param name="only">See <see cref="MergedKey.Read"/>.</param>
    /// <returns>Null when nothing is registered to start.</returns>
    public static string? CommandOf(IRegistry registry, string name, Hive? only = null)
    {
        var shell = MergedKey.Read(registry, $@"{Root}\{name}\shell", only);
        var verbs = new[] { shell.Text(""), DoubleClick.Open }.OfType<string>().Concat(shell.SubKeys.Order(StringComparer.OrdinalIgnoreCase));
        return verbs.Where(verb => verb.Length > 0).Select(verb => shell.Child(verb).Child(Command).Text("")).FirstOrDefault(command => !string.IsNullOrWhiteSpace(command));
    }

    private OpenWithItem? Program(string name, List<ReadProblem> gaps)
    {
        var key = MergedKey.Read(registry, $@"{Root}\{name}");
        if (key.Problems.Concat(key.Child("shell").Problems).ToList() is [_, ..] unreadable)
        {
            gaps.AddRange(unreadable);
            return null;
        }

        // A command of the program that is off for the user has its mark in a key of theirs, which says nothing of the program itself.
        List<RegistryLocation> keys = [.. key.Locations.Where((place, index) => index > 0 || key.Locations.Count == 1 || !UserMarks.AreAllIn(registry, place))];
        if (CommandOf(registry, name) is not { } command || keys is not [var first, ..])
            return null;

        var program = owners.OfCommand(command);

        // Windows takes the name from the key only when the program is the one the key is named after.
        var isItsKey = string.Equals(Path.GetFileName(program?.App.File), name, StringComparison.OrdinalIgnoreCase);
        return new OpenWithItem
        {
            Key = first,
            OtherHiveKey = keys.ElementAtOrDefault(1),
            Name = (isItsKey ? texts.Shown(key.Text("FriendlyAppName")) : null) ?? program?.Description ?? name,
            Owner = KeyMaker.OwnerOf(registry, keys, program?.App ?? OwnerApp.Unknown, program?.Problem),
            Icon = program?.Icon,
            Command = command,
            DisableMarks = [.. key.All(Mark).Select(stored => new DisableMark(DisableMarkKind.NoOpenWith, stored.Key, stored.Name))],
            WorksAlone = program is { Problem: not null } && keys.Contains(new RegistryLocation(Hive.LocalMachine, $@"{Root}\{name}"))
                && CommandOf(registry, name, Hive.LocalMachine) is { } ofAll && owners.OfCommand(ofAll) is not { Problem: not null },
            Problems = program?.Problem is { } problem ? [problem] : [],
        };
    }
}

/// <summary>Turns what the user makes of "Open with" into writes.</summary>
public sealed class OpenWithPlanner(IRegistry registry)
{
    /// <summary>True when the program has a place in the list already, turned off or not.</summary>
    public bool Has(string program) => OpenWithPrograms.CommandOf(registry, Path.GetFileName(program)) is not null;

    /// <param name="program">The path of a program.</param>
    /// <param name="name">What it is called in the history.</param>
    public ChangePlan Add(string program, string name)
    {
        var writes = new WriteList(registry);
        writes.Set(OpenWithPrograms.KeyOf(program, Hive.CurrentUser).Child(@"shell\open\command"), "", new CommandLine(program, "\"%1\"").For(MenuPlace.AllFiles));
        return new ChangePlan(ChangeKind.Add, name, Items: [], writes.Writes, AlsoAffected: []);
    }
}
