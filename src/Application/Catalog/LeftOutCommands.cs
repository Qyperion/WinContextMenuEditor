using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>The classic menu shows packaged commands too. For each place Windows goes through them by the ids of their verbs and
/// stops at the first whose class is blocked: those after it are left out, though nothing turns them off.</summary>
/// <remarks>That is documented nowhere. It was seen on the menu of Windows 11 24H2, where the order of eight commands from as many
/// packages fits their ids and nothing else.</remarks>
internal static class LeftOutCommands
{
    /// <returns>The places by the ids of the commands that are left out there.</returns>
    public static ILookup<string, LeftOutPlace> Find(IEnumerable<PackagedCommand> commands, BlockedClasses blocked) =>
        (from command in commands
         from verb in command.Verbs
         group (Command: command, verb.Id) by verb.Place into place
         let inOrder = place.OrderBy(entry => entry.Id, StringComparer.OrdinalIgnoreCase).ToList()
         let stop = inOrder.FindIndex(entry => blocked.MarksOf(entry.Command.ClassId).Count > 0)
         where stop >= 0
         from after in inOrder.Skip(stop)
         where blocked.MarksOf(after.Command.ClassId).Count == 0
         select (after.Command.Id, Place: new LeftOutPlace(place.Key, inOrder[stop].Command.Name)))
        .Distinct().ToLookup(entry => entry.Id, entry => entry.Place);
}
