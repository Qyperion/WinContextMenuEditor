using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.OpenWith;
using WinContextMenuEditor.Application.Policies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Changes;

/// <summary>The keys of the machine's hive that belong to the menus: the only ones the elevated helper writes to. It takes the
/// writes from a process with fewer rights than its own, so whatever is not named here is refused.</summary>
public static class MenuKeys
{
    private const int LongestKeyName = 255;
    private const int LongestValueName = 16383;
    internal const int LongestValue = 1024 * 1024;
    internal const int DeepestTree = 32;

    /// <summary>A value of this type makes a key lead to another one.</summary>
    private const int Link = 6;

    private const string Shell = "shell";

    private static readonly string[] Classes = RegistryLocation.Classes.Split('\\');
    private static readonly string[] BlockedClasses = RegistryLocation.BlockedClasses.Split('\\');
    private static readonly string[] CommandStore = RegistryLocation.CommandStore.Split('\\');

    private static readonly string[][] Places =
        [.. MenuPlace.Common.Select(place => $@"{RegistryLocation.Classes}\{place.ClassKey}".Split('\\'))];

    // The commands of a place that is opened by one of them.
    private static readonly string[][] ThatOpen =
        [.. MenuPlace.Common.Where(DoubleClick.Opens).Select(place => $@"{RegistryLocation.Classes}\{place.ClassKey}\{Shell}".Split('\\'))];

    // The folders of items in the key of a place.
    private static readonly string[][] Folders =
        [[Shell], .. new[] { HandlerFolder.OfMenu, HandlerFolder.OfDragging }.SelectMany(name => new string[][] { ["shellex", name], ["shellex", HandlerFolder.Aside(name)] })];

    /// <summary>Classes of files that are programs, or start one. Their items run with the rights of whoever clicks, so nobody but an
    /// administrator may change those of all users.</summary>
    private static readonly HashSet<string> Running = new(StringComparer.OrdinalIgnoreCase)
    {
        "exefile", "batfile", "cmdfile", "comfile", "piffile", "scrfile", "cplfile", "lnkfile", "Launcher.ImmersiveApplication", "Launcher.SystemSettings",
        "Launcher.DesktopPackagedApplication", "Msi.Package", "Msi.Patch", "mscfile", "regfile", "htafile", "inffile", "chm.file", "scriptletfile", "SHCmdFile",
        "JSFile", "JSEFile", "VBSFile", "VBEFile", "WSFFile", "WSHFile", "Microsoft.PowerShellScript.1", "Microsoft.PowerShellModule.1", "Microsoft.PowerShellData.1",
        "Microsoft.PowerShellConsole.1", "Microsoft.PowerShellSessionConfiguration.1", "Microsoft.PowerShellXMLData.1", "Application.Manifest", "Application.Reference",
        "InternetShortcut", "IE.AssocFile.URL", "IE.AssocFile.WEBSITE", "Microsoft.Website", "sysfile", "drvfile", "dllfile", "ocxfile",
        ".exe", ".bat", ".cmd", ".com", ".pif", ".scr", ".cpl", ".lnk", ".msi", ".msp", ".msc", ".reg", ".hta", ".inf", ".chm", ".sct", ".wsc", ".scf", ".js", ".jse",
        ".vbs", ".vbe", ".wsf", ".wsh", ".ps1", ".psm1", ".psd1", ".ps1xml", ".psc1", ".pssc", ".application", ".appref-ms", ".url", ".website", ".sys", ".drv", ".dll", ".ocx",
        ".msix", ".msixbundle", ".appx", ".appxbundle", ".appinstaller",
    };

