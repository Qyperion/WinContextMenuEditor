using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>What turns an item of all users off for this user alone, or has it shown only with Shift: a key of theirs at the same path with a mark in it. Windows
/// puts the keys of both hives together, and takes each value from that of the user first.</summary>
/// <remarks>A key with nothing else in it registers nothing, so it makes no item. It stays when the item is gone: should that come back with an update, it
/// is off as before. The mark for Shift is another matter: seen on the real menu, a key with nothing but that is shown with Shift, by its name.</remarks>
internal static class UserMarks
{
    private const string Shell = "shell";

    /// <summary>What Windows reads the class of an extension from.</summary>
    private const string Default = "";

    /// <summary>True for the key of an extension, where Windows looks, that is named by something else than its class.</summary>
    private static bool IsOfExtension(RegistryLocation key) =>
        key.Parent?.Name is { } folder && HandlerFolder.IsOne(folder) && folder == HandlerFolder.Active(folder) && ClassIds.Parse(key.Name) is null;

    private static bool IsOfCommand(RegistryLocation key) => string.Equals(key.Parent?.Name, Shell, StringComparison.OrdinalIgnoreCase);

    /// <summary>Tells of a value in the key of an item whether it alone keeps the item out of the menu.</summary>
    /// <param name="value">Null when it is not there.</param>
    public static bool Hides(RegistryLocation key, string name, RegistryValue? value) =>
        IsOfCommand(key) ? VerbMarks.Hides(name, value) : IsOfExtension(key) && name == Default && value is not null && ClassIds.Parse(value.Text) is null;

    /// <summary>True for the value that has a command shown only while Shift is held down. It alone does not keep it out of the menu.</summary>
    /// <param name="key">See <see cref="Hides"/>.</param>
    public static bool AsksForShift(RegistryLocation key, string name) => IsOfCommand(key) && string.Equals(name, CommandValues.Shift, StringComparison.OrdinalIgnoreCase);

    /// <summary>True when the key has nothing in it but what says whether and when its item is shown.</summary>
    /// <param name="key">Where it is.</param>
    public static bool AreAll(RegistryLocation key, RegistryTree tree) => tree.SubKeys.Count == 0
        && (IsOfCommand(key) ? tree.Values.All(value => VerbMarks.Names.Contains(value.Name, StringComparer.OrdinalIgnoreCase) || AsksForShift(key, value.Name))
            : IsOfExtension(key) && tree.Values.All(value => Hides(key, value.Name, value.Value)));

    /// <summary>True for a key of the user that makes no item of its own.</summary>
    /// <param name="isBesideOther">True when there is one of the same name for all users.</param>
    public static bool MakesNoItem(RegistryLocation key, RegistryKeyContent content, bool isBesideOther)
    {
        // Whatever else is in the key of an extension, without a class it adds nothing to that of all users.
        if (isBesideOther && IsOfExtension(key) && content.Values.TryGetValue(Default, out var stored))
            return Hides(key, Default, stored);

        return AreAll(key, Outline(content)) && (isBesideOther || content.Values.Any(value => Hides(key, value.Key, value.Value)));
    }

    /// <summary>What is right in a key, and only the names of what is deeper: nobody needs to be able to read that.</summary>
    private static RegistryTree Outline(RegistryKeyContent content) =>
        new([.. content.Values.Select(value => new NamedValue(value.Key, value.Value))], [.. content.SubKeys.Select(name => new NamedTree(name, RegistryTree.Empty))]);

