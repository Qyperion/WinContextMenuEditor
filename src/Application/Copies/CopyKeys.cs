using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.OpenWith;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Copies;

/// <summary>The keys of the user that may be written from a copy. A copy is a file from anywhere, so whatever is not named here is refused.
/// For all users <see cref="MenuKeys"/> decides, as for every other change.</summary>
internal static class CopyKeys
{
    private static readonly string[] Classes = RegistryLocation.Classes.Split('\\');
    public static readonly string[] OfModernMenu = ["MUIVerb", "Icon", CommandValues.IconOnDark];

    /// <summary>True when all of the writes may be made. What a double-click does must be the same after them.</summary>
    /// <param name="writes">Those for the user and those for all.</param>
    public static bool Allow(IRegistry registry, IReadOnlyList<ChangeWrite> writes)
    {
        var ofUser = writes.OfType<RegistryWrite>().Where(write => !write.IsOfMachine).ToList();
        var deleted = ofUser.OfType<KeyWrite>().Select(write => write.Before).OfType<RegistryTree>().ToList();
        var named = ofUser.FindAll(write => IsOfMenu(registry, write, deleted));
        return MenuKeys.Allow(registry, [.. writes.OfType<RegistryWrite>().Where(write => write.IsOfMachine)])
            && ofUser.TrueForAll(write => (named.Contains(write) || IsOnTheWay(write, named)) && !MenuKeys.IsNamedToOpen(registry, write.Key))
            && writes.Where(write => write is not RegistryWrite).All(IsOfFiles)
            && KeepsDoubleClicks(registry, writes, ofUser);
    }

    /// <summary>True for an item of the classic menu that may be in a copy, in the hive of the user at least.</summary>
    /// <param name="key">The key of the item, or one in it.</param>
    public static bool HoldsItem(string key)
    {
        var names = key.Split('\\');
        return Array.TrueForAll(names, MenuKeys.IsKeyName) && (MenuKeys.IsInItem(names) || MenuKeys.ItemOfType(names) is not null || IsOwnOfWhatRuns(names));
    }

    /// <summary>True for the key of an item of files, whether they run or not, in which a copy may turn that off for the user. Nothing else of it is let in
    /// where <see cref="HoldsItem"/> does not say so.</summary>
    public static bool HoldsMark(RegistryLocation key)
    {
        var names = key.Path.Split('\\');
        return key.Hive is Hive.CurrentUser && Array.TrueForAll(names, MenuKeys.IsKeyName) && MenuKeys.IsItemOfFiles(names);
    }

    /// <summary>True when there is nothing in the key but what turns its item off or has it shown only with Shift, or nothing at all.</summary>
    public static bool AreMarks(RegistryLocation key, CopiedKey copied) => copied.Keys.Count == 0
        && UserMarks.AreAll(key, new RegistryTree([.. copied.Values.Select(value => new NamedValue(value.Name, value.Text is { } text ? RegistryValue.OfText(text, value.Type) : new RegistryValue(value.Type, value.Bytes ?? [])))], []));

    /// <summary>The class this app makes for an extension that has none, so that "New" has a name to show.</summary>
    public static bool IsOwnClass(string name) => name.StartsWith(OwnCommand.KeyPrefix, StringComparison.OrdinalIgnoreCase) && MenuKeys.IsKeyName(name);

    /// <param name="deleted">What the writes take away. A key that is moved keeps the rights it has; a copy knows of none.</param>
    private static bool IsOfMenu(IRegistry registry, RegistryWrite write, List<RegistryTree> deleted)
    {
        var (path, names) = (write.Key.Path, write.Key.Path.Split('\\'));
        if (!Array.TrueForAll(names, MenuKeys.IsKeyName))
            return false;

        return write switch
        {
            RightsWrite rights => rights.Key == NewFileOrder.Key && (rights.After == KeyLock.On(rights.Before) || rights.After == KeyLock.Off(rights.Before)),
            ValueWrite value when !MenuKeys.IsValueName(value.Name) || !MenuKeys.IsPlain(value.After) => false,
            KeyWrite { After: { } tree } when (tree.Rights is not null && !deleted.Contains(tree)) || !MenuKeys.IsPlain(tree, depth: 0) => false,
            _ when HoldsItem(path) || MenuKeys.IsOfNewFiles(names) || IsOwnInModernMenu(write.Key) || IsMark(write) => true,
            ValueWrite value => IsOfMenu(registry, value, names),
            KeyWrite { After: var tree } => FirstMenu.Decides(write.Key) && tree is null or { IsEmpty: true }
                // A program is added, but none that is there is changed: files may be opened by it.
                || (MenuKeys.IsProgram(names) && tree is not null && OpenWithPrograms.CommandOf(registry, names[^1]) is null),
            _ => false,
        };
    }

    /// <summary>True for a write that only turns an item off for the user, has it shown to them only with Shift, or lets it be shown again. A value that another program
    /// has there for anything else is neither written nor taken away.</summary>
    private static bool IsMark(RegistryWrite write)
    {
        return HoldsMark(write.Key) && write switch
        {
            ValueWrite { Name: var name } value => IsNoneOrHides(name, value.Before) && IsNoneOrHides(name, value.After),
            KeyWrite key => IsEmptyOrHides(key.Before) && IsEmptyOrHides(key.After),
            _ => false,
        };

        bool IsNoneOrHides(string name, RegistryValue? value) => value is null || UserMarks.Hides(write.Key, name, value) || UserMarks.AsksForShift(write.Key, name);

        bool IsEmptyOrHides(RegistryTree? tree) => tree is null || (UserMarks.AreAll(write.Key, tree) && tree.Values.All(value => IsNoneOrHides(value.Name, value.Value)));
    }

