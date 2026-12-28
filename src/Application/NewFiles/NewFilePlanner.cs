using System.Text;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.NewFiles;

/// <summary>What the user sets of an item of "New".</summary>
/// <param name="Extension">With its dot. It is the item, so it cannot be changed later.</param>
/// <param name="Icon">A file, with the number of the icon in it after a comma; empty for that of the type.</param>
/// <param name="Template">Null to leave what a new file has in it as it is.</param>
public sealed record NewFileSettings(string Extension, string Name, string Icon, NewFileTemplate? Template, bool IsAboveLine)
{
    public static NewFileSettings Of(NewFileItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new NewFileSettings(item.Extension, item.Name, item.StoredIcon, item.Template, item.IsAboveLine);
    }
}

/// <summary>Turns what the user makes of "New" into writes. What is added or changed is the user's own: their keys come before those of
/// all users.</summary>
/// <remarks>Each method fails as those of <see cref="ChangePlanner"/> do.</remarks>
public sealed class NewFilePlanner(IRegistry registry, IReadOnlyList<NewFileItem> items)
{
    /// <summary>What stands in the order. Windows shows an item of a package beside it, and one that it takes the place of would come back with a line in the list.</summary>
    private IEnumerable<NewFileItem> Shown => InOrder(items.Where(item => item is { State: not MenuItemState.Disabled, IsTakenByPackage: false }), NewFileOrder.Read(registry));

    /// <param name="nameNow">What Windows calls the type now; null when it has no name.</param>
    public ChangePlan Add(NewFileSettings settings, IFileTypes types, string? nameNow)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(types);

        var writes = new WriteList(registry);
        var itsClass = EnsureClass(writes, settings, types);
        if (settings.Name != nameNow)
            SetName(writes, itsClass, settings.Name);

