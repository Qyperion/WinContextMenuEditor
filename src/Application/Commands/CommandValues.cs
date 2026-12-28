using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Commands;

/// <summary>The settings of a command as the values of its key.</summary>
internal static class CommandValues
{
    public const string SubCommands = "SubCommands";
    public const string SharedSubCommands = "ExtendedSubCommandsKey";
    public const string Condition = "AppliesTo";
    public const string Command = "command";

    private const string Shield = "HasLUAShield";
    public const string Shift = "Extended";
    private const string OnlyInExplorer = "OnlyInBrowserWindow";
    private const string NoWorkingFolder = "NoWorkingDirectory";
    private const string NeverDefault = "NeverDefault";
    private const string Gray = "ShowAsDisabledIfHidden";
    private const string Selection = "MultiSelectModel";

    // Windows reads none of these: they are for the library behind the modern menu.
    public const string Places = "Places";
    public const string Order = "Order";
    public const string TurnedOff = "TurnedOff";
    private const string Extensions = "Extensions";
    private const string NamePattern = "NamePattern";
    public const string IconOnDark = "IconOnDark";
    public const string WorkingFolder = "WorkingFolder";
    public const string Window = "Window";
    public const string AsAdministrator = "AsAdministrator";
    public const string ArgumentsForSeveral = "ArgumentsForSeveral";
    public const string Separator = "Separator";
    public const string TakenFrom = "TakenFrom";

    // None of the characters a name of a key may have.
    private const char Divider = '|';

    /// <param name="texts">Null when no text can be a reference to one of Windows.</param>
    /// <param name="files">See <see cref="CommandLine.Parse"/>.</param>
    public static CommandSettings Read(MergedKey verb, ItemTexts? texts = null, IFiles? files = null)
    {
        var line = CommandLine.Parse(verb.Child(Command).Text("") ?? "", files);
        return new CommandSettings
        {
            Name = Named(verb.Text("MUIVerb")) ?? Named(verb.Text("")) ?? texts?.OfSystemVerb(verb.Name) ?? verb.Name,
            Line = line with
            {
                AsAdministrator = line.AsAdministrator || verb.Has(AsAdministrator),
                Window = Enum.TryParse<CommandWindow>(verb.Text(Window), ignoreCase: true, out var window) ? window : line.Window,
            },
            Icon = verb.Text("Icon") ?? "",
            Position = Enum.TryParse<CommandPosition>(verb.Text("Position"), ignoreCase: true, out var position) ? position : CommandPosition.Usual,
            SelectionLimit = verb.Text(Selection)?.ToUpperInvariant() switch
            {
                "SINGLE" => SelectionLimit.One,
                "PLAYER" => SelectionLimit.None,
                "TOGETHER" => SelectionLimit.Together,
                _ => SelectionLimit.Fifteen,
            },
            NeedsShift = verb.Has(Shift),
            HasShield = verb.Has(Shield),
            IsOnlyInExplorer = verb.Has(OnlyInExplorer),
            KeepsWorkingFolder = verb.Has(NoWorkingFolder),
            IsNeverDefault = verb.Has(NeverDefault),
            IsGrayWhenUnavailable = verb.Has(Gray),
            Files = verb.Text(NamePattern) is { } pattern ? new FileFilter(FileFilterKind.NamePattern, pattern)
                : verb.Text(Extensions) is { } extensions ? new FileFilter(FileFilterKind.Extensions, extensions)
                : FileFilter.OfCondition(verb.Text(Condition)) ?? FileFilter.None,
            Modern = new ModernSettings
            {
                IconOnDark = verb.Text(IconOnDark) ?? "",
                WorkingFolder = verb.Text(WorkingFolder) ?? "",
                ArgumentsForSeveral = verb.Text(ArgumentsForSeveral) ?? "",
                Separator = verb.Text(Separator) ?? "",
                TakenFrom = string.Join('\n', verb.Texts(TakenFrom) ?? []),
            },
        };

        string? Named(string? stored) => texts is null ? string.IsNullOrWhiteSpace(stored) ? null : stored : texts.WithAccessKey(stored);
    }

    /// <summary>The places a command of the modern menu is shown for.</summary>
    public static IReadOnlyList<MenuPlace> PlacesOf(MergedKey verb) =>
        [.. (verb.Text(Places) ?? "").Split(Divider, StringSplitOptions.RemoveEmptyEntries).Select(place => new MenuPlace(place)).Intersect(OwnPackage.Places)];

    public static RegistryValue Of(IEnumerable<MenuPlace> places) =>
        RegistryValue.OfText(string.Join(Divider, OwnPackage.Places.Intersect(places).Select(place => place.ClassKey)));

    /// <summary>Writes what is different, and leaves everything else in the key as it is: also what this app knows nothing of.</summary>
    public static void Write(WriteList writes, CommandKey key, CommandSettings before, CommandSettings after)
    {
        foreach (var ((name, old), (_, value)) in Of(before, key.Place).Zip(Of(after, key.Place)))
        {
            if (value != old)
                Set(writes, key.Location, name, value);
        }

        if (after.Line != before.Line)
            Set(writes, key.Location.Child(Command), "", after.Line.For(key.Place));
    }

