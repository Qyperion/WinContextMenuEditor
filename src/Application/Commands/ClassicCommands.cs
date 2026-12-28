using System.Text;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Commands;

/// <summary>Takes commands of other apps from the classic menu into the modern one: each becomes a command of the user that does the same.
/// The original is only read.</summary>
/// <remarks>An app has a key for each place its command is shown for. Those that do the same are taken as the one command they are.</remarks>
public sealed class ClassicCommands(IRegistry registry, ITextResources texts, IFiles files, IFileTypes types)
{
    private readonly ItemTexts _texts = new(texts);
    private readonly FileOwners _owners = new(files);
    private readonly Lock _reading = new();

    private TypeCommands? _ofTypes;

    /// <summary>Whether the command can be taken, as far as it can be told without a look at the types of files or at another computer. A window may
    /// wait for that.</summary>
    /// <returns>Null when it can.</returns>
    public NotTaken? WhyNot(ShellVerb command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var local = new WithoutNetwork(files, texts, andDrives: true);
        return new ClassicCommands(registry, local, local, types).Judge(command, ofTypes: null) switch
        {
            // Whether a file on another computer is there was seen when the menus were read.
            NotTaken.ProgramMissing when !command.Problems.Any(problem => problem.Kind is ReadProblemKind.FileMissing) => null,
            // For the entries of a submenu it was not. Whoever takes it looks.
            NotTaken.NothingInside when local.HasLeftOut => null,
            var reason => reason,
        };
    }

    /// <summary>It takes noticeable time: not for the thread of a window.</summary>
    /// <returns>Either what the command comes to, or why it cannot be taken.</returns>
    public (TakenCommand? Taken, NotTaken? Because) Take(MenuCatalog catalog, ShellVerb command)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(command);

        var ofTypes = OfTypes(catalog.Extensions);
        if (Judge(command, ofTypes) is { } reason)
            return (null, reason);