    /// <summary>What hides an extension of all users from this one.</summary>
    /// <param name="extension">Its key where Windows looks, in either hive.</param>
    /// <returns>Null when nothing does. A key that cannot be read is told elsewhere.</returns>
    public static DisableMark? OfExtension(IRegistry registry, RegistryLocation extension)
    {
        var key = extension.In(Hive.CurrentUser);
        try
        {
            return registry.Read(key)?.Values.GetValueOrDefault(Default) is { } stored && Hides(key, Default, stored) ? new DisableMark(DisableMarkKind.ClassHidden, key, Default) : null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The keys of the user that hold a mark of the item and are none of its own.</summary>
    public static IEnumerable<RegistryLocation> KeysOf(ClassicMenuItem item) => item.DisableMarks
        .Where(mark => mark.Kind is not (DisableMarkKind.Blocked or DisableMarkKind.MovedAside)).Select(mark => mark.Key).Concat((item as ShellVerb)?.ShiftKeys ?? [])
        .Where(key => key.Hive is Hive.CurrentUser && !key.IsSameAs(item.Key) && !key.IsSameAs(item.OtherHiveKey))
        .DistinctBy(key => key.Path, StringComparer.OrdinalIgnoreCase);

    /// <summary>Turns an item off for the user, whichever hive has it.</summary>
    /// <param name="key">Its key where Windows looks, in either hive.</param>
    /// <param name="classId">The class of an extension: the mark names it, for whoever finds it there.</param>
    public static void Add(WriteList writes, RegistryLocation key, Guid? classId = null)
    {
        var ofUser = key.In(Hive.CurrentUser);
        if (IsOfExtension(key))
            writes.Set(ofUser, Default, RegistryValue.OfText($"-{(classId is { } id ? ClassIds.Text(id) : "")}"));
        else
            writes.Set(ofUser, VerbMarks.ForPrograms, RegistryValue.OfText(""));
    }

    /// <summary>Has Windows show a command to the user only while Shift is held down, whichever hive has it.</summary>
    public static void AskForShift(WriteList writes, RegistryLocation key) => writes.Set(key.In(Hive.CurrentUser), CommandValues.Shift, RegistryValue.OfText(""));

    /// <summary>Has it shown always again, as far as the user has asked for the other. A key that was there for nothing else goes.</summary>
    public static void AskForShiftNoMore(WriteList writes, RegistryLocation key)
    {
        var ofUser = key.In(Hive.CurrentUser);
        var names = writes.Registry.Read(ofUser)?.Values.Keys.Where(name => AsksForShift(ofUser, name)).ToList() ?? [];
        foreach (var name in names)
            writes.Set(ofUser, name, value: null);
        if (names.Count > 0)
            DeleteEmpty(writes, ofUser);
    }

    /// <summary>The class that a mark was made for; null when it names none.</summary>
    public static Guid? ClassIn(RegistryValue? mark) => ClassIds.Parse(mark?.Text?.TrimStart('-'));

    /// <summary>True when the user has turned the item off by a key of theirs.</summary>
    /// <param name="key">See <see cref="Add"/>.</param>
    public static bool AreAt(IRegistry registry, RegistryLocation key) => key.In(Hive.CurrentUser) is var ofUser && registry.Read(ofUser)?.Values.Any(value => Hides(ofUser, value.Key, value.Value)) is true;

    /// <summary>True when the user has a key there that is only about whether the item is shown.</summary>
    /// <param name="key">See <see cref="Add"/>.</param>
    public static bool AreAllAt(IRegistry registry, RegistryLocation key) => key.In(Hive.CurrentUser) is var ofUser && registry.Read(ofUser) is { } content && AreAll(ofUser, Outline(content));

    /// <summary>True when there is nothing in the key of the user, however deep, but such keys: whatever they are in, they say nothing of that.</summary>
    public static bool AreAllIn(IRegistry registry, RegistryLocation key) =>
        registry.Read(key) is { Values.Count: 0 } content && content.SubKeys.Select(key.Child).All(child => AreAllAt(registry, child) || AreAllIn(registry, child));

    /// <summary>Takes the marks of the user away, with the keys that were there for nothing else.</summary>
    /// <param name="key">See <see cref="Add"/>.</param>
    public static void TakeAway(WriteList writes, RegistryLocation key)
    {
        if (TakeOut(writes, key))
            DeleteEmpty(writes, key.In(Hive.CurrentUser));
    }

    /// <summary>Takes the marks of the user away and leaves the keys.</summary>
    /// <param name="key">See <see cref="Add"/>.</param>
    /// <returns>False when there were none.</returns>
    public static bool TakeOut(WriteList writes, RegistryLocation key)
    {
        var ofUser = key.In(Hive.CurrentUser);
        var marks = writes.Registry.Read(ofUser)?.Values.Where(value => Hides(ofUser, value.Key, value.Value)).Select(value => value.Key).ToList() ?? [];
        foreach (var name in marks)
            writes.Set(ofUser, name, value: null);
        return marks.Count > 0;
    }

    /// <summary>Takes away what hides an item that the user has just deleted: should it come back, it is a new one.</summary>
    /// <param name="key">Its key for all users, which is gone.</param>
    public static void TakeAwayOfGone(WriteList writes, RegistryLocation key)
    {
        // An extension that was put aside may have been registered again since, and is hidden still.
        var active = HandlerFolder.ActiveKeyOf(key);
        if (writes.Registry.Read(active) is not null || !AreAllAt(writes.Registry, active))
            return;

        TakeAway(writes, active);
        AskForShiftNoMore(writes, active);
    }

    /// <summary>Deletes the key and those above it as far as there is nothing in them: they were made for the mark.</summary>
    public static void DeleteEmpty(WriteList writes, RegistryLocation key)
    {
        for (var at = key; at.Path.Length > RegistryLocation.Classes.Length && writes.Registry.Read(at) is { Values.Count: 0, SubKeys.Count: 0 }; at = at.Parent!)
            writes.Delete(at);
    }
}