        var key = OfUser(NewFileKeys.PathsOf(settings.Extension, itsClass: null, NewFileKeys.Template).Single());
        writes.EnsureKey(key);
        key = SetContent(writes, key, settings.Template ?? new NewFileTemplate(NewFileContent.Empty, ""), itsClass, settings.Extension);
        SetIcon(writes, key, settings.Icon);
        SetPosition(writes, key, settings.IsAboveLine);
        NewFileOrder.Tell(writes, settings.Extension, isShown: true);
        return Plan(ChangeKind.Add, settings.Name, writes);
    }

    /// <param name="after">Only what differs from the item is written.</param>
    public ChangePlan Edit(NewFileItem item, NewFileSettings after)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(after);

        var writes = new WriteList(registry);
        var (before, key) = (NewFileSettings.Of(item), item.Key.In(Hive.CurrentUser));
        if (after.Name != before.Name)
        {
            // A text of a library comes before the name of the type, but only as long as it is a reference to one.
            if (MergedKey.Read(registry, key.Path).Text(NewFileKeys.MenuText) is ['@', ..])
                writes.Set(key, NewFileKeys.MenuText, RegistryValue.OfText(""));
            SetName(writes, item.Class, after.Name);
        }

        if (after.Template is { } template && template != before.Template)
            key = SetContent(writes, key, template, item.Class, item.Extension);
        if (after.Icon != before.Icon)
            SetIcon(writes, key, after.Icon);
        if (after.IsAboveLine != before.IsAboveLine)
            SetPosition(writes, key, after.IsAboveLine);
        return Plan(ChangeKind.Edit, after.Name, writes);
    }

    /// <summary>Moves an item among those on its side of the line, and has the order stay.</summary>
    /// <param name="step">Minus one for up, one for down.</param>
    public ChangePlan Move(NewFileItem item, int step)
    {
        ArgumentNullException.ThrowIfNull(item);

        var shown = Shown.ToList();
        var at = shown.FindIndex(other => other.Id == item.Id);
        var to = at + step;
        var writes = new WriteList(registry);
        if (CanMove(item, step))
        {
            (shown[at], shown[to]) = (shown[to], shown[at]);
            NewFileOrder.Keep(writes, [.. shown.Select(other => other.Extension)]);
        }

        return Plan(ChangeKind.Move, item.Name, writes);
    }

    /// <summary>True when there is an item to change places with. The line between the two parts stays, and folders are always
    /// first.</summary>
    public bool CanMove(NewFileItem item, int step)
    {
        ArgumentNullException.ThrowIfNull(item);

        var shown = Shown.ToList();
        var at = shown.FindIndex(other => other.Id == item.Id);
        return NewFileOrder.Read(registry).IsThere && at >= 0 && at + step >= 0 && at + step < shown.Count && item.Extension != NewFileKeys.Folder
            && shown[at + step] is { Extension: not NewFileKeys.Folder } other && other.IsAboveLine == item.IsAboveLine;
    }

    /// <summary>True for those Windows puts above the line itself.</summary>
    public static bool IsAlwaysAboveLine(NewFileItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return NewFileKeys.IsAlwaysAbove(item.Extension);
    }

    public ChangePlan KeepOrder(bool isKept)
    {
        var writes = new WriteList(registry);
        if (isKept)
            NewFileOrder.Keep(writes, [.. Shown.Select(item => item.Extension)]);
        else
            NewFileOrder.LetGo(writes);

        return Plan(isKept ? ChangeKind.KeepOrder : ChangeKind.LetGoOfOrder, "", writes);
    }

    /// <summary>The items as the submenu has them, those that are turned off in the places they would have.</summary>
    public static IEnumerable<NewFileItem> InOrder(IEnumerable<NewFileItem> items, NewFileOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);

        var places = order.IsKept ? order.Extensions.Select((extension, index) => (extension, index)).DistinctBy(entry => entry.extension, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(entry => entry.extension, entry => entry.index, StringComparer.OrdinalIgnoreCase) : [];
        return items.OrderBy(item => item.Extension != NewFileKeys.Folder).ThenBy(item => !item.IsAboveLine)
            .ThenBy(item => places.GetValueOrDefault(item.Extension, int.MaxValue)).ThenBy(item => item.Extension, StringComparer.OrdinalIgnoreCase);
    }

    internal static void TurnOff(WriteList writes, NewFileItem item)
    {
        foreach (var key in item.Keys)
            writes.Move(key, key.Named(NewFileKeys.Aside));
        NewFileOrder.Tell(writes, item.Extension, isShown: false);
    }

    internal static void TurnOn(WriteList writes, NewFileItem item)
    {
        foreach (var key in item.Keys)
        {
            // An installer may have registered it again meanwhile. What it wrote is newer.
            if (!NewFileKeys.MakesAnItem(writes.Registry.Read(key.Named(NewFileKeys.Template))))
                writes.Move(key, key.Named(NewFileKeys.Template));
        }

        NewFileOrder.Tell(writes, item.Extension, isShown: !item.IsTakenByPackage);
    }

    internal static void Delete(WriteList writes, NewFileItem item)
    {
        foreach (var key in item.Keys)
            writes.Delete(key);

        // The class was made for the item, when there was none to take the name from.
        var itsClass = OfUser($@"{RegistryLocation.Classes}\{item.Class}");
        if (IsOwn(item.Class) && writes.Registry.Read(itsClass) is not null)
        {
            writes.Set(OfUser($@"{RegistryLocation.Classes}\{item.Extension}"), "", value: null);
            writes.Delete(itsClass);
        }

        NewFileOrder.Tell(writes, item.Extension, isShown: false);
    }

    private static ChangePlan Plan(ChangeKind kind, string subject, WriteList writes) => new(kind, subject, Items: [], writes.Writes, AlsoAffected: []);

    private static RegistryLocation OfUser(string path) => new(Hive.CurrentUser, path);

    private static bool IsOwn(string itsClass) => itsClass.StartsWith(OwnCommand.KeyPrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>Windows shows an item only for an extension whose class has a name. Where there is none, the program that opens such files
    /// has one, or else a class is made that only has a name.</summary>
    private static string EnsureClass(WriteList writes, NewFileSettings settings, IFileTypes types)
    {
        var extension = $@"{RegistryLocation.Classes}\{settings.Extension}";
        if (MergedKey.Read(writes.Registry, extension).Text("") is { Length: > 0 } registered && MergedKey.Read(writes.Registry, $@"{RegistryLocation.Classes}\{registered}").Exists)
            return registered;

        // The name of a program (Applications\…) is no name of a type.
        var itsClass = types.ClassOf(settings.Extension) is { } program && !program.Contains('\\', StringComparison.Ordinal) ? program : $"{OwnCommand.KeyPrefix}{settings.Extension[1..]}";
        writes.Set(OfUser(extension), "", RegistryValue.OfText(itsClass));
        writes.EnsureKey(OfUser($@"{RegistryLocation.Classes}\{itsClass}"));
        return itsClass;
    }

    private static void SetName(WriteList writes, string itsClass, string name) =>
        writes.Set(OfUser($@"{RegistryLocation.Classes}\{itsClass}"), IsOwn(itsClass) ? "" : NewFileKeys.TypeName, RegistryValue.OfText(name));

    private static void SetIcon(WriteList writes, RegistryLocation key, string icon) =>
        // In a key of all users one may be left that is empty here: then that of the type comes back.
        writes.Set(key, NewFileKeys.Icon, icon.Trim() is { Length: > 0 } path
            ? RegistryValue.OfText(path, CommandTokens.HasVariable(path) ? RegistryValueType.ExpandableText : RegistryValueType.Text)
            : writes.Registry.Read(key.In(Hive.LocalMachine))?.Values.ContainsKey(NewFileKeys.Icon) is true ? RegistryValue.OfText("") : null);

    private static void SetPosition(WriteList writes, RegistryLocation key, bool isAboveLine)
    {
        var position = key.Child(NewFileKeys.Position);
        if (isAboveLine)
        {
            writes.Set(position, NewFileKeys.AboveLine, RegistryValue.OfText(""));
            return;
        }

        foreach (var hive in new[] { Hive.CurrentUser, Hive.LocalMachine })
        {
            writes.Set(position.In(hive), NewFileKeys.AboveLine, value: null);
            if (RegistryTree.Read(writes.Registry, position.In(hive))?.IsEmpty is true)
                writes.Delete(position.In(hive));
        }
    }

    /// <summary>A file to copy comes before bytes, and bytes before nothing. What stands in the key of all users is outdone by that.</summary>
    /// <returns>The key the item comes from now.</returns>
    private static RegistryLocation SetContent(WriteList writes, RegistryLocation key, NewFileTemplate template, string itsClass, string extension)
    {
        var ofAll = writes.Registry.Read(key.In(Hive.LocalMachine))?.Values;
        switch (template.Content)
        {
            case NewFileContent.Copy:
                writes.Set(key, NewFileKeys.Copy, RegistryValue.OfText(template.Detail));
                break;
            case NewFileContent.Text when ofAll?.ContainsKey(NewFileKeys.Copy) is not true:
                writes.Set(key, NewFileKeys.Copy, value: null);
                writes.Set(key, NewFileKeys.Bytes, new RegistryValue(RegistryValueType.Binary, Encoding.UTF8.GetBytes(template.Detail)));
                break;
            case NewFileContent.Text:
                return SetTextOverCopy(writes, key, template, itsClass, extension);
            case NewFileContent.Empty when ofAll is not null && (ofAll.ContainsKey(NewFileKeys.Copy) || ofAll.ContainsKey(NewFileKeys.Bytes)):
                writes.Set(key, NewFileKeys.Copy, RegistryValue.OfText(""));
                break;
            case NewFileContent.Empty:
                writes.Set(key, NewFileKeys.Copy, value: null);
                writes.Set(key, NewFileKeys.Bytes, value: null);
                writes.Set(key, NewFileKeys.Empty, RegistryValue.OfText(""));
                break;
            default:
                throw new ArgumentException("Only its app can make such a file.", nameof(template));
        }

        return key;
    }

    /// <summary>Only the key by the name of the class comes before a file that all users copy.</summary>
    /// <exception cref="SharedTemplateException">The file is registered there itself.</exception>
    private static RegistryLocation SetTextOverCopy(WriteList writes, RegistryLocation key, NewFileTemplate template, string itsClass, string extension)
    {
        var first = OfUser(NewFileKeys.PathsOf(extension, itsClass, NewFileKeys.Template).First());
        if (string.Equals(first.Path, key.Path, StringComparison.OrdinalIgnoreCase))
            throw new SharedTemplateException(key.In(Hive.LocalMachine));

        writes.Set(first, NewFileKeys.Bytes, new RegistryValue(RegistryValueType.Binary, Encoding.UTF8.GetBytes(template.Detail)));
        foreach (var name in new[] { NewFileKeys.Icon, NewFileKeys.MenuText })
        {
            if ((ValueIn(key) ?? ValueIn(key.In(Hive.LocalMachine))) is { } stored)
                writes.Set(first, name, stored);

            RegistryValue? ValueIn(RegistryLocation place) => writes.Registry.Read(place)?.Values.GetValueOrDefault(name);
        }

        if (MergedKey.Read(writes.Registry, key.Child(NewFileKeys.Position).Path).Has(NewFileKeys.AboveLine))
            SetPosition(writes, first, isAboveLine: true);
        return first;
    }
}
