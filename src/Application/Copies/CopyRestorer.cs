using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.OpenWith;
using WinContextMenuEditor.Application.Policies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Copies;

/// <summary>Makes items what they are in a copy. What is so already is not written, so an item that takes no writes has not changed.</summary>
/// <remarks>Nothing is deleted but what the item left where it was: a half that a program has added since, for all users or for this one,
/// stays.</remarks>
/// <param name="order">The order of "New" in the copy.</param>
/// <param name="ofPackages">The extensions that a package has an item of "New" for.</param>
/// <param name="icons">Those kept for commands, which are in no copy.</param>
internal sealed class CopyRestorer(WriteList writes, CopyForm form, IReadOnlyList<string> order, IReadOnlyCollection<string> ofPackages, IAppIcons? icons)
{
    /// <param name="now">The file that is the item now, wherever under Win+X it was moved; null for any other item, or when it is gone.</param>
    /// <exception cref="UnauthorizedAccessException">A part of what is there now may not be read.</exception>
    /// <exception cref="IOException">A file could not be read, or a shortcut not be made.</exception>
    public void Restore(CopiedItem item, MenuFile? now)
    {
        switch (item)
        {
            case CopiedClassic classic:
                Restore(classic);
                break;
            case CopiedModern modern:
                var ofModern = RegistryLocation.ModernCommands.Child(modern.Name);
                Sync(ofModern, WithoutMissingIcons(ofModern, modern.Key));
                break;
            case CopiedModernMenu menu:
                foreach (var name in CopyKeys.OfModernMenu)
                    Sync(RegistryLocation.ModernMenu, name, menu.Values.FirstOrDefault(value => value.Name == name));
                break;
            case CopiedPackaged packaged:
                Block(packaged.ClassId, packaged.Blocked);
                break;
            case CopiedStoreCommand command:
                Restore(command);
                break;
            case CopiedNewFile file:
                Restore(file);
                break;
            case CopiedFile file:
                Restore(file, now);
                break;
            case CopiedOpenWith program:
                Restore(program);
                break;
            case CopiedBlock block:
                Block(block.ClassId, block.Blocked);
                break;
            case CopiedPolicy policy when policy.Policy.IsSetIn(writes.Registry) != policy.IsSet:
                Add(policy.Policy.Set(writes.Registry, policy.IsSet));
                break;
            case CopiedFirstMenu first when new FirstMenu(writes.Registry) is var menus && menus.Registered != first.Menu:
                Add(menus.Open(first.Menu));
                break;
            case CopiedOrder copied:
                Restore(copied);
                break;
            case CopiedAppMenu { Menu: { } menu } app:
                foreach (var option in app.Switches)
                    AppMenuSettings.Switch(writes, option.In(menu)!, option.IsOn);
                break;
            case CopiedMenuSwitch { Option: { } option, IsOn: var isOn }:
                ArrangedMenu.Set(writes, option, isOn);
                break;
        }
    }

    private void Restore(CopiedClassic item)
    {
        foreach (var isForAll in new[] { false, true })
        {
            var parts = item.Parts.Where(part => part.IsForAll == isForAll).ToDictionary(part => part.IsAside, part => WithoutMissingIcons(item.KeyOf(isForAll, part.IsAside), part.Key));
            var key = item.KeyOf(isForAll, isAside: false);
            if (!isForAll && (parts.Count == 0 || (parts.Count == 1 && parts.TryGetValue(false, out var ofUser) && CopyKeys.AreMarks(key, ofUser))))
                Mark(key, parts.GetValueOrDefault(false));
            else if (parts.Count > 0)
                Place(aside => item.KeyOf(isForAll, aside), parts, hasAside: item.Folder is not "shell");
        }

        foreach (var classId in CopyCheck.ClassesOf(item))
            Block(classId, [.. item.Blocked.Where(mark => ClassIds.Parse(mark.Value.Name) == classId)]);
    }

    /// <summary>An icon that only another computer has kept would leave an empty page beside the command. What the command has here already stays: it is as in the
    /// copy.</summary>
    private CopiedKey WithoutMissingIcons(RegistryLocation key, CopiedKey wanted)
    {
        var now = writes.Registry.Read(key)?.Values;
        return wanted with
        {
            Values = [.. wanted.Values.Where(value => form.AreSame(now?.GetValueOrDefault(value.Name), value)
                || !(value.Name is "Icon" or CommandValues.IconOnDark && form.ValueOf(value).Text is { } icon && icons?.IsMissing(icon) is true))],
            Keys = [.. wanted.Keys.Select(inner => WithoutMissingIcons(key.Child(inner.Name), inner))],
        };
    }

    private void Restore(CopiedStoreCommand command)
    {
        var key = new RegistryLocation(Hive.LocalMachine, $@"{RegistryLocation.CommandStore}\{command.Name}");
        if (SystemCommandReader.ClassOf(command.Name) is not { } classId || writes.Registry.Read(key) is null || command.IsOff == VerbMarks.OfStoredCommand(MergedKey.Read(writes.Registry, key.Path)).Count > 0)
            return;

        if (command.IsOff)
            StoredCommand.TurnOff(writes, key);
        else
            StoredCommand.TurnOn(writes, key, classId);
    }