    public static IReadOnlyList<NamedValue> Stored(CommandSettings settings, MenuPlace? place) =>
        [.. Of(settings, place).Where(value => value.Value is not null).Select(value => new NamedValue(value.Name, value.Value!))];

    /// <summary>A copy of a command as it has to be for another place, where some of its values may mean something else.</summary>
    public static RegistryTree Over(RegistryTree copy, CommandSettings settings, MenuPlace? place)
    {
        var decided = Of(settings, place).ToList();
        return copy with
        {
            Values =
            [
                .. copy.Values.Where(value => !decided.Exists(other => EntryNames.Order.Equals(other.Name, value.Name))),
                .. decided.Where(value => value.Value is not null).Select(value => new NamedValue(value.Name, value.Value!)),
            ],
        };
    }

    /// <summary>Every value the settings decide on; null for one they leave out.</summary>
    private static IEnumerable<(string Name, RegistryValue? Value)> Of(CommandSettings settings, MenuPlace? place) =>
        place is null ? OfModern(settings) : OfClassic(settings, place);

    private static IEnumerable<(string Name, RegistryValue? Value)> OfModern(CommandSettings settings)
    {
        yield return ("MUIVerb", RegistryValue.OfText(MenuText.ToStore(settings.Name)));
        yield return ("Icon", PathOf(settings.Icon));
        yield return (IconOnDark, PathOf(settings.Modern.IconOnDark));
        yield return (Extensions, settings.Files.Extensions.Count > 0 ? RegistryValue.OfText(settings.Files.Stored) : null);
        yield return (NamePattern, settings.Files.Kind is FileFilterKind.NamePattern ? RegistryValue.OfText(settings.Files.Text) : null);
        yield return (Selection, settings.SelectionLimit switch
        {
            SelectionLimit.One => RegistryValue.OfText("Single"),
            SelectionLimit.None => RegistryValue.OfText("Player"),
            SelectionLimit.Together => RegistryValue.OfText("Together"),
            _ => null,
        });
        yield return (WorkingFolder, PathOf(settings.Modern.WorkingFolder));
        yield return Flag(NoWorkingFolder, settings.KeepsWorkingFolder);
        yield return Flag(OnlyInExplorer, settings.IsOnlyInExplorer);
        yield return (ArgumentsForSeveral, TextOf(settings.Modern.ArgumentsForSeveral.Trim()));
        yield return (Separator, TextOf(settings.Modern.Separator));
        yield return (Window, settings.Line.Window is CommandWindow.Usual ? null : RegistryValue.OfText(settings.Line.Window.ToString()));
        yield return Flag(AsAdministrator, settings.Line.AsAdministrator);
        yield return (TakenFrom, settings.Modern.TakenFrom.Length > 0 ? RegistryValue.OfTexts(settings.Modern.TakenFrom.Split('\n')) : null);
    }

    private static IEnumerable<(string Name, RegistryValue? Value)> OfClassic(CommandSettings settings, MenuPlace place)
    {
        yield return ("MUIVerb", RegistryValue.OfText(MenuText.ToStore(settings.Name)));
        yield return ("Icon", PathOf(settings.IconInClassic.Length > 0 ? settings.IconInClassic : settings.Icon));
        yield return ("Position", settings.Position is CommandPosition.Usual ? null : RegistryValue.OfText(settings.Position.ToString()));
        yield return (Selection, settings.SelectionLimit switch
        {
            // In the empty space nothing is selected, and "one" would not be met.
            _ when place.IsBackground => null,
            SelectionLimit.One => RegistryValue.OfText("Single"),
            SelectionLimit.None or SelectionLimit.Together => RegistryValue.OfText("Player"),
            _ => null,
        });
        yield return (Condition, place == MenuPlace.AllFiles && settings.Files.Condition is { } condition ? RegistryValue.OfText(condition) : null);
        yield return Flag(Shift, settings.NeedsShift);
        yield return Flag(Shield, settings.HasShield);
        yield return Flag(OnlyInExplorer, settings.IsOnlyInExplorer);
        yield return Flag(NoWorkingFolder, settings.KeepsWorkingFolder);
        // In a class of files or of a kind of folders it could become what a double-click does.
        yield return Flag(NeverDefault, settings.IsNeverDefault || place.IsFileType);
        yield return Flag(Gray, settings.IsGrayWhenUnavailable);
    }

    private static (string, RegistryValue?) Flag(string name, bool isSet) => (name, isSet ? RegistryValue.OfText("") : null);

    private static RegistryValue? TextOf(string text) => text.Length > 0 ? RegistryValue.OfText(text) : null;

    private static RegistryValue? PathOf(string text) => text.Trim() is { Length: > 0 } path
        ? RegistryValue.OfText(path, CommandTokens.HasVariable(path) ? RegistryValueType.ExpandableText : RegistryValueType.Text)
        : null;

    /// <summary>Windows puts the keys of both hives together, so a value is changed where Windows takes it from, and removed wherever it
    /// is.</summary>
    private static void Set(WriteList writes, RegistryLocation key, string name, RegistryValue? value)
    {
        var stored = MergedKey.Read(writes.Registry, key.Path).All(name).ToList();
        if (value is not null)
        {
            writes.Set(stored is [var first, ..] ? first.Key : key, name, value);
            return;
        }

        foreach (var (location, storedName, _) in stored)
            writes.Set(location, storedName, value: null);
    }
}
