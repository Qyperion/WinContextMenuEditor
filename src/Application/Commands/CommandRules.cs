using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Commands;

public enum CommandField
{
    Name,
    Program,
    Arguments,
    ArgumentsForSeveral,
    Administrator,
    Icon,
    Menus,
    Places,
    Files,
    IconOnDark,
}

public enum CommandProblemKind
{
    NameMissing,
    NameTooLong,

    /// <summary>Windows takes a text that starts with "@" for a place to look the text up in.</summary>
    NameIsReference,
    ProgramMissing,
    ProgramNotFound,

    /// <summary>Windows takes a file without an extension for a program, and nothing is registered to open it.</summary>
    ProgramIsDocument,
    QuotationNotClosed,

    /// <summary>A link, a document or a folder is opened by another program, which gets nothing but it.</summary>
    ArgumentsUnused,

    /// <summary>Only for programs Windows has a way to start them as an administrator.</summary>
    NotForAdministrator,

    /// <summary>A shortcut to a batch file, which would get names of files past what keeps cmd from running a part of them.</summary>
    ShortcutToBatchFile,

    /// <summary>A path outside of quotation marks falls apart at its first space.</summary>
    PathNotQuoted,

    /// <summary>What cmd makes of the line cannot be told, and so not what it makes of a name in it.</summary>
    PromptNotUnderstood,

    /// <summary>cmd puts a folder in the place of <c>%CD%</c>, and runs a part of its name outside of quotation marks.</summary>
    FolderNotMarked,

    /// <summary>A second cmd gets a name, and may run a part of it.</summary>
    SecondPrompt,

    /// <summary>For cmd a path gets quotation marks, and here they become a part of a text.</summary>
    MarksTakenAlong,

    /// <summary>Where cmd has room for one path, that of a second file is a command, and starts it.</summary>
    RoomForOnePath,

    /// <summary>In the empty space nothing is clicked that could be handed over as an item of the shell.</summary>
    ItemOfBackground,
    IconNotFound,
    MenuMissing,
    PlaceMissing,

    /// <summary>The command is for the modern menu, but for none of the places that menu has commands of apps for.</summary>
    PlaceNotInModernMenu,

    /// <summary>The library behind the modern menu has paths to hand over, and no items of the shell.</summary>
    ItemOfModernMenu,
    ExtensionMissing,
    ExtensionInvalid,
    PatternInvalid,
}

/// <param name="IsFatal">False when the command may still be what the user wants.</param>
public sealed record CommandProblem(CommandField Field, CommandProblemKind Kind, bool IsFatal);

/// <summary>Finds what would keep a command from working, before it is written.</summary>
/// <param name="shortcuts">Tells where a shortcut leads; null when that need not be known.</param>
public sealed class CommandRules(IFiles files, IShortcuts? shortcuts = null)
{
    /// <param name="before">The settings as they are registered; what the user did not change is not held against them.</param>
    /// <param name="hasProgram">False for a submenu and for a command that a class runs.</param>
    /// <param name="places">What it is shown for.</param>
    /// <param name="choosesPlaces">True when that is for the user to say, and the menus too.</param>
    /// <param name="isOwn">True for a command of the user, one in a submenu as well. Of any other what may only go wrong is told once the user changes what it starts.</param>
    public IReadOnlyList<CommandProblem> Check(
        CommandSettings settings, CommandSettings? before, bool hasProgram, IReadOnlyList<MenuPlace> places, bool choosesPlaces,
        CommandMenus menus = CommandMenus.Classic, bool isOwn = false)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(places);