    /// <summary>Brings back what the user had of an item of all users: a mark that turned it off or had it shown only with Shift, or none.</summary>
    /// <param name="wanted">Null or empty for none.</param>
    private void Mark(RegistryLocation key, CopiedKey? wanted)
    {
        if (wanted is null or { Values.Count: 0 })
        {
            // One was made since.
            UserMarks.TakeAway(writes, key);
            if (UserMarks.AreAllAt(writes.Registry, key))
                UserMarks.AskForShiftNoMore(writes, key);
            return;
        }

        // What a program has added for the user since stays, but it has to make room for the mark where that is the class of an extension.
        if (writes.Registry.Read(key) is null || UserMarks.AreAllAt(writes.Registry, key))
        {
            Sync(key, wanted);
            return;
        }

        if (HandlerFolder.IsOne(key.Parent!.Name))
        {
            writes.Move(key, HandlerFolder.AsideKeyOf(key));
            Sync(key, wanted);
            return;
        }

        foreach (var value in wanted.Values)
            Sync(key, value.Name, value);
    }

    /// <summary>Puts what makes an item where the copy has it: where Windows looks, beside that, or both.</summary>
    /// <param name="keyOf">True for the key beside the one where Windows looks.</param>
    private void Place(Func<bool, RegistryLocation> keyOf, Dictionary<bool, CopiedKey> wanted, bool hasAside = true)
    {
        // What there is moves to where it is wanted before the rest is deleted.
        foreach (var isAside in (hasAside ? new[] { false, true } : [false]).OrderByDescending(wanted.ContainsKey))
        {
            var (key, other) = (keyOf(isAside), keyOf(!isAside));
            if (wanted.TryGetValue(isAside, out var tree))
            {
                // It keeps its rights that way.
                if (hasAside && !wanted.ContainsKey(!isAside) && writes.Registry.Read(key) is null)
                    writes.Move(other, key);
                Sync(key, tree);
            }
            else if (hasAside)
            {
                writes.Delete(key);
            }
        }
    }

    private void Sync(RegistryLocation key, CopiedKey wanted)
    {
        if (writes.Registry.Read(key) is not { } now)
        {
            writes.Put(key, form.TreeOf(wanted));
            return;
        }

        foreach (var value in wanted.Values)
            Sync(key, value.Name, value);
        foreach (var name in now.Values.Keys.Where(name => !wanted.Values.Any(value => Same(value.Name, name))).ToList())
            writes.Set(key, name, value: null);
        foreach (var inner in wanted.Keys)
            Sync(key.Child(inner.Name), inner);
        foreach (var name in now.SubKeys.Where(name => !wanted.Keys.Any(inner => Same(inner.Name, name))))
            writes.Delete(key.Child(name));
    }

    /// <param name="wanted">Null when there was no such value.</param>
    private void Sync(RegistryLocation key, string name, CopiedValue? wanted)
    {
        if (wanted is null)
            writes.Set(key, name, value: null);
        else if (!form.AreSame(writes.Registry.Read(key)?.Values.GetValueOrDefault(name), wanted))
            writes.Set(key, name, form.ValueOf(wanted));
    }

    /// <summary>A class is blocked for the user, for all, or for neither, whatever the value of the mark is.</summary>
    private void Block(Guid classId, IReadOnlyList<CopiedMark> wanted)
    {
        foreach (var hive in new[] { Hive.CurrentUser, Hive.LocalMachine })
        {
            var list = new RegistryLocation(hive, RegistryLocation.BlockedClasses);
            var now = BlockedClasses.Read(writes.Registry, []).MarksOf(classId).Where(mark => mark.Key.Hive == hive).ToList();
            var mark = wanted.FirstOrDefault(mark => mark.IsForAll == hive is Hive.LocalMachine);
            if (mark is not null && now.Count == 0)
                writes.Set(list, ClassIds.Text(classId), form.ValueOf(mark.Value));
            else if (mark is null)
                now.ForEach(gone => writes.Set(gone.Key, gone.ValueName!, value: null));
        }
    }

    /// <summary>Sets a value that turns something off, or takes it away, in each of the hives.</summary>
    private void Mark(string path, string name, IReadOnlyList<CopiedMark> wanted)
    {
        foreach (var hive in new[] { Hive.CurrentUser, Hive.LocalMachine })
        {
            var key = new RegistryLocation(hive, path);
            var mark = wanted.FirstOrDefault(mark => mark.IsForAll == hive is Hive.LocalMachine);

            // Without its key there is nothing to turn off for all; for the user the key is made for the mark.
            if (writes.Registry.Read(key) is not null || (mark is not null && hive is Hive.CurrentUser && writes.Registry.Read(key.In(Hive.LocalMachine)) is not null))
                Sync(key, name, mark?.Value);
        }
    }

