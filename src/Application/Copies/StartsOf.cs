using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Copies;

/// <summary>Finds everything that writes would let run. It goes by the writes, and not by what a copy says of itself.</summary>
internal static class StartsOf
{
    private static readonly HashSet<string> Classes = new(StringComparer.OrdinalIgnoreCase)
        { "DelegateExecute", VerbMarks.Handler, "CommandStateHandler", "CommandStateSync", "CLSID", NewFileKeys.Handler };

    /// <summary>What a command of the modern menu gives its program in the place of the usual arguments.</summary>
    private static readonly HashSet<string> ForSeveral = new(StringComparer.OrdinalIgnoreCase) { CommandValues.ArgumentsForSeveral, CommandValues.Separator };

    /// <summary>What makes a command of the modern menu start in another way, beside its command line. In the classic menu it is a part of that.</summary>
    private static readonly HashSet<string> Ways = new(StringComparer.OrdinalIgnoreCase) { CommandValues.AsAdministrator, CommandValues.Window, CommandValues.WorkingFolder };

    public static IEnumerable<Started> In(WriteList list, IShortcuts shortcuts)
    {
        var (writes, after) = (list.Writes, list.Registry);

        // What a key had before it was moved ran before as well.
        var gone = writes.OfType<KeyWrite>().Select(write => write.Before).OfType<RegistryTree>().ToList();
        return writes.SelectMany(write => write switch
        {
            KeyWrite { After: { } tree } key when !gone.Exists(tree.HoldsSameAs) => InKey(after, key.Key.Path, tree),
            // Only the class that Windows itself has for a command of its store is let in there. And one that is here gets nothing more by being turned off.
            ValueWrite { After: { } value } one when !MenuKeys.IsSystemCommand(one.Key.Path.Split('\\')) && !StoredCommand.IsDash(one) => InValue(after, one.Key.Path, one.Name, value),
            FileWrite { After: { } content } file when !writes.Any(other => other is FileWrite { Before: { } before } && before.Bytes.AsSpan().SequenceEqual(content.Bytes)) => InFile(file, content, shortcuts),
            _ => [],
        }).Distinct();
    }

    private static IEnumerable<Started> InKey(IRegistry after, string path, RegistryTree tree) =>
        tree.Values.SelectMany(value => InValue(after, path, value.Name, value.Value)).Concat(tree.SubKeys.SelectMany(key => InKey(after, $@"{path}\{key.Name}", key.Tree)))
            // An extension may be named by its class alone.
            .Concat(IsExtension(path) && ClassIds.Parse(NameOf(path)) is { } classId ? [new Started(StartKind.Class, ClassIds.Text(classId))] : []);

    /// <param name="after">The registry as the writes leave it.</param>
    private static IEnumerable<Started> InValue(IRegistry after, string path, string name, RegistryValue value)
    {
        // The value for an administrator says it by being there.
        if (Ways.Contains(name) && IsInModernMenu(path))
            return OfOne(after, path);

        // An installer writes a list in the place of a text, for Windows to install the program first.
        if ((value.Text ?? (value.Texts is { } texts ? string.Join(' ', texts) : null)) is not { Length: > 0 } text)
            return [];

        var isCommand = (name.Length == 0 && (Is(NameOf(path), CommandValues.Command) || Is(NameOf(path), "ddeexec")))
            || (Is(name, NewFileKeys.Command) && (IsTemplate(path) || Is(NameOf(path), CommandValues.Command)));
        return isCommand ? [CommandOf(after, path, text)]
            : ForSeveral.Contains(name) && IsInModernMenu(path) ? OfSeveral(after, path)
            // What is turned off in the copy is only a press away from being on.
            : Classes.Contains(name) || (name.Length == 0 && IsExtension(path)) ? (Is(name, VerbMarks.Handler) ? StoredCommand.ClassIn(text) : ClassIds.Parse(text)) is { } classId ? [new Started(StartKind.Class, ClassIds.Text(classId))] : []
            // The names of commands of Windows, or a key of a program with commands in it.
            : Is(name, CommandValues.SubCommands) || Is(name, CommandValues.SharedSubCommands) ? [new Started(StartKind.Command, text)]
            : [];
    }

    private static Started CommandOf(IRegistry after, string path, string text)
    {
        var settings = IsInModernMenu(path) ? CommandValues.Read(MergedKey.Read(after, path[..path.LastIndexOf('\\')])) : new CommandSettings { Line = CommandLine.Parse(text) };
        var line = settings.Line;

        return new Started(line.AsAdministrator ? StartKind.AdministratorCommand : StartKind.Command, CommandLine.AsWritten(text))
        {
            IsHidden = line.Window is CommandWindow.Hidden,
            Folder = settings.Modern.WorkingFolder,
        };
    }

    private static IEnumerable<Started> OfOne(IRegistry after, string path) =>
        MergedKey.Read(after, $@"{path}\{CommandValues.Command}").Text("") is { Length: > 0 } text ? [CommandOf(after, $@"{path}\{CommandValues.Command}", text)] : [];

    /// <summary>What is started for more than one file, with the sign for the path in the place of each of two.</summary>
    private static IEnumerable<Started> OfSeveral(IRegistry after, string path)
    {
        var settings = CommandValues.Read(MergedKey.Read(after, path));
        if (settings.Line.Program.Length == 0)
            return [];

        var (own, separator) = (settings.Modern.ArgumentsForSeveral.Trim(), settings.Modern.Separator);
        var arguments = string.Concat(CommandTokens.Of(own.Length > 0 ? own : settings.Line.Arguments)
            .Select(token => token.IsClickedPath && separator.Length > 0 ? token.Text + separator + token.Text : token.Text));
        return [CommandOf(after, $@"{path}\{CommandValues.Command}", $"\"{settings.Line.Program}\" {arguments}".Trim())];
    }

    private static IEnumerable<Started> InFile(FileWrite file, FileContent content, IShortcuts shortcuts) =>
        !FileMenus.FileItemReader.IsItem(file.File.Name) ? []
            : shortcuts.Read(content.Bytes) is { } shortcut
                ? new[] { shortcut.Target, shortcut.OtherTarget }.Where(target => target is { Length: > 0 })
                    .Select(target => new Started(shortcut.AsAdministrator ? StartKind.AdministratorCommand : StartKind.Command, $"{target} {shortcut.Arguments}".Trim()))
                : [new Started(StartKind.File, file.File.Name)];

    private static bool IsExtension(string path) => path.Split('\\') is [.., var folder, _] && (Is(folder, HandlerFolder.OfMenu) || Is(folder, HandlerFolder.OfDragging));

    private static bool IsInModernMenu(string path) => path.StartsWith(RegistryLocation.ModernCommands.Path + '\\', StringComparison.OrdinalIgnoreCase);

    private static bool IsTemplate(string path) => Is(NameOf(path), NewFileKeys.Template) || Is(NameOf(path), NewFileKeys.Aside);

    private static string NameOf(string path) => path[(path.LastIndexOf('\\') + 1)..];

    private static bool Is(string name, string other) => string.Equals(name, other, StringComparison.OrdinalIgnoreCase);
}