        List<CommandProblem> problems = [];
        if (settings.Name != before?.Name && OfName(settings.Name) is { } name)
            Add(CommandField.Name, name);
        if (hasProgram && settings.Line.Program != before?.Line.Program && OfProgram(settings.Line.Program) is { } program)
            Add(CommandField.Program, program);
        else if (hasProgram && settings.Line != before?.Line && (CommandPrompt.HasNames(settings.Line.Arguments) || CommandPrompt.HasNames(settings.Modern.ArgumentsForSeveral)) && LeadsToBatch(settings.Line.Program))
            Add(CommandField.Program, CommandProblemKind.ShortcutToBatchFile);
        // For another place or another menu the same arguments may be wrong.
        var isChecked = choosesPlaces || settings.Line.Arguments != before?.Line.Arguments;
        if (hasProgram && (isChecked || isOwn || settings.Line.Program != before?.Line.Program))
            problems.AddRange(OfArguments(CommandField.Arguments, settings, settings.Line.Arguments, places, menus).Where(problem => isChecked || !problem.IsFatal));
        if (hasProgram && !CommandLine.IsProgram(settings.Line.Program) && settings.Line.Arguments.Trim().Length > 0)
            problems.Add(new CommandProblem(CommandField.Arguments, CommandProblemKind.ArgumentsUnused, IsFatal: false));
        if (hasProgram && menus.HasFlag(CommandMenus.Modern) && settings.SelectionLimit is SelectionLimit.Together)
            problems.AddRange(OfArguments(CommandField.ArgumentsForSeveral, settings, settings.Modern.ArgumentsForSeveral, places, menus));
        if (hasProgram && settings.Line.AsAdministrator && !CommandLine.CanBeElevated(settings.Line.Program)
            && (settings.Line.Program, true) != (before?.Line.Program, before?.Line.AsAdministrator))
        {
            Add(CommandField.Administrator, CommandProblemKind.NotForAdministrator);
        }

        if (settings.Icon != before?.Icon && !IsIcon(settings.Icon))
            Add(CommandField.Icon, CommandProblemKind.IconNotFound);
        if (choosesPlaces && menus is CommandMenus.None)
            Add(CommandField.Menus, CommandProblemKind.MenuMissing);
        if (choosesPlaces && places.Count == 0)
            Add(CommandField.Places, CommandProblemKind.PlaceMissing);
        else if (choosesPlaces && menus.HasFlag(CommandMenus.Modern) && !places.Intersect(OwnPackage.Places).Any())
            Add(CommandField.Places, CommandProblemKind.PlaceNotInModernMenu);
        if (settings.Files != before?.Files && places.Contains(MenuPlace.AllFiles) && OfFiles(settings.Files) is { } files)
            Add(CommandField.Files, files);
        if (menus.HasFlag(CommandMenus.Modern) && settings.Modern.IconOnDark != before?.Modern.IconOnDark && !IsIcon(settings.Modern.IconOnDark))
            Add(CommandField.IconOnDark, CommandProblemKind.IconNotFound);

        return problems;

