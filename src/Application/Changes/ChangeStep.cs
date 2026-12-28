using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Changes;

/// <summary>What some writes come to, for the user to read.</summary>
/// <param name="Place">The key or the file as it is before the step.</param>
public abstract record ChangeStep(string Place)
{
    public static IReadOnlyList<ChangeStep> Of(IReadOnlyList<ChangeWrite> writes)
    {
        ArgumentNullException.ThrowIfNull(writes);

        List<ChangeStep> steps = [];
        for (var index = 0; index < writes.Count; index++)
        {
            switch (writes[index])
            {
                case ValueWrite value:
                    steps.Add(new ValueChanged(value.Key, value.Name, value.Before, value.After));
                    break;
                case KeyWrite { After: { } tree } added when index + 1 < writes.Count && writes[index + 1] is KeyWrite { Before: not null } source && IsMove(source, added.Key, tree):
                    steps.Add(new KeyMoved(source.Key, added.Key));
                    index++;
                    break;
                case KeyWrite { After: { } tree } added:
                    steps.Add(new KeyAdded(added.Key, tree));
                    break;
                case KeyWrite { Before: { } tree } removed:
                    steps.Add(new KeyRemoved(removed.Key, tree));
                    break;
                case RightsWrite rights:
                    steps.Add(new RightsChanged(rights.Key, KeyLock.IsOn(rights.After)));
                    break;
                case FileWrite { Before: null, After: { } content } added when index + 1 < writes.Count && writes[index + 1] is FileWrite { Before: { } old, After: null } source && content == old:
                    steps.Add(new FileRenamed(source.File, added.File));
                    index++;
                    break;
                case FileWrite file:
                    steps.Add(new FileChanged(file.File, file.Before, file.After));
                    break;
                case GroupWrite group:
                    steps.Add(new GroupChanged(group.Group, IsAdded: group.After is not null));
                    break;
            }
        }

        return steps;
    }

    /// <summary>A key moves to the folder beside its own, or gets another name in its own. It is made anew first, and the old one
    /// deleted right after that.</summary>
    private static bool IsMove(KeyWrite from, RegistryLocation to, RegistryTree tree) =>
        !tree.IsEmpty && tree.HoldsSameAs(from.Before)
        && (from.Key.Parent == to.Parent
            || (from.Key.Parent?.Parent == to.Parent?.Parent && string.Equals(from.Key.Name, to.Name, StringComparison.OrdinalIgnoreCase)));
}

public abstract record KeyStep(RegistryLocation Key) : ChangeStep(Key.ToString());

public sealed record ValueChanged(RegistryLocation Key, string Name, RegistryValue? Before, RegistryValue? After) : KeyStep(Key);

public sealed record KeyMoved(RegistryLocation Key, RegistryLocation To) : KeyStep(Key);

public sealed record KeyAdded(RegistryLocation Key, RegistryTree Tree) : KeyStep(Key);

public sealed record KeyRemoved(RegistryLocation Key, RegistryTree Tree) : KeyStep(Key);

/// <param name="IsLocked">True when nobody may write to the key from now on.</param>
public sealed record RightsChanged(RegistryLocation Key, bool IsLocked) : KeyStep(Key);

public sealed record FileRenamed(MenuFile File, MenuFile To) : ChangeStep(File.ToString());

public sealed record FileChanged(MenuFile File, FileContent? Before, FileContent? After) : ChangeStep(File.ToString());

public sealed record GroupChanged(MenuFile Group, bool IsAdded) : ChangeStep(Group.ToString());