        var first = Read(command.Place, command.Key.Name, ofTypes);
        var sources = SourcesOf(first, ofTypes).ToList();
        var (places, extensions, notes) = WhereOf(sources.FindAll(source => IsWanted(source, first)), ofTypes);
        var draft = first.Draft!;
        var settings = SettingsOf(draft) with
        {
            Files = extensions is null || !places.Contains(MenuPlace.AllFiles) ? FileFilter.None : new FileFilter(FileFilterKind.Extensions, string.Join(", ", extensions)),
        };
        settings = settings with { Modern = settings.Modern with { TakenFrom = string.Join('\n', sources.Select(source => source.PathInClasses)) } };
        return (new TakenCommand(settings, (draft as SubmenuDraft)?.Entries, places, notes), null);
    }

    /// <summary>Every command among what was read that can be taken and was not yet, each once for all of its places. What a double-click does
    /// Windows has in the modern menu itself.</summary>
    public IReadOnlyList<(ShellVerb Command, TakenCommand Taken)> All(MenuCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        List<(ShellVerb, TakenCommand)> found = [];
        var known = catalog.Items.OfType<ModernVerb>().SelectMany(verb => verb.TakenFrom).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // One that is on somewhere is for the places where it is on.
        foreach (var command in catalog.AllItems.OfType<ShellVerb>().Where(verb => !verb.IsOwn && verb.Lock is not ItemLock.OpensFiles).OrderBy(verb => verb.State is MenuItemState.Disabled))
        {
            if (known.Contains(command.PathInClasses) || Take(catalog, command).Taken is not { } taken)
                continue;

            known.UnionWith(taken.Settings.Modern.TakenFrom.Split('\n'));
            found.Add((command, taken));
        }

        return found;
    }

    /// <param name="ofTypes">Null to leave the types of files aside.</param>
    private NotTaken? Judge(ShellVerb command, TypeCommands? ofTypes)
    {
        var first = Read(command.Place, command.Key.Name, ofTypes);
        return first.Because ?? (SourcesOf(first, ofTypes).Any(source => IsWanted(source, first) && PlacesFor(source.Place, ofTypes).Count > 0) ? null : NotTaken.PlaceNotInModernMenu);
    }

    /// <summary>The command, and the same one elsewhere, turned off or not.</summary>
    private IEnumerable<Source> SourcesOf(Source first, TypeCommands? ofTypes) =>
        MenuPlace.Common.Concat(ofTypes?.PlacesWith(first.Verb.Name) ?? []).Concat(FileType.KindsOfFolders.Select(kind => kind.OwnPlace)).Distinct()
            .Where(place => place != first.Place).Select(place => Read(place, first.Verb.Name, ofTypes))
            .Where(other => other.Draft is not null && other.Signature == first.Signature)
            .Prepend(first);

    /// <summary>What is turned off elsewhere the user does not want there.</summary>
    private static bool IsWanted(Source source, Source first) => first.IsOff || !source.IsOff;

    /// <summary>What two commands have to have in common to be one.</summary>
    private static string SignatureOf(MenuDraft draft) => draft switch
    {
        CommandDraft { Settings: { Line: var line } settings } => string.Join('\n', MenuText.Shown(settings.Name), line.Program.ToUpperInvariant(), line.Arguments, line.AsAdministrator),
        SubmenuDraft submenu => $"{MenuText.Shown(submenu.Settings.Name)}\n({string.Join('\n', submenu.Entries.Select(SignatureOf))})",
        _ => "",
    };

    private static CommandSettings SettingsOf(MenuDraft draft) => draft switch
    {
        CommandDraft command => command.Settings,
        SubmenuDraft submenu => submenu.Settings,
        _ => new CommandSettings(),
    };

    /// <summary>Where the modern menu has the command.</summary>
    /// <returns>The extensions are null for all files.</returns>
    private (IReadOnlyList<MenuPlace> Places, IReadOnlyList<string>? Extensions, IReadOnlyList<TakenNote> Notes) WhereOf(List<Source> sources, TypeCommands ofTypes)
    {
        List<MenuPlace> places = [];
        List<string> extensions = [];
        List<TakenNote> notes = [];
        var isForAllFiles = false;
        foreach (var source in sources)
        {
            var (verb, targets) = (source.Verb, PlacesFor(source.Place, ofTypes));
            var condition = ConditionOf(verb);
            var ofCondition = condition is null || !targets.Contains(MenuPlace.AllFiles) ? null : FileFilter.Understood(condition)?.Extensions;
            if (targets.Count == 0)
                continue;

            if (condition is not null && ofCondition is null)
                notes.Add(new TakenNote(TakenNoteKind.ConditionUntold, condition));
            if (verb.Has("CommandStateHandler"))
                notes.Add(new TakenNote(TakenNoteKind.ConditionOfCode));
            if (verb.Has(CommandValues.Shift))
                notes.Add(new TakenNote(TakenNoteKind.NeedsShift));
            if (source.Place.IsKindOfFolder)
                notes.Add(new TakenNote(TakenNoteKind.KindOfFolder));

            // No folder has an extension.
            places.AddRange(ofCondition is null ? targets : [MenuPlace.AllFiles]);
            if (!targets.Contains(MenuPlace.AllFiles))
                continue;

            var ofPlace = source.Place.IsFileType ? ofTypes.ExtensionsOf(source.Place) : null;
            if ((ofPlace, ofCondition) is (null, null))
                isForAllFiles = true;
            else
                extensions.AddRange(ofPlace is null ? ofCondition! : ofPlace.Where(extension => ofCondition?.Contains(extension, StringComparer.OrdinalIgnoreCase) is not false));

            if (ofPlace is { Count: > 0 } && !IsOneExtension(source.Place))
                notes.Add(new TakenNote(TakenNoteKind.ExtensionsOfNow));
        }

        if (!isForAllFiles && extensions.Count == 0 && places.Contains(MenuPlace.AllFiles))
            notes.Add(new TakenNote(TakenNoteKind.ExtensionsUntold));
        notes.AddRange(sources.SelectMany(source => source.OfEntries).Distinct().GroupBy(note => note.Kind, note => note.Detail).Select(kind => new TakenNote(kind.Key, string.Join(", ", kind))));

        return ([.. OwnPackage.Places.Intersect(places)], isForAllFiles ? null : [.. extensions.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)], [.. notes.Distinct()]);
    }

    private static string? ConditionOf(MergedKey verb) => verb.Text(CommandValues.Condition) is { } text && !string.IsNullOrWhiteSpace(text) ? text : null;

    /// <summary>Those of the modern menu that a place of the classic one comes to. The menu of a shortcut has no command for all files.</summary>
    private IReadOnlyList<MenuPlace> PlacesFor(MenuPlace place, TypeCommands? ofTypes) =>
        place == MenuPlace.AllObjects ? [MenuPlace.AllFiles, MenuPlace.Directory]
        : place == MenuPlace.Folder ? [MenuPlace.Directory, MenuPlace.Drive]
        : OwnPackage.Places.Contains(place) ? [place]
        : !place.IsFileType || place == FileType.AppShortcuts.OwnPlace || place == FileType.DesktopAppShortcuts.OwnPlace || ofTypes?.IsOfShortcuts(place) is true || FileTypeReader.IsClassOfShortcuts(registry, place) ? []
        : place.IsKindOfFolder ? [MenuPlace.Directory]
        : [MenuPlace.AllFiles];

    /// <summary>True for a place that is about the same extension whatever program is installed.</summary>
    private static bool IsOneExtension(MenuPlace place) =>
        place.ClassKey.StartsWith('.') || FileType.Of(place) is { } type && (type.IsExtension || FileType.Special.Contains(type));

    /// <summary>Hundreds of types may have a command "open", and each of them is looked at for each: it is read once.</summary>
    private Source Read(MenuPlace place, string name, TypeCommands? ofTypes)
    {
        if (ofTypes is null)
            return Read(place, name);

        lock (ofTypes.Known)
            return ofTypes.Known.TryGetValue((place, name.ToUpperInvariant()), out var known) ? known : ofTypes.Known[(place, name.ToUpperInvariant())] = Read(place, name);
    }

    private Source Read(MenuPlace place, string name)
    {
        var verb = MergedKey.Read(registry, $@"{RegistryLocation.Classes}\{place.ClassKey}\shell\{name}");
        List<TakenNote> ofEntries = [];
        try
        {
            var (draft, because) = CommandReader.IsSubmenu(verb) ? ReadSubmenu(verb, place.IsBackground, ofEntries, within: []) : ReadCommand(verb, place.IsBackground);
            return new Source(place, verb, draft, because, ofEntries);
        }
        catch (UnauthorizedAccessException)
        {
            return new Source(place, verb, Draft: null, NotTaken.NothingInside, ofEntries);
        }
    }

    private (MenuDraft? Draft, NotTaken? Because) ReadCommand(MergedKey verb, bool isBackground)
    {
        var command = verb.Child(CommandValues.Command);
        if (verb.Has(VerbMarks.Handler) || verb.HasSubKey("DropTarget") || command.Has("DelegateExecute"))
            return (null, NotTaken.RunByCode);
        if (verb.Child("ddeexec").Text("") is { Length: > 0 })
            return (null, NotTaken.SentToApp);

        // One such as "%1" starts whatever was clicked.
        var settings = CommandValues.Read(verb, _texts, files);
        var stored = settings.Line.Program;
        if (stored.Length == 0 || stored is ['%', _])
            return (null, NotTaken.NoProgram);
        if (files.Find(stored) is not { } program)
            return (null, NotTaken.ProgramMissing);
        if (CommandTokens.Of(settings.Line.Arguments).Exists(token => token.Text is "%I" or "%i"))
            return (null, NotTaken.NeedsItem);

        return (new CommandDraft(settings with
        {
            Line = settings.Line with
            {
                // For one without a folder Windows would look among the files that were clicked first.
                Program = string.Equals(Environment.ExpandEnvironmentVariables(stored), program, StringComparison.OrdinalIgnoreCase) ? stored : program,
                Arguments = ArgumentsOf(settings.Line.Arguments, isBackground),
                // Windows does it for this name of a key.
                AsAdministrator = settings.Line.AsAdministrator || EntryNames.Order.Equals(verb.Name, "runas"),
            },
            Icon = IconOf(settings.Icon) ?? program,
            IsNeverDefault = true,
            Files = FileFilter.None,
        }), null);
    }

    /// <param name="notes">Takes what is not the same of the entries, a note for each.</param>
    /// <param name="within">The submenus it is in: one may lead to itself.</param>
    private (MenuDraft? Draft, NotTaken? Because) ReadSubmenu(MergedKey verb, bool isBackground, List<TakenNote> notes, HashSet<RegistryLocation> within)
    {
        if (verb.Has(VerbMarks.Handler))
            return (null, NotTaken.RunByCode);

        // The key of one hive may have nothing but a mark that turns the submenu off.
        var folder = verb.Locations.Select(location => SubmenuFolder.Of(registry, location)).FirstOrDefault(folder => folder.NamesIn(registry).Count > 0);
        if (folder is null || !within.Add(folder.Location))
            return (null, NotTaken.NothingInside);

        List<MenuDraft> entries = [];
        foreach (var name in folder.NamesIn(registry).Where(name => folder.MarksOf(registry, name).Count == 0))
        {
            var entry = MergedKey.Read(registry, folder.IsList ? $@"{RegistryLocation.CommandStore}\{name}" : folder.Location.Child(name).Path);
            if ((folder.IsList && name == SubmenuFolder.SeparatorName) || ((entry.Number("CommandFlags") ?? 0) & VerbMarks.Separator) != 0)
            {
                if (entries is not ([] or [.., SeparatorDraft]))
                    entries.Add(new SeparatorDraft());
                continue;
            }

            var noted = notes.Count;
            if ((CommandReader.IsSubmenu(entry) ? ReadSubmenu(entry, isBackground, notes, within) : ReadCommand(entry, isBackground)).Draft is { } draft)
            {
                entries.Add(draft);
                // Seen on the real menu: of all that says when a command is there, only this counts for an entry.
                if (ConditionOf(entry) is { } condition)
                    notes.Add(new TakenNote(TakenNoteKind.EntriesWithCondition, $"{MenuText.Shown(SettingsOf(draft).Name)} ({condition})"));
            }
            // A submenu may have named what is in it already.
            else if (notes.Count == noted)
            {
                notes.Add(new TakenNote(TakenNoteKind.EntriesLeftOut, MenuText.Shown(CommandValues.Read(entry, _texts).Name)));
            }
        }

        within.Remove(folder.Location);
        if (entries is [.., SeparatorDraft])
            entries.RemoveAt(entries.Count - 1);

        var settings = CommandValues.Read(verb, _texts);
        return entries.Count == 0
            ? (null, NotTaken.NothingInside)
            : (new SubmenuDraft(settings with { Icon = IconOf(settings.Icon) ?? "", IsNeverDefault = true, Files = FileFilter.None }, entries), null);
    }

    /// <summary>The arguments in the signs this app has. A program gets of them what it gets from the classic menu, which was tried with one: the
    /// number of the usual window for <c>%S</c>, of no key for <c>%H</c>, and nothing for the signs Windows has no use for.</summary>
    private static string ArgumentsOf(string stored, bool isBackground)
    {
        var tokens = CommandTokens.Of(stored);
        var text = new StringBuilder();
        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];
            var isAfterPath = index > 0 && tokens[index - 1].IsPath;
            text.Append(token.Kind switch
            {
                // Apps write a dot between the path of a drive and the quotation mark. Here that is not needed.
                CommandTokenKind.Text when isAfterPath && token.Text is ['.', '"', ..] => token.Text[1..],
                CommandTokenKind.Placeholder when token.IsClickedPath || (token.IsFolderPath && isBackground) => "%V",
                CommandTokenKind.Placeholder when token.IsFolderPath => "%W",
                CommandTokenKind.Placeholder => char.ToUpperInvariant(token.Text[1]) switch { 'S' => "1", 'H' => "0", _ => "" },
                CommandTokenKind.LonePercent => "",
                CommandTokenKind.Name => token.Text.Trim('%'),
                _ => token.Text,
            });
        }

        return text.ToString().Trim();
    }

    /// <returns>Null when there is none, or its file is gone.</returns>
    private string? IconOf(string stored) => _owners.IconFrom(stored) switch
    {
        null => null,
        _ when !stored.Contains('"', StringComparison.Ordinal) && Path.IsPathFullyQualified(Environment.ExpandEnvironmentVariables(stored)) => stored.Trim(),
        { Index: 0 } icon => icon.File,
        var icon => $"{icon.File},{icon.Index}",
    };

    private TypeCommands OfTypes(IReadOnlyList<string> extensions)
    {
        lock (_reading)
            return _ofTypes?.Extensions == extensions ? _ofTypes : _ofTypes = new TypeCommands(registry, types, extensions);
    }

    /// <param name="OfEntries">For a submenu, what is not the same of its entries.</param>
    private sealed record Source(MenuPlace Place, MergedKey Verb, MenuDraft? Draft, NotTaken? Because, IReadOnlyList<TakenNote> OfEntries)
    {
        public string PathInClasses => $@"{Place.ClassKey}\shell\{Verb.Name}";

        public bool IsOff { get; } = VerbMarks.Of(Verb).Count > 0;

        public string Signature { get; } = Draft is null ? "" : SignatureOf(Draft);
    }

    /// <summary>Which types of files have a command of a name, and which extensions these are.</summary>
    private sealed class TypeCommands
    {
        private readonly Dictionary<MenuPlace, List<string>> _extensions = [];
        private readonly HashSet<MenuPlace> _ofShortcuts = [];
        private readonly ILookup<string, MenuPlace> _places;

        public TypeCommands(IRegistry registry, IFileTypes types, IReadOnlyList<string> extensions)
        {
            Extensions = extensions;
            foreach (var extension in extensions)
            {
                var places = FileTypeReader.KeysOf(registry, types, new FileType(extension)).Select(key => key.Place).Where(place => place != FileType.Unknown.OwnPlace).ToList();
                if (FileTypeReader.IsClassOfShortcuts(registry, places[0]))
                {
                    _ofShortcuts.UnionWith(places);
                    continue;
                }

                foreach (var place in places)
                {
                    if (!_extensions.TryGetValue(place, out var ofPlace))
                        _extensions[place] = ofPlace = [];
                    ofPlace.Add(extension);
                }
            }

            _ofShortcuts.ExceptWith(_extensions.Keys);
            _places = _extensions.Keys.Concat(_ofShortcuts).SelectMany(place => MergedKey.Read(registry, $@"{RegistryLocation.Classes}\{place.ClassKey}\shell").SubKeys.Select(name => (Name: name, Place: place)))
                .ToLookup(found => found.Name, found => found.Place, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Those it was made for. A new reading of the menus has a list of its own.</summary>
        public IReadOnlyList<string> Extensions { get; }

        /// <summary>What was read of these menus, by the place and the name.</summary>
        public Dictionary<(MenuPlace Place, string Name), Source> Known { get; } = [];

        public IEnumerable<MenuPlace> PlacesWith(string command) => _places[command];

        /// <summary>True for a place that no files but shortcuts have.</summary>
        public bool IsOfShortcuts(MenuPlace place) => _ofShortcuts.Contains(place);

        /// <returns>Empty when none can be told.</returns>
        public IReadOnlyList<string> ExtensionsOf(MenuPlace place) =>
            _extensions.GetValueOrDefault(place)
            // The user may look at files with an extension nobody has registered.
            ?? (place.ClassKey.StartsWith('.') ? [place.ClassKey] : FileType.Of(place) is { IsExtension: true } type ? [type.Key] : []);
    }
}