        void Add(CommandField field, CommandProblemKind kind) => problems.Add(new CommandProblem(field, kind, IsFatal: true));
    }

    /// <summary>True for what <see cref="LineFor"/> has another program for: opened by itself it may be shown in an editor, or not get the
    /// arguments.</summary>
    public static bool IsScript(string file) => LineFor(file, "").Program != file;

    /// <summary>What to start for a file the user picked: Windows has a program for each kind of script and of its own tools, and what they are
    /// to do comes after the script. Anything else is only opened.</summary>
    public static CommandLine LineFor(string file, string arguments)
    {
        ArgumentNullException.ThrowIfNull(file);

        var (program, start) = Path.GetExtension(file).ToUpperInvariant() switch
        {
            ".PS1" => (@"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe", $"-ExecutionPolicy Bypass -File {Quoted(file)}"),
            ".VBS" or ".JS" or ".WSF" => (@"%SystemRoot%\System32\wscript.exe", Quoted(file)),
            ".MSC" => (@"%SystemRoot%\System32\mmc.exe", Quoted(file)),
            _ => (file, ""),
        };
        return new CommandLine(program, CommandLine.IsProgram(program) ? $"{start} {arguments}".Trim() : "");

        static string Quoted(string path) => $"\"{path.Replace("%", "%%", StringComparison.Ordinal)}\"";
    }

    /// <summary>What a command for the file has its icon from until the user chooses one. A script and a batch file have none of their own; what runs them
    /// does.</summary>
    public static string IconFor(string file) => LineFor(file, "").Program is var program && CommandPrompt.IsBatch(program) ? CommandPrompt.Program : program;

    /// <summary>The program as it goes into a command: users paste it with the quotation marks Explorer copies it in.</summary>
    public static string ProgramFrom(string typed)
    {
        ArgumentNullException.ThrowIfNull(typed);

        return typed.Trim() is ['"', .. var path, '"'] && !path.Contains('"', StringComparison.Ordinal) ? path.Trim() : typed.Trim();
    }

    /// <summary>The program as it is stored. For one without a folder Windows would look among the files that were clicked before it looks among its
    /// own. One without its extension gets that: a batch file is told by it.</summary>
    public string Stored(string program) =>
        CommandLine.IsLink(program) ? program
        : Environment.ExpandEnvironmentVariables(program) is var path && !Path.IsPathFullyQualified(path) ? files.Find(program) ?? program
        // By its name alone a folder could be a program without an extension.
        : !program.EndsWith('\\') && files.IsFolder(path) ? program + '\\'
        : !program.EndsWith('\\') && !Path.HasExtension(path) && files.Find(program) is { } found ? program.TrimEnd() + Path.GetExtension(found)
        : program;

    private bool LeadsToBatch(string program) => string.Equals(Path.GetExtension(program), ".lnk", StringComparison.OrdinalIgnoreCase)
        && files.Find(program) is { } file && files.ReadSmall(file) is { } bytes && shortcuts?.Read(bytes) is { } shortcut && (CommandPrompt.IsBatch(shortcut.Target) || CommandPrompt.IsBatch(shortcut.OtherTarget ?? ""));

    private static CommandProblemKind? OfName(string name)
    {
        var stored = MenuText.ToStore(name);
        return MenuText.Shown(stored).Length == 0 ? CommandProblemKind.NameMissing
            : stored.StartsWith('@') ? CommandProblemKind.NameIsReference
            : stored.Length > MenuText.Longest ? CommandProblemKind.NameTooLong
            : null;
    }

    private static CommandProblemKind? OfFiles(FileFilter files) => files.Kind switch
    {
        FileFilterKind.Extensions when files.Extensions.Count == 0 => CommandProblemKind.ExtensionMissing,
        FileFilterKind.Extensions when !files.Extensions.All(FileFilter.IsExtension) => CommandProblemKind.ExtensionInvalid,
        FileFilterKind.NamePattern when files.Text.Length == 0 || !FileFilter.IsPattern(files.Text) => CommandProblemKind.PatternInvalid,
        _ => null,
    };

    private bool IsIcon(string text) => text.Trim() is not { Length: > 0 } icon || new FileOwners(files).IconFrom(icon) is not null;

    private CommandProblemKind? OfProgram(string program) =>
        program.Length == 0 ? CommandProblemKind.ProgramMissing
        : CommandLine.IsLink(program) || files.IsFolder(Environment.ExpandEnvironmentVariables(program)) ? null
        : files.Find(program) is not { } path ? CommandProblemKind.ProgramNotFound
        // A program begins with these two letters, whatever it is called.
        : !Path.HasExtension(path) && files.ReadSmall(path) is { } bytes && !bytes.AsSpan().StartsWith("MZ"u8) ? CommandProblemKind.ProgramIsDocument
        : null;

    private IEnumerable<CommandProblem> OfArguments(CommandField field, CommandSettings settings, string arguments, IReadOnlyList<MenuPlace> places, CommandMenus menus)
    {
        var (program, tokens) = (settings.Line.Program, CommandTokens.Of(arguments));
        // For cmd a backslash before a mark is nothing special.
        if (!CommandTokens.IsClosed(arguments) && !(CommandPrompt.Reads(program) && CommandPrompt.IsClosed(arguments)))
        {
            yield return new CommandProblem(field, CommandProblemKind.QuotationNotClosed, IsFatal: true);
        }
        else if (CommandPrompt.Reads(program))
        {
            var comesAtOnce = menus.HasFlag(CommandMenus.Modern) && settings.SelectionLimit is SelectionLimit.Together && settings.Modern.Separator.Length == 0
                && (field is CommandField.ArgumentsForSeveral || settings.Modern.ArgumentsForSeveral.Trim().Length == 0);
            foreach (var kind in OfPrompt(settings, arguments, places, comesAtOnce))
                yield return new CommandProblem(field, kind, IsFatal: false);
        }
        else if (CommandLine.IsProgram(program) && tokens.Exists(token => token is { NeedsQuotes: true, IsQuoted: false }))
        {
            yield return new CommandProblem(field, CommandProblemKind.PathNotQuoted, IsFatal: false);
        }

        if (!tokens.Exists(token => token.Text is "%I" or "%i"))
            yield break;

        if (menus.HasFlag(CommandMenus.Modern))
            yield return new CommandProblem(field, CommandProblemKind.ItemOfModernMenu, IsFatal: true);
        else if (field is CommandField.Arguments && menus.HasFlag(CommandMenus.Classic) && places.Any(place => place.IsBackground))
            yield return new CommandProblem(field, CommandProblemKind.ItemOfBackground, IsFatal: true);
    }

    /// <param name="comesAtOnce">True when the paths of several files are put one behind the other.</param>
    private IEnumerable<CommandProblemKind> OfPrompt(CommandSettings settings, string arguments, IReadOnlyList<MenuPlace> places, bool comesAtOnce)
    {
        var line = PromptLine.Read(settings.Line.Program, arguments);
        // The root of a drive has no name to run a part of. What a loop finds there has.
        var ofNames = places.Count > 0 && places.All(place => place == MenuPlace.Drive)
            ? PromptLine.Read(settings.Line.Program, string.Concat(CommandTokens.Of(arguments).Select(token => token.NeedsQuotes ? "x" : token.Text))) : line;
        var mayBeBatch = places.Count == 0 || places.Any(place => MayBeBatch(place, settings.Files));
        var isReadTwice = ofNames.Doubts.HasFlag(PromptDoubts.SecondPrompt) || ofNames.Started.Any(started => NeedsPrompt(started, mayBeBatch));
        if (line.Doubts.HasFlag(PromptDoubts.NotUnderstood) || (!isReadTwice && line.GivenByLoop.Any(IsBatch)))
            yield return CommandProblemKind.PromptNotUnderstood;
        if (comesAtOnce && line.Doubts.HasFlag(PromptDoubts.OnlyForOne))
            yield return CommandProblemKind.RoomForOnePath;
        if (line.Doubts.HasFlag(PromptDoubts.FolderNotMarked))
            yield return CommandProblemKind.FolderNotMarked;
        if (isReadTwice)
            yield return CommandProblemKind.SecondPrompt;
        if (line.Doubts.HasFlag(PromptDoubts.MarksTakenAlong) || line.Given.Any(IsBatch))
            yield return CommandProblemKind.MarksTakenAlong;
    }

    private bool IsBatch(string program) => CommandPrompt.IsBatch(files.Find(program) ?? program);

    /// <summary>True where a batch file may be clicked.</summary>
    private static bool MayBeBatch(MenuPlace place, FileFilter files)
    {
        IReadOnlyList<string> extensions = place == MenuPlace.AllFiles ? files.Extensions : FileType.Of(place)?.Extension is { } extension ? [extension] : [];
        return place.MayBeFile && (extensions.Count == 0 || extensions.Any(CommandPrompt.IsBatch));
    }

    /// <summary>True when "start" may have another cmd run it, as it has a batch file and a command of cmd.</summary>
    /// <param name="mayBeBatch">True when what was clicked may be such a file.</param>
    private bool NeedsPrompt(string started, bool mayBeBatch) =>
        !CommandLine.IsLink(started) && !PromptLine.IsFolder(started)
        && !(CommandTokens.Of(started) is [var name] && (name.IsFolderPath || (name.IsClickedPath && !mayBeBatch)))
        && (PromptLine.IsOwn(started) || (files.Find(started) is { } file ? CommandPrompt.IsBatch(file) : !IsOtherFile(started)));

    /// <summary>True for a program or a document by its extension, whatever is before that. A variable may hold any.</summary>
    private static bool IsOtherFile(string file) =>
        !CommandPrompt.IsBatch(file) && Path.GetExtension(file) is var extension && FileFilter.IsExtension(extension) && !extension.AsSpan().ContainsAny('%', '!');
}