    private void Restore(CopiedNewFile file)
    {
        var extension = $@"{RegistryLocation.Classes}\{file.Extension}";
        var itsClass = MergedKey.Read(writes.Registry, extension).Text("");
        if (string.IsNullOrEmpty(itsClass) && CopyKeys.IsOwnClass(file.Class))
        {
            writes.Set(new RegistryLocation(Hive.CurrentUser, extension), "", RegistryValue.OfText(file.Class));
            itsClass = file.Class;
        }

        // Under another class the name would be that of another type.
        var isSameClass = string.Equals(itsClass, file.Class, StringComparison.OrdinalIgnoreCase);
        if (isSameClass)
        {
            var (key, name) = (new RegistryLocation(Hive.CurrentUser, $@"{RegistryLocation.Classes}\{file.Class}"), CopyKeys.IsOwnClass(file.Class) ? "" : NewFileKeys.TypeName);
            if (file.Name is not null || writes.Registry.Read(key) is not null)
                Sync(key, name, file.Name is null ? null : file.Name with { Name = name });
        }

        foreach (var parts in file.Parts.Where(part => !part.IsInClass || isSameClass).GroupBy(part => (part.IsForAll, part.IsInClass)))
        {
            Place(
                isAside => new RegistryLocation(
                    parts.Key.IsForAll ? Hive.LocalMachine : Hive.CurrentUser,
                    NewFileKeys.PathsOf(file.Extension, parts.Key.IsInClass ? file.Class : null, isAside ? NewFileKeys.Aside : NewFileKeys.Template).First()),
                parts.ToDictionary(part => part.IsAside, part => part.Key));
        }

        PutInOrder(file.Extension, NewFileKeys.IsShown(writes.Registry, file.Extension));
    }

    /// <summary>An order that is kept does not change by itself. The item gets the place behind the one it followed.</summary>
    private void PutInOrder(string extension, bool isShown)
    {
        var now = NewFileOrder.Read(writes.Registry);
        if (!now.IsKept || now.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase) == isShown || (isShown && ofPackages.Contains(extension, StringComparer.OrdinalIgnoreCase)))
            return;

        var extensions = now.Extensions.Where(other => !Same(other, extension)).ToList();
        if (isShown)
        {
            var place = order.TakeWhile(other => !Same(other, extension)).Count();
            var before = place == order.Count ? extensions.LastOrDefault() : order.Take(place).LastOrDefault(other => extensions.Contains(other, StringComparer.OrdinalIgnoreCase));
            extensions.Insert(extensions.FindIndex(other => Same(other, before ?? "")) + 1, extension);
        }

        NewFileOrder.Keep(writes, extensions);
    }

    private void Restore(CopiedFile item, MenuFile? now)
    {
        var file = new MenuFile(item.Folder, item.Path);
        var content = now is null ? null : writes.Files.Read(now);
        var isSame = content is not null && form.AreSame(content, item);
        if (now is not null && content is not null && !Same(now.Path, file.Path))
        {
            if (Same(now.Group ?? "", file.Group ?? "") && isSame)
            {
                writes.Rename(now, file.Name);
            }
            else
            {
                writes.Set(now, content: null);
                writes.Set(file, isSame ? content : form.ContentOf(item));
            }

            if (!Same(FileItemReader.ActivePathOf(now.Path), FileItemReader.ActivePathOf(file.Path)))
                SetTitle(now, title: null);
        }
        else if (!isSame)
        {
            writes.Set(file, form.ContentOf(item));
        }

        SetTitle(file, form.TitleOf(item));
    }

    private void SetTitle(MenuFile file, string? title)
    {
        var (list, name) = (file.Beside(MenuFile.Names), FileItemReader.ActivePathOf(file.Name));
        var names = FileNames.Read(writes.Files.Read(list));
        if (names.Of(name) == title)
            return;

        names.Set(name, title);
        writes.Set(list, names.ToContent());
    }

    private void Restore(CopiedOpenWith program)
    {
        var path = OpenWithPrograms.KeyOf(program.Name, Hive.CurrentUser).Path;
        if (program.Key is { } key && OpenWithPrograms.CommandOf(writes.Registry, program.Name) is null)
            writes.Put(new RegistryLocation(Hive.CurrentUser, path), form.TreeOf(key));
        else
            Mark(path, OpenWithPrograms.Mark, program.Hidden);
    }

    private void Restore(CopiedOrder copied)
    {
        var now = NewFileOrder.Read(writes.Registry);
        if (!copied.IsKept)
        {
            if (now.IsKept)
                NewFileOrder.LetGo(writes);
            return;
        }

        // What came since has no place in the copy, and what is gone has none now.
        List<string> wanted =
        [
            .. copied.Extensions.Where(extension => now.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase) || NewFileKeys.IsShown(writes.Registry, extension)),
            .. now.Extensions.Where(extension => !copied.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase)),
        ];
        if (now.IsThere && (!now.IsKept || !now.Extensions.SequenceEqual(wanted, StringComparer.OrdinalIgnoreCase)))
            NewFileOrder.Keep(writes, wanted);
    }

    /// <summary>Takes over what another planner makes of the state so far.</summary>
    public void Add(ChangePlan plan)
    {
        foreach (var write in plan.Writes)
            writes.Add(write);
    }

    private static bool Same(string one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);
}