    /// <summary>Keys beside the classes of files that are none.</summary>
    private static readonly HashSet<string> NoTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "CLSID", "Interface", "AppID", "TypeLib", "WOW6432Node", "WowAA32Node", "Wow64", "Applications", "Local Settings", "Component Categories", "Installer", "Record", "MIME",
        "PROTOCOLS", "Media Type", "MediaFoundation", "DirectShow", "ActivatableClasses", "Extensions", "PackagedCom", "PackageRepository", "AppX", "AudioCD", "DVD", "Network",
        FileType.Associations,
    };

    /// <summary>Values that hand a command to a class instead of a program.</summary>
    private static readonly HashSet<string> RunByCode = new(StringComparer.OrdinalIgnoreCase)
        { "DelegateExecute", VerbMarks.Handler, "CommandStateHandler", "CommandStateSync", "DropTarget" };

    /// <summary>True when all of the writes may be made. What a double-click does must be the same after them.</summary>
    /// <param name="registry">The registry they would be made in.</param>
    /// <exception cref="ChangeConflictException">The registry is not as the writes take it.</exception>
    public static bool Allow(IRegistry registry, IReadOnlyList<RegistryWrite> writes)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(writes);

        var others = writes.Where(write => !IsMarkOfSharedEntry(registry, write)).ToList();
        if (!others.TrueForAll(write => Allow(write) && !IsNamedToOpen(registry, write.Key)))
            return false;

        var touched = others.Select(write => write.Key).Where(key => key.Path.Split('\\') is var names && (ItemOfType(names) is not null || FoldersOf(names) is not null)).ToList();
        if (touched.Count == 0)
            return true;

        var draft = new WriteList(registry);
        foreach (var write in writes)
            draft.Add(write);

        return touched.Select(ShellOf).OfType<RegistryLocation>().Distinct().All(shell =>
        {
            if (IsOfLinks(registry, shell))
                return false;

            if (DoubleClick.IsBesideTheProgram(shell))
                return true;

            var before = DoubleClick.OfClass(registry, shell);
            return string.Equals(before, DoubleClick.OfClass(draft.Registry, shell), StringComparison.OrdinalIgnoreCase)
                && (before is null || !touched.Exists(key => IsAtOrIn(key, shell.Child(before))));
        });
    }

    /// <summary>Tells by the write alone whether it is one of those that may be made.</summary>
    /// <remarks>Anything may be missing in what came through a pipe, whatever its type says.</remarks>
    public static bool Allow(RegistryWrite? write)
    {
        if (write?.Key is not { Hive: Hive.LocalMachine, Path: var path } || path is null)
            return false;

        var names = path.Split('\\');
        return Array.TrueForAll(names, IsKeyName) && write switch
        {
            ValueWrite value => IsValueName(value.Name) && IsPlain(value.Before) && IsPlain(value.After) && (
                IsInItem(names)
                || (ItemOfType(names) is { } item && (item.IsOwn || (!names.Any(RunByCode.Contains) && (!RunByCode.Contains(value.Name) || IsDashOfType(names, value)))))
                || IsOfNewFiles(names)
                || (IsProgram(names) && string.Equals(value.Name, OpenWithPrograms.Mark, StringComparison.OrdinalIgnoreCase))
                || (PolicyOf(names) is { } policy && string.Equals(value.Name, policy.Value, StringComparison.OrdinalIgnoreCase) && IsNumber(value.Before) && IsNumber(value.After))
                || (AreSame(names, BlockedClasses) && ClassIds.Parse(value.Name) is not null)
                || (IsSystemCommand(names) && (string.Equals(value.Name, VerbMarks.HideByFeature, StringComparison.OrdinalIgnoreCase) || IsOfItsClass(names[^1], value)))),
            KeyWrite key => key.Before is null != key.After is null && ((key.Before ?? key.After) is var tree) && (IsInItem(names) || IsOfNewFiles(names)
                ? IsPlain(tree, depth: 0)
                : ItemOfType(names) is { } item ? IsPlain(tree, depth: 0) && (item.IsOwn || !(names.Any(RunByCode.Contains) || IsRunByCode(tree!)))
                // The folders themselves are only made for an item, and removed when that is undone.
                : (IsFolder(names) || AreSame(names, BlockedClasses) || PolicyOf(names) is not null) && tree is { IsEmpty: true, Rights: null }),
            _ => false,
        };
    }

    /// <summary>True for a write that puts a dash before the class which Windows has for this very command of the store, or takes it away. That class, and no other, is also put back
    /// where nothing is left of it.</summary>
    private static bool IsOfItsClass(string command, ValueWrite write) => SystemCommandReader.ClassOf(command) is { } classId
        && ((StoredCommand.DashedBy(write) == classId && write.After!.Type is RegistryValueType.Text)
            || (string.Equals(write.Name, VerbMarks.Handler, StringComparison.OrdinalIgnoreCase) && write.Before is null or { Type: RegistryValueType.Text, Text: "" } && write.After == RegistryValue.OfText(ClassIds.Text(classId))));

    /// <summary>True for a write that shows an entry of a submenu or keeps it out, and nothing else, where the submenu is one for all users that has its
    /// entries in a key of their own. To do that it may put a dash before the class that stands there, or take it away: whoever writes looks first whether it does stand there.
    /// </summary>
    /// <remarks>That key may be anywhere under the classes, so an item that may be changed has to name it. Were it the class of
    /// a type of files as well, what a double-click does has to stay the same.</remarks>
    private static bool IsMarkOfSharedEntry(IRegistry registry, RegistryWrite? write)
    {
        if (write is not ValueWrite { Key: { Hive: Hive.LocalMachine, Path: { } path }, Name: { } name } value
            || !(StoredCommand.DashedBy(value) is not null || (string.Equals(name, VerbMarks.HideByFeature, StringComparison.OrdinalIgnoreCase) && IsHidden(value.Before) && IsHidden(value.After))))
        {
            return false;
        }

        var names = path.Split('\\');
        return names.Length > Classes.Length + 2 && StartsWith(names, Classes) && string.Equals(names[^2], Shell, StringComparison.OrdinalIgnoreCase)
            && Array.TrueForAll(names, IsKeyName) && !names.Any(Running.Contains) && !IsInItem(names)
            // What opens the folders, the drives and links is no entry, whatever a submenu calls so. Neither is what a program opens files with: whoever has chosen it for theirs, only
            // their own keys say so.
            && !IsOpening(names) && !string.Equals(names[Classes.Length], OpenWithPrograms.Folder, StringComparison.OrdinalIgnoreCase) && !(DoubleClick.ShellOf(value.Key) is { } shell && IsOfLinks(registry, shell))
            && SharedBy(registry).Any(folder => IsAtOrIn(value.Key, new RegistryLocation(Hive.LocalMachine, $@"{RegistryLocation.Classes}\{folder}\{Shell}")))
            && DoubleClick.IsKept(registry, [value]);

        static bool IsHidden(RegistryValue? mark) => mark is null || mark == RegistryValue.OfNumber(VerbMarks.HiddenFeature);
    }

    /// <summary>True for the commands of a class of links in the browser, which is no type of files.</summary>
    private static bool IsOfLinks(IRegistry registry, RegistryLocation shell) => registry.Read(shell.Parent!)?.Values.ContainsKey("URL Protocol") is true;

    /// <summary>The keys that the submenus for all users have their entries in, when these are not in the submenu itself.</summary>
    private static IEnumerable<string> SharedBy(IRegistry registry)
    {
        var classes = new RegistryLocation(Hive.LocalMachine, RegistryLocation.Classes);
        return MenuPlace.Common.Select(place => place.ClassKey)
            .Concat(KeysIn(classes))
            .Concat(KeysIn(classes.Child(FileType.Associations)).Select(type => $@"{FileType.Associations}\{type}"))
            .Select(type => classes.Child(type).Child(Shell))
            .SelectMany(shell => KeysIn(shell).Select(shell.Child))
            .Where(HoldsItem)
            .Select(item => Read(item)?.Values.GetValueOrDefault(CommandValues.SharedSubCommands)?.Text?.Trim('\\'))
            .Where(folder => !string.IsNullOrEmpty(folder))!;

        IReadOnlyList<string> KeysIn(RegistryLocation key) => Read(key)?.SubKeys ?? [];

        RegistryKeyContent? Read(RegistryLocation key)
        {
            try
            {
                return registry.Read(key);
            }
            catch (UnauthorizedAccessException)
            {
                // What it names is not known then, and so not allowed.
                return null;
            }
        }
    }

    /// <summary>True for the key of an item that may be changed for all users, as far as its place and its name tell.</summary>
    internal static bool HoldsItem(RegistryLocation key) => key.Path.Split('\\') is var names && (IsInItem(names) || ItemOfType(names) is not null);

    internal static bool IsOfWhatRuns(MenuPlace place) => place.ClassKey.Split('\\').Any(Running.Contains);

    /// <summary>True for a place whose commands may be made for all users.</summary>
    public static bool HoldsCommandsOf(MenuPlace place)
    {
        ArgumentNullException.ThrowIfNull(place);

        return HoldsItem(new RegistryLocation(Hive.LocalMachine, $@"{RegistryLocation.Classes}\{place.ClassKey}\{Shell}\{OwnCommand.KeyPrefix}"));
    }

    /// <summary>True for the key of an item and for the keys in it.</summary>
    internal static bool IsInItem(string[] names) =>
        Array.Exists(Places, place => StartsWith(names, place) && IsInFolder(names.AsSpan(place.Length)) is not null) && !IsOpening(names);

    /// <summary>True for the command that opens a folder, a drive or another thing that is no file.</summary>
    private static bool IsOpening(string[] names) =>
        Array.Exists(ThatOpen, shell => names.Length > shell.Length && StartsWith(names, shell) && string.Equals(names[shell.Length], DoubleClick.Open, StringComparison.OrdinalIgnoreCase));

    /// <summary>True for the command that a place which is no file names as the one a double-click runs. Windows names one that is not there, so
    /// whoever made it would have it run.</summary>
    internal static bool IsNamedToOpen(IRegistry registry, RegistryLocation key)
    {
        var names = key.Path.Split('\\');
        return Array.Find(ThatOpen, shell => names.Length > shell.Length && StartsWith(names, shell)) is { } shell
            && new[] { Hive.CurrentUser, Hive.LocalMachine }.Select(hive => registry.Read(new RegistryLocation(hive, string.Join('\\', shell)))?.Values.GetValueOrDefault("")?.Text)
                .OfType<string>().Any(text => text.Split([' ', ',']).Contains(names[shell.Length], StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>The place that the names lead to a command of, when it is that of folders or drives.</summary>
    private static MenuPlace? FoldersOf(string[] names) =>
        names.Length > Classes.Length + 2 && StartsWith(names, Classes) && string.Equals(names[Classes.Length + 1], Shell, StringComparison.OrdinalIgnoreCase)
        && DoubleClick.OfFolders.FirstOrDefault(place => place == new MenuPlace(names[Classes.Length])) is { } found ? found : null;

    private static bool IsFolder(string[] names) =>
        Array.Exists(Places, place => StartsWith(names, place) && IsFolder(names.AsSpan(place.Length)))
        // Windows has the key of a common place, but not that of every extension.
        || (LengthOfType(names) is { } length && (IsFolder(names.AsSpan(length)) || (names.Length == length && names[^1].StartsWith('.') && IsAssociation(names))));

    /// <summary>An item of a type of files, but not the command that opens them.</summary>
    /// <returns>Null for anything else.</returns>
    internal static (string Name, bool IsOwn)? ItemOfType(string[] names)
    {
        if (LengthOfType(names) is not { } length || IsInFolder(names.AsSpan(length)) is not { } folder)
            return null;

        var name = names[length + folder.Length];
        var isCommand = folder is [Shell];
        return isCommand && string.Equals(name, DoubleClick.Open, StringComparison.OrdinalIgnoreCase)
            ? null
            : (name, isCommand && name.StartsWith(OwnCommand.KeyPrefix, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>True for a write that puts a dash before the class of a command of a type, or of an entry which a submenu of it has in its own key, or takes one away. Of such a command
    /// a submenu may make an entry as well, also one of the user alone, or one that is gone by now.</summary>
    private static bool IsDashOfType(string[] names, ValueWrite write) =>
        LengthOfType(names) is not null && string.Equals(names[^2], Shell, StringComparison.OrdinalIgnoreCase) && StoredCommand.DashedBy(write) is not null;

    /// <summary>True for the key that makes an item of "New" for an extension, by itself or by the name of its class, turned off or not,
    /// and for the one in it with its place in the submenu.</summary>
    internal static bool IsOfNewFiles(string[] names)
    {
        if (names.Length <= Classes.Length + 1 || !StartsWith(names, Classes) || !FileFilter.IsExtension(names[Classes.Length]))
            return false;

        var rest = names.AsSpan(Classes.Length + 1);
        if (string.Equals(rest[^1], NewFileKeys.Position, StringComparison.OrdinalIgnoreCase))
            rest = rest[..^1];
        return rest.Length is 1 or 2 && (string.Equals(rest[^1], NewFileKeys.Template, StringComparison.OrdinalIgnoreCase) || string.Equals(rest[^1], NewFileKeys.Aside, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>True for the key of a program under <c>Applications</c>, but not for those in it, which hold its commands.</summary>
    internal static bool IsProgram(string[] names) =>
        names.Length == Classes.Length + 2 && StartsWith(names, Classes) && string.Equals(names[Classes.Length], OpenWithPrograms.Folder, StringComparison.OrdinalIgnoreCase);

    private static MenuPolicy? PolicyOf(string[] names) =>
        Enum.GetValues<MenuPolicy>().Where(policy => AreSame(names, policy.KeyIn(Hive.LocalMachine).Path.Split('\\'))).Select(policy => (MenuPolicy?)policy).FirstOrDefault();

    private static bool IsNumber(RegistryValue? value) => value is null or { Type: RegistryValueType.Number, Bytes.Length: sizeof(int) };

    /// <summary>True for the key itself of an item of files of any type, also of those that run and of the one that opens them: whoever asks has to see to
    /// the double-click.</summary>
    internal static bool IsItemOfFiles(string[] names)
    {
        if (names.Length <= Classes.Length || !StartsWith(names, Classes))
            return false;

        var name = names[Classes.Length];
        var length = IsAssociation(names) || string.Equals(name, OpenWithPrograms.Folder, StringComparison.OrdinalIgnoreCase) ? Classes.Length + 2
            : NoTypes.Contains(name) || IsRootOfPlace(name) ? names.Length
            : Classes.Length + 1;
        return names.Length > length && IsInFolder(names.AsSpan(length)) is { } folder && names.Length == length + folder.Length + 1;
    }

    /// <summary>The number of names up to the key of a type of files.</summary>
    /// <returns>Null when the path leads to no such type, or to one whose files run.</returns>
    private static int? LengthOfType(string[] names)
    {
        if (names.Length <= Classes.Length || !StartsWith(names, Classes))
            return null;

        if (IsAssociation(names))
        {
            var type = new FileType(names[Classes.Length + 1]);
            return IsExtension(type.Key) || FileType.KindsOfFiles.Contains(type) || type.IsKindOfFolder ? Classes.Length + 2 : null;
        }

        var name = names[Classes.Length];
        return !NoTypes.Contains(name) && !Running.Contains(name) && !IsRootOfPlace(name)
            && (!name.StartsWith('.') || IsExtension(name)) ? Classes.Length + 1 : null;
    }

    private static bool IsRootOfPlace(string name) => MenuPlace.Common.Any(place => string.Equals(place.ClassKey.Split('\\')[0], name, StringComparison.OrdinalIgnoreCase));

    private static bool IsAssociation(string[] names) =>
        names.Length >= Classes.Length + 2 && string.Equals(names[Classes.Length], FileType.Associations, StringComparison.OrdinalIgnoreCase);

    private static bool IsExtension(string name) => FileFilter.IsExtension(name) && !Running.Contains(name);

    /// <returns>The folder of items that the names go into; null when they do not.</returns>
    private static string[]? IsInFolder(ReadOnlySpan<string> names)
    {
        foreach (var folder in Folders)
        {
            if (names.Length > folder.Length && names[..folder.Length].SequenceEqual(folder, StringComparer.OrdinalIgnoreCase))
                return folder;
        }

        return null;
    }

    private static bool IsFolder(ReadOnlySpan<string> names)
    {
        foreach (var folder in Folders)
        {
            if (names.Length > 0 && names.Length <= folder.Length && names.SequenceEqual(folder.AsSpan(0, names.Length), StringComparer.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>The key with the commands of the type or the place; null for an extension of the menu, which no double-click runs.</summary>
    private static RegistryLocation? ShellOf(RegistryLocation key)
    {
        var names = key.Path.Split('\\');
        if (FoldersOf(names) is { } place)
            return key with { Path = $@"{RegistryLocation.Classes}\{place.ClassKey}\{Shell}" };

        return LengthOfType(names) is { } length && string.Equals(names[length], Shell, StringComparison.OrdinalIgnoreCase)
            ? key with { Path = string.Join('\\', names[..(length + 1)]) }
            : null;
    }

    private static string ClassOf(RegistryLocation type) => type.Path[(RegistryLocation.Classes.Length + 1)..];

    internal static bool IsAtOrIn(RegistryLocation key, RegistryLocation other) =>
        $@"{key.Path}\".StartsWith($@"{other.Path}\", StringComparison.OrdinalIgnoreCase);

    internal static bool IsRunByCode(MergedKey key) => RunByCode.Any(name => key.Has(name) || key.HasSubKey(name));

    private static bool IsRunByCode(RegistryTree tree) =>
        tree.Values.Any(value => RunByCode.Contains(value.Name)) || tree.SubKeys.Any(key => RunByCode.Contains(key.Name) || IsRunByCode(key.Tree));

    internal static bool IsSystemCommand(string[] names) =>
        names.Length == CommandStore.Length + 1 && StartsWith(names, CommandStore)
        && SystemCommandReader.Names.Contains(names[^1], StringComparer.OrdinalIgnoreCase);

    private static bool AreSame(string[] names, string[] others) => names.Length == others.Length && StartsWith(names, others);

    private static bool StartsWith(string[] names, string[] start) =>
        names.Length >= start.Length && names.AsSpan(0, start.Length).SequenceEqual(start, StringComparer.OrdinalIgnoreCase);

    // Windows ends a name at the first null character, so one with it inside would be checked here and cut there.
    internal static bool IsKeyName(string? name) => name is { Length: > 0 and <= LongestKeyName } && !name.Contains('\\') && !name.Any(char.IsControl);

    internal static bool IsValueName(string? name) => name is { Length: <= LongestValueName } && !name.Contains('\0');

    internal static bool IsPlain(RegistryValue? value) => value is null || ((int)value.Type != Link && value.Bytes is { Length: <= LongestValue });

    internal static bool IsPlain(RegistryTree? tree, int depth) =>
        tree is not null && depth <= DeepestTree
        && tree.Values.All(value => value is { Value: not null } && IsValueName(value.Name) && IsPlain(value.Value))
        && tree.SubKeys.All(key => key is not null && IsKeyName(key.Name) && IsPlain(key.Tree, depth + 1));
}
