using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>The classes Windows is told not to load, for this user or for all. It turns off packaged commands and extensions of
/// the classic menu.</summary>
internal sealed class BlockedClasses
{
    private readonly ILookup<Guid, DisableMark> _marks;

    private BlockedClasses(ILookup<Guid, DisableMark> marks, bool isComplete)
    {
        _marks = marks;
        IsComplete = isComplete;
    }

    /// <summary>False when one of the two lists could not be read.</summary>
    public bool IsComplete { get; }

    /// <summary>A class may be listed for the user and for all.</summary>
    public IReadOnlyList<DisableMark> MarksOf(Guid classId) => [.. _marks[classId]];

    public static BlockedClasses Read(IRegistry registry, ICollection<ReadProblem> gaps)
    {
        var marks = new List<(Guid ClassId, DisableMark Mark)>();
        var isComplete = true;

        foreach (var hive in new[] { Hive.CurrentUser, Hive.LocalMachine })
        {
            var key = new RegistryLocation(hive, RegistryLocation.BlockedClasses);
            try
            {
                foreach (var name in registry.Read(key)?.Values.Keys ?? [])
                {
                    // Windows looks for the class by this name, in either case. Spelled in another way, it is not blocked.
                    if (ClassIds.Parse(name) is { } classId && string.Equals(name, ClassIds.Text(classId), StringComparison.OrdinalIgnoreCase))
                        marks.Add((classId, new DisableMark(DisableMarkKind.Blocked, key, name)));
                }
            }
            catch (UnauthorizedAccessException)
            {
                gaps.Add(new ReadProblem(ReadProblemKind.KeyUnreadable, key.ToString()));
                isComplete = false;
            }
        }

        return new BlockedClasses(marks.ToLookup(entry => entry.ClassId, entry => entry.Mark), isComplete);
    }
}