    private static bool IsOfMenu(IRegistry registry, ValueWrite write, string[] names)
    {
        var (key, name) = (write.Key, write.Name);
        return (key == RegistryLocation.ModernMenu && Is(OfModernMenu))
            || (key.IsBlockedClasses && ClassIds.Parse(name) is not null)
            || (FirstMenu.Decides(key) && name.Length == 0 && write.After is null or { Text: "" })
            || (key == NewFileOrder.Key && write.After is { Type: RegistryValueType.Texts or RegistryValueType.Binary })
            || (MenuKeys.IsProgram(names) && Is(OpenWithPrograms.Mark))
            || KnownAppMenus.IsSwitched(write)
            || ArrangedMenu.IsSwitched(write)
            || (IsClass(names) && write.After is null or { Type: RegistryValueType.Text or RegistryValueType.ExpandableText } && (Is(NewFileKeys.TypeName)
                || (name.Length == 0 && (IsOwnClass(names[^1]) || (FileFilter.IsExtension(names[^1]) && write.After?.Text is { } itsClass && IsOwnClass(itsClass) && HasNoClass(registry, key))))));

        bool Is(params ReadOnlySpan<string> known) => known.Contains(name, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>With a class the files may be opened by another program than before.</summary>
    private static bool HasNoClass(IRegistry registry, RegistryLocation extension) => string.IsNullOrEmpty(MergedKey.Read(registry, extension.Path).Text(""));

    private static bool IsClass(string[] names) => names.Length == Classes.Length + 1 && names.AsSpan(0, Classes.Length).SequenceEqual(Classes, StringComparer.OrdinalIgnoreCase);

    private static bool IsOwnInModernMenu(RegistryLocation key)
    {
        var start = $@"{RegistryLocation.ModernCommands.Path}\{OwnCommand.KeyPrefix}";
        return key.Path.Length > start.Length && key.Path.StartsWith(start, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>What programs and shortcuts have in their menus Windows asks for before it gives rights to something, so of those only the
    /// commands of this app are let in.</summary>
    private static bool IsOwnOfWhatRuns(string[] names)
    {
        var shell = Array.FindIndex(names, name => string.Equals(name, "shell", StringComparison.OrdinalIgnoreCase));
        return shell > Classes.Length && names.Length > shell + 1 && names.AsSpan(0, Classes.Length).SequenceEqual(Classes, StringComparer.OrdinalIgnoreCase)
            && names[shell + 1].StartsWith(OwnCommand.KeyPrefix, StringComparison.OrdinalIgnoreCase)
            && MenuKeys.IsOfWhatRuns(new MenuPlace(string.Join('\\', names[Classes.Length..shell])));
    }

    /// <summary>A key with nothing in it is made only for what lies in it, and goes when that does.</summary>
    private static bool IsOnTheWay(RegistryWrite write, List<RegistryWrite> named) =>
        write is KeyWrite { After: null or { IsEmpty: true, Rights: null }, Before: null or { IsEmpty: true } } && named.Exists(other => MenuKeys.IsAtOrIn(other.Key, write.Key));

    private static bool IsOfFiles(ChangeWrite write) => write switch
    {
        FileWrite { File: var file } => IsFile(file.Folder, file.Path) || string.Equals(file.Name, MenuFile.Names, StringComparison.OrdinalIgnoreCase),
        GroupWrite { Group: { Folder: MenuFolder.WinX, Path: var path } } => MenuKeys.IsKeyName(path),
        _ => false,
    };

    /// <summary>True for the path of a file that is an item of its menu.</summary>
    public static bool IsFile(MenuFolder folder, string path) => folder switch
    {
        MenuFolder.SendTo => MenuKeys.IsKeyName(path) && FileMenus.FileItemReader.IsItem(path) && !path.Contains('/', StringComparison.Ordinal),
        _ => path.Split('\\') is [var group, var name] && MenuKeys.IsKeyName(group) && MenuKeys.IsKeyName(name) && FileMenus.FileItemReader.IsShortcut(name) && !path.Contains('/', StringComparison.Ordinal),
    };

    private static bool KeepsDoubleClicks(IRegistry registry, IReadOnlyList<ChangeWrite> writes, List<RegistryWrite> ofUser)
    {
        var shells = ofUser.Select(write => DoubleClick.ShellOf(write.Key)).OfType<RegistryLocation>().DistinctBy(shell => shell.Path, StringComparer.OrdinalIgnoreCase).ToList();
        if (shells.Count == 0)
            return true;

        var after = new WriteList(registry);
        foreach (var write in writes.OfType<RegistryWrite>())
            after.Add(write);

        return shells.TrueForAll(shell =>
        {
            RegistryLocation[] both = [shell, shell.In(Hive.LocalMachine)];
            if (both.Any(half => registry.Read(half.Parent!)?.Values.ContainsKey("URL Protocol") is true))
                return false;

            if (DoubleClick.IsBesideTheProgram(shell))
                return true;

            var before = DoubleClick.OfClass(registry, both);
            return string.Equals(before, DoubleClick.OfClass(after.Registry, both), StringComparison.OrdinalIgnoreCase)
                && (before is null || !ofUser.Exists(write => MenuKeys.IsAtOrIn(write.Key, shell.Child(before))));
        });
    }
}
