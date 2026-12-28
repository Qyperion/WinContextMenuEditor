using System.Globalization;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.FileMenus;

/// <summary>Turns what the user makes of the menu under Win+X into writes of files. Its order is that of the names, from the bottom up, so
/// each name starts with a number.</summary>
/// <remarks>Each method fails as those of <see cref="ChangePlanner"/> do.</remarks>
/// <param name="items">Those of the menu, from its top.</param>
public sealed class WinXPlanner(IRegistry registry, IMenuFiles files, IShortcuts shortcuts, IReadOnlyList<WinXItem> items)
{
    internal const string AfterNumber = " - ";

    private const string GroupName = "Group";
    private const int UsualDigits = 2;

    /// <summary>The groups from the top of the menu, those without an item included.</summary>
    public IReadOnlyList<string> Groups => [.. FileItemReader.GroupsFromTop(files)];

    /// <param name="group">Null for a new one, at the top of the menu.</param>
    public ChangePlan Add(ShortcutSettings settings, string? group)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var writes = new WriteList(registry, files);
        var into = group ?? NewGroup();
        var name = $"{SendToPlanner.FileNameFor(settings.Name)}.lnk";
        Arrange(writes, into, [new Entry(new MenuFile(MenuFolder.WinX, $@"{into}\{name}"), name, new FileContent(shortcuts.Write(settings.Target, old: null, isForWinX: true), FileAttributes.Archive), settings.Name), .. EntriesOf(into)]);
        return SendToPlanner.Plan(ChangeKind.Add, settings.Name, writes);
    }

    /// <param name="after">Only what differs from the item is written.</param>
    public ChangePlan Edit(WinXItem item, ShortcutSettings after)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(after);

        var writes = new WriteList(registry, files);
        var before = ShortcutSettings.Of(item);
        if (after.Target != before.Target && item.IsShortcutToFile && files.Read(item.File) is { } content)
            writes.Set(item.File, content with { Bytes = shortcuts.Write(after.Target, content.Bytes, isForWinX: true) });

        // The mark of a shortcut knows nothing of its name.
        if (after.Name != before.Name)
            SetNames(writes, item.Group, names => names.Set(ActiveNameOf(item.File.Name), after.Name));
        return SendToPlanner.Plan(ChangeKind.Edit, after.Name, writes);
    }

    /// <summary>Moves an item by one, at the end of its group into the next one.</summary>
    /// <param name="step">Minus one for up, one for down.</param>
    public ChangePlan Move(WinXItem item, int step)
    {
        ArgumentNullException.ThrowIfNull(item);

        var writes = new WriteList(registry, files);
        var entries = EntriesOf(item.Group);
        var at = entries.FindIndex(entry => entry.File == item.File);
        var to = NeighborOf(entries, at, step);
        if (at >= 0 && to is { } place)
        {
            var moved = entries[at];
            entries.RemoveAt(at);
            entries.Insert(place, moved);
            Arrange(writes, item.Group, entries);
        }
        else if (at >= 0 && GroupBeside(item.Group, step) is { } next)
        {
            var moved = entries[at];
            entries.RemoveAt(at);
            var others = EntriesOf(next);
            others.Insert(step < 0 ? others.Count : 0, moved);
            Arrange(writes, next, others);
            Arrange(writes, item.Group, entries);
        }

        return SendToPlanner.Plan(ChangeKind.Move, item.Name, writes);
    }

    public bool CanMove(WinXItem item, int step)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (item.State is MenuItemState.Disabled)
            return false;

        var entries = EntriesOf(item.Group);
        return NeighborOf(entries, entries.FindIndex(entry => entry.File == item.File), step) is not null || GroupBeside(item.Group, step) is not null;
    }

    /// <summary>Puts back the items and groups Windows gives a new user, in their order. Those of the user stay, above them.</summary>
    public ChangePlan BringBackDefaults()
    {
        var writes = new WriteList(registry, files);
        var defaults = files.DefaultsOf(MenuFolder.WinX);
        var ofWindows = WindowsShortcuts.Read(files, shortcuts);
        foreach (var group in defaults.Where(entry => entry.File.Group is not null).GroupBy(entry => entry.File.Group!, StringComparer.OrdinalIgnoreCase))
        {
            var own = EntriesOf(group.Key).FindAll(entry => shortcuts.Read(entry.Content.Bytes) is not { } shortcut || !ofWindows.Contains(entry.File, shortcut));
            var names = FileNames.Read(group.FirstOrDefault(entry => !FileItemReader.IsItem(entry.File.Name))?.Content);
            var back = group.Where(entry => FileItemReader.IsShortcut(entry.File.Name)).OrderByDescending(entry => entry.File.Name, StringComparer.OrdinalIgnoreCase)
                .Select(entry => new Entry(entry.File, entry.File.Name, entry.Content, names.Of(entry.File.Name))).ToList();
            Arrange(writes, group.Key, [.. own, .. back], ownCount: own.Count);
        }

        // One that was moved into a group of the user is back in its own now.
        foreach (var item in items.Where(item => item.IsOfWindows && !defaults.Any(entry => string.Equals(entry.File.Group, item.Group, StringComparison.OrdinalIgnoreCase))))
            writes.Set(item.File, content: null);

        return SendToPlanner.Plan(ChangeKind.BringBackWinX, "", writes);
    }

    internal static void TurnOff(WriteList writes, WinXItem item) => writes.Rename(item.File, item.File.Name + WinXItem.Off);

    internal static void TurnOn(WriteList writes, WinXItem item) => writes.Rename(item.File, ActiveNameOf(item.File.Name));

    internal static void Delete(WriteList writes, WinXItem item)
    {
        writes.Set(item.File, content: null);
        SetNames(writes, item.Group, names => names.Set(ActiveNameOf(item.File.Name), name: null));
    }

    private static string ActiveNameOf(string name) => IsOff(name) ? name[..^WinXItem.Off.Length] : name;

    private static bool IsOff(string name) => name.EndsWith(WinXItem.Off, StringComparison.OrdinalIgnoreCase);

    /// <summary>The place of the next entry that is shown; null when there is none in the group.</summary>
    private static int? NeighborOf(List<Entry> entries, int at, int step)
    {
        for (var index = at + step; at >= 0 && index >= 0 && index < entries.Count; index += step)
        {
            if (!IsOff(entries[index].File.Name))
                return index;
        }

        return null;
    }

    private string? GroupBeside(string group, int step)
    {
        var groups = Groups.ToList();
        var at = groups.FindIndex(name => string.Equals(name, group, StringComparison.OrdinalIgnoreCase)) + step;
        return at >= 0 && at < groups.Count ? groups[at] : null;
    }

    private string NewGroup()
    {
        var there = Groups.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Enumerable.Range(1, int.MaxValue - 1).Select(number => string.Create(CultureInfo.InvariantCulture, $"{GroupName}{number}")).First(name => there.All(other => string.Compare(other, name, StringComparison.OrdinalIgnoreCase) < 0));
    }

    /// <summary>The files of a group from the top of the menu, those that are turned off among them.</summary>
    private List<Entry> EntriesOf(string group)
    {
        var names = FileNames.Read(files.Read(new MenuFile(MenuFolder.WinX, $@"{group}\{MenuFile.Names}")));
        return
        [
            .. files.FilesIn(MenuFolder.WinX, group).Where(FileItemReader.IsShortcut).OrderByDescending(ActiveNameOf, StringComparer.OrdinalIgnoreCase)
                .Select(name => new Entry(new MenuFile(MenuFolder.WinX, $@"{group}\{name}"), name, files.Read(new MenuFile(MenuFolder.WinX, $@"{group}\{name}"))!, names.Of(ActiveNameOf(name)))),
        ];
    }

    /// <summary>Gives the files the names that put them into this order, and takes along what they are called. As many names as can stay
    /// the same.</summary>
    /// <param name="wanted">From the top. Files of other groups and new ones may be among them; those of the group that are not are
    /// deleted.</param>
    /// <param name="ownCount">The number of those at the top that give way when the rest has to keep its names; null when none has to.</param>
    private void Arrange(WriteList writes, string group, List<Entry> wanted, int? ownCount = null)
    {
        var now = EntriesOf(group);
        var named = Named(wanted, ownCount);
        var after = named.ToDictionary(entry => $@"{group}\{entry.Name}", entry => entry.Entry, StringComparer.OrdinalIgnoreCase);

        // A name may pass from one file to another, so all that go are gone before the first comes.
        foreach (var entry in now.Where(entry => after.GetValueOrDefault(entry.File.Path)?.Content != entry.Content))
            writes.Set(entry.File, content: null);
        foreach (var (path, entry) in after)
            writes.Set(new MenuFile(MenuFolder.WinX, path), entry.Content);

        SetNames(writes, group, names =>
        {
            var active = named.Select(entry => ActiveNameOf(entry.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var gone in now.Select(entry => ActiveNameOf(entry.File.Name)).Where(name => !active.Contains(name)))
                names.Set(gone, name: null);
            foreach (var (name, entry) in named)
                names.Set(ActiveNameOf(name), entry.Title);
        });
    }

    private static List<(string Name, Entry Entry)> Named(List<Entry> wanted, int? ownCount)
    {
        var fromBottom = Enumerable.Reverse(wanted).ToList();
        var kept = ownCount is { } own ? fromBottom.Count - own : 0;
        var digits = wanted.Select(entry => entry.Name).Where(HasNumber).Min(StringComparer.OrdinalIgnoreCase)?.TakeWhile(char.IsAsciiDigit).Count() ?? UsualDigits;
        List<(string Name, Entry Entry)> named = [];
        for (var index = 0; index < fromBottom.Count; index++)
        {
            var (entry, last) = (fromBottom[index], index > 0 ? ActiveNameOf(named[index - 1].Name) : "");

            // The name stays when it comes after that of the entry below, and leaves room for those above.
            var isInOrder = string.Compare(ActiveNameOf(entry.Name), last, StringComparison.OrdinalIgnoreCase) > 0
                && (index < kept || fromBottom.Skip(index + 1).All(other => !HasNumber(other.Name) || string.Compare(ActiveNameOf(entry.Name), ActiveNameOf(other.Name), StringComparison.OrdinalIgnoreCase) < 0));
            named.Add((HasNumber(entry.Name) && isInOrder ? entry.Name : NameAfter(last, entry.Name, digits), entry));
        }

        // Where a number has no longer one after it, all are counted anew.
        return named.Zip(named.Skip(1)).All(pair => string.Compare(ActiveNameOf(pair.First.Name), ActiveNameOf(pair.Second.Name), StringComparison.OrdinalIgnoreCase) < 0)
            ? named
            : [.. fromBottom.Select((entry, index) => (Numbered(index + 1, UsualDigits, entry.Name), entry))];
    }

    /// <param name="last">The name below; empty for the first of all.</param>
    private static string NameAfter(string last, string name, int digits)
    {
        var number = last.TakeWhile(char.IsAsciiDigit).Count();
        return Numbered(int.TryParse(last.AsSpan(0, number), CultureInfo.InvariantCulture, out var below) ? below + 1 : 1, number > 0 ? number : digits, name);
    }

    private static string Numbered(int number, int digits, string name)
    {
        var rest = HasNumber(name) ? name[(name.IndexOf(AfterNumber, StringComparison.Ordinal) + AfterNumber.Length)..] : name;
        return number.ToString($"D{digits}", CultureInfo.InvariantCulture) + AfterNumber + rest;
    }

    private static bool HasNumber(string name) => char.IsAsciiDigit(name[0]) && name.Contains(AfterNumber, StringComparison.Ordinal);

    private static void SetNames(WriteList writes, string group, Action<FileNames> change)
    {
        var file = new MenuFile(MenuFolder.WinX, $@"{group}\{MenuFile.Names}");
        var before = writes.Files.Read(file);
        var names = FileNames.Read(before);
        change(names);

        // A name that is taken away needs no file to be made for it.
        if (before is not null || !names.IsEmpty)
            writes.Set(file, names.ToContent());
    }

    /// <param name="File">Where it is now, or would be with a number before its name.</param>
    /// <param name="Name">The name it has so far.</param>
    /// <param name="Title">What the menu calls it, as it is stored; null when that is the name of the file.</param>
    private sealed record Entry(MenuFile File, string Name, FileContent Content, string? Title);
}
