using System.Text;
using System.Text.RegularExpressions;

using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Commands;

/// <summary>How the window of a program is to look when it starts; the program may do as it likes.</summary>
public enum CommandWindow
{
    Usual,
    Minimized,
    Maximized,
    Hidden,
}

/// <summary>What a command starts. The user writes it once; what Windows has to be given is not the same for each place, and is put
/// together here.</summary>
/// <param name="Program">Without quotation marks. Environment variables may be in it. It may also be a link, a document or a folder that Windows
/// opens with the program for it; a folder then ends with a backslash.</param>
/// <param name="Arguments">As a program gets them, but for what is filled in: <c>%V</c> is the path of what was clicked, <c>%W</c> the folder
/// it is in, <c>%FileName%</c> and the like parts of its name, <c>%NAME%</c> an environment variable. Any other percent sign is itself.</param>
public sealed partial record CommandLine(string Program, string Arguments, bool AsAdministrator = false, CommandWindow Window = CommandWindow.Usual)
{
    public const string HiddenByPowerShell = "-WindowStyle Hidden";

    private static readonly string[] Startable = [".exe", ".com", ".bat", ".cmd"];

    private const string PowerShell = @"""%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"" -NoProfile -NonInteractive -WindowStyle Hidden -Command ";

    // PowerShell starts what Windows has no way for. It takes the rest of its command line as data, behind the sign of a comment: a name of
    // a file such as "$(calc).txt" must not become a part of the script. Behind the mark is "A" for an administrator, the number of the
    // look of the window, the path of what was clicked if its name is needed, a bar, and the command. No path has a bar in it, and no name a
    // colon, so nothing a file is called is taken for a sign of the parts. The script spells the mark in two parts, so the first is the one
    // put here.
    // As an administrator Windows itself starts a command whose key is named "runas". But the keys of one name are one item to a menu, so
    // there could be a single such command, and none for programs, which have one from Windows.
    private const string Reading =
        @"""$l=[Environment]::CommandLine;$l=$l.Substring($l.IndexOf(' #'+': ')+4);$b=$l.IndexOf('|');$p=$l.Substring(3,$b-3);$f=$l.Substring($b+2);$q=$f.IndexOf([char]34);"
        + @"$n=[IO.Path]::GetFileName($p.TrimEnd('\'));$e='';if(!$n-and$p){$n=$p.Substring(0,1)};if(![IO.Directory]::Exists($p)){$e=[IO.Path]::GetExtension($n)};"
        + @"$a=$f.Substring($q+1).Replace('<:n>',$n).Replace('<:b>',$n.Substring(0,$n.Length-$e.Length)).Replace('<:e>',$e);";

    // No Start-Process: it takes a bracket in the path of the program or of the folder for a pattern, and starts another program, or in
    // another folder.
    private const string Starter = PowerShell + Reading
        + @"$i=[Diagnostics.ProcessStartInfo]@{FileName=$f.Substring(0,$q);Arguments=$a.Trim();WindowStyle=[int]$l.Substring(1,1);WorkingDirectory=[Environment]::CurrentDirectory};"
        + @"if($l[0]-eq'A'){$i.Verb='RunAs'};[void][Diagnostics.Process]::Start($i)"" #: ";

    // What earlier versions wrote is still in menus, and has to be read.
    private const string EarlierStarter = PowerShell + Reading
        + @"$s=@{FilePath=$f.Substring(0,$q);WindowStyle=[int]$l.Substring(1,1)};if($a.Trim()){$s.ArgumentList=' '+$a};if($l[0]-eq'A'){$s.Verb='RunAs'};Start-Process @s"" #: ";

    private const string EarlierElevation = PowerShell
        + @"""$l=[Environment]::CommandLine;$l=$l.Substring($l.IndexOf(' #'+': ')+5);$q=$l.IndexOf([char]34);"
        + @"Start-Process -Verb RunAs $l.Substring(0,$q) (' '+$l.Substring($q+1))"" #: ";

    /// <summary>In the order of the numbers .NET has for them.</summary>
    private static readonly CommandWindow[] Windows = [CommandWindow.Usual, CommandWindow.Hidden, CommandWindow.Minimized, CommandWindow.Maximized];

    private static readonly (string Name, string Sign)[] Names = [(CommandTokens.FileName, "<:n>"), (CommandTokens.BaseName, "<:b>"), (CommandTokens.Extension, "<:e>")];

    /// <summary>Keeps a quotation mark from being taken for a part of the path: <c>"C:\"</c> is not closed, <c>"C:\\."</c> is, and
    /// leads to the same folder.</summary>
    private const string EndOfFolder = @"\.";

    /// <summary>Stands between a percent sign and the name of a variable that is not meant: Windows fills in variables first, also between
    /// doubled signs. Of the arguments a program gets nothing is left of it.</summary>
    private const string NoVariable = "%*";

    /// <param name="files">Tells where a program without quotation marks ends; null when that need not be known.</param>
    public static CommandLine Parse(string stored, IFiles? files = null)
    {
        ArgumentNullException.ThrowIfNull(stored);

        var text = WithoutStarter(stored.Trim(), out var asAdministrator, out var window);
        var isStarted = text.Length < stored.Trim().Length;
        var program = ProgramsIn(text).FirstOrDefault(program => files?.Find(program) is not null) ?? ProgramsIn(text).FirstOrDefault() ?? "";
        var end = text.StartsWith('"') ? Math.Min(program.Length + 2, text.Length) : program.Length;

        if (text.Contains(HiddenByPowerShell, StringComparison.OrdinalIgnoreCase))
            window = CommandWindow.Hidden;

        var arguments = Names.Aggregate(
            FolderEnd().Replace(KeptVariable().Replace(text[end..].TrimStart(), ""), "${path}"), (arguments, name) => arguments.Replace(name.Sign, name.Name, StringComparison.Ordinal));
        return new CommandLine(
            isStarted ? KeptVariable().Replace(program, "").Replace("%%", "%", StringComparison.Ordinal) : program,
            CommandPrompt.IsItself(program) ? CommandPrompt.Unwrapped(arguments) : arguments,
            asAdministrator,
            window);
    }

    /// <summary>True for an address on the web or in Windows, such as <c>https://…</c>, <c>ms-settings:…</c> and <c>shell:AppsFolder\…</c>.</summary>
    public static bool IsLink(string program) => Link().IsMatch(program);

    /// <summary>False for what is not started itself: Windows has to find the program that opens it.</summary>
    public static bool IsProgram(string program)
    {
        ArgumentNullException.ThrowIfNull(program);

        return !IsLink(program) && !program.EndsWith('\\') && (Path.GetExtension(program) is not { Length: > 0 } extension || IsStartable(extension));
    }

    /// <summary>True for the extension of a program or a batch file.</summary>
    internal static bool IsStartable(string extension) => Startable.Contains(extension, StringComparer.OrdinalIgnoreCase);

    /// <summary>False when Windows would refuse to start it as an administrator. In the classic menu nobody would be told.</summary>
    public static bool CanBeElevated(string program)
    {
        ArgumentNullException.ThrowIfNull(program);

        if (IsLink(program) || program.EndsWith('\\'))
            return program.StartsWith(InstalledApp.ById, StringComparison.OrdinalIgnoreCase);

        // Of a shortcut that which it leads to is started so. A name without an extension is that of a program.
        return Path.GetExtension(program) is "" || string.Equals(Path.GetExtension(program), ".lnk", StringComparison.OrdinalIgnoreCase) || ShortcutSettings.CanStartAsAdministrator(program);
    }

    /// <summary>True when the classic menu has PowerShell start it, which takes a moment. PowerShell that hides its window need not be started by
    /// another one.</summary>
    public bool NeedsPowerShell => AsAdministrator || CommandTokens.HasName(Arguments) || !IsProgram(Program)
        || (Window is not CommandWindow.Usual && !(Window is CommandWindow.Hidden && Arguments.Contains(HiddenByPowerShell, StringComparison.OrdinalIgnoreCase)));

    /// <summary>The value for the <c>command</c> key of a place.</summary>
    /// <param name="place">Null for the modern menu. There the library of this app reads the line, so nothing has to be spelled in a
    /// way that Windows understands.</param>
    public RegistryValue For(MenuPlace? place)
    {
        if (place is null)
            return Stored($"\"{Program}\"{(Arguments.Trim().Length > 0 ? " " : "")}{Arguments.Trim()}");

        // Windows looks for the program before it fills in the percent signs, but PowerShell gets the program as an argument.
        var hasNames = CommandTokens.HasName(Arguments);
        var starter = NeedsPowerShell ? $"{Starter}{(AsAdministrator ? 'A' : '-')}{Array.IndexOf(Windows, Window)} {(hasNames ? "%V" : "")}|" : "";
        // A batch file it finds as well, but starts by the line with the percent signs filled in, and there is no such file.
        var isForPrompt = CommandPrompt.IsBatch(Program) && (starter.Length > 0 || CommandTokens.Of(Program).Exists(token => !token.IsKnownVariable && token.Text.Contains('%', StringComparison.Ordinal)));
        var program = starter.Length == 0 && !isForPrompt ? Program : Joined(
            CommandTokens.Of(Program),
            (token, _) => !token.IsKnownVariable ? token.Text.Replace("%", "%%", StringComparison.Ordinal) : IsLink(Program) ? $"%%{NoVariable}{token.Text[1..]}%" : token.Text);
        var arguments = ArgumentsFor(place, written => Array.Find(Names, name => string.Equals(name.Name, written, StringComparison.OrdinalIgnoreCase)).Sign);
        if (CommandPrompt.IsItself(Program) && CommandPrompt.HasNames(Arguments))
            arguments = CommandPrompt.Wrapped(arguments);

        var command = $"\"{program}\"{(arguments.Length > 0 ? " " : "")}{arguments}";
        return Stored(starter + (isForPrompt ? CommandPrompt.BatchCommand(command) : command));

        static RegistryValue Stored(string text) =>
            RegistryValue.OfText(text, CommandTokens.HasVariable(text) ? RegistryValueType.ExpandableText : RegistryValueType.Text);
    }

    /// <summary>The command as its author wrote it: what this app puts before one for PowerShell is the same in all of them, and only hides it.</summary>
    public static string AsWritten(string stored)
    {
        // Behind the end of a line PowerShell would run what looks like a part of the command.
        if (WithoutStarter(stored) == stored || stored.AsSpan().ContainsAny('\r', '\n'))
            return stored;

        var line = Parse(stored);
        return $"\"{line.Program}\" {line.Arguments}".Trim();
    }

    /// <summary>The command itself, when the line only has PowerShell or cmd start it.</summary>
    internal static string WithoutStarter(string stored) => WithoutStarter(stored, out _, out _);

    private static string WithoutStarter(string stored, out bool asAdministrator, out CommandWindow window)
    {
        var command = WithoutPowerShell(stored, out asAdministrator, out window);
        return CommandPrompt.WithoutBatchCommand(command) ?? command;
    }

    private static string WithoutPowerShell(string stored, out bool asAdministrator, out CommandWindow window)
    {
        (asAdministrator, window) = (false, CommandWindow.Usual);
        if (stored.StartsWith(EarlierElevation, StringComparison.OrdinalIgnoreCase))
        {
            asAdministrator = true;
            return stored[EarlierElevation.Length..];
        }

        var starter = Array.Find([Starter, EarlierStarter], starter => stored.StartsWith(starter, StringComparison.OrdinalIgnoreCase));
        if (starter is null || Behind().Match(stored[starter.Length..]) is not { Success: true } start)
            return stored;

        (asAdministrator, window) = (start.Groups["rights"].Value is "A", Windows[start.Groups["window"].Value[0] - '0']);
        return start.Groups["command"].Value;
    }

    /// <summary>What may be the program, most likely first: Windows tries a path without quotation marks up to each of its
    /// spaces.</summary>
    internal static IEnumerable<string> ProgramsIn(string commandLine)
    {
        var text = commandLine.Trim();
        if (text.StartsWith('"'))
        {
            var end = text.IndexOf('"', 1);
            yield return end < 0 ? text[1..] : text[1..end];
            yield break;
        }

        for (var space = text.IndexOf(' ', StringComparison.Ordinal); space >= 0; space = text.IndexOf(' ', space + 1))
            yield return text[..space];

        if (text.Length > 0)
            yield return text;
    }

    /// <summary>The arguments as the classic menu has to be given them, with the parts of a name as the user writes them.</summary>
    internal string ArgumentsFor(MenuPlace place) => ArgumentsFor(place, name => name);

    private string ArgumentsFor(MenuPlace place, Func<string, string> nameOf) => Joined(CommandPrompt.Reads(Program) ? PromptLine.Read(Program, Arguments.Trim()).Tokens : CommandTokens.Of(Arguments.Trim()), (token, next) =>
    {
        var text = token.Kind is CommandTokenKind.LonePercent ? "%%"
            : token.Kind is CommandTokenKind.Name ? nameOf(token.Text)
            // Windows leaves a variable it does not know as it is, and then takes the sign and the letter behind it for a path: "%D0%" of a
            // link would become the path of the file that was clicked.
            : token.Kind is CommandTokenKind.Variable && !token.IsKnownVariable ? $"%{token.Text}%"
            // Nothing was clicked, so Windows refuses to start a command with any other name of the path.
            : token.IsClickedPath && place.IsBackground ? "%V"
            : token.Text;

        // For cmd the backslash in "%V\" is one of the path: the root of a drive has two then, and is closed.
        var mayBeRoot = token.IsFolderPath || (token.IsClickedPath && place.MayBeRoot);
        return mayBeRoot && !token.IsReadByPrompt && token.IsQuoted && (next is ['"', ..] || (next is ['\\', '"', ..] && !CommandPrompt.Reads(Program))) ? text + EndOfFolder : text;
    });

    /// <param name="textOf">Takes a part and the text of the one behind it.</param>
    internal static string Joined(List<CommandToken> tokens, Func<CommandToken, string, string> textOf)
    {
        var text = new StringBuilder();
        for (var index = 0; index < tokens.Count; index++)
        {
            var (token, next) = (tokens[index], index + 1 < tokens.Count ? tokens[index + 1].Text : "");
            if (token.Kind is CommandTokenKind.Text && next is ['%', ..] && index > 0 && !tokens[index - 1].IsKnownVariable && text is [.., '%'] && CommandTokens.IsKnownVariable(token.Text))
                text.Append(NoVariable);
            text.Append(textOf(token, next));
        }

        return text.ToString();
    }

    [GeneratedRegex(@"(?<path>%[01LVDW])\\\.(?=\\?"")", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex FolderEnd();

    [GeneratedRegex(@"^(?<rights>[A-])(?<window>[0-3]) (%V)?\|(?<command>"".*)$", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture | RegexOptions.Singleline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Behind();

    [GeneratedRegex(@"(?<=%%)%\*(?=[^%\s""]+%)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex KeptVariable();

    // One letter before the colon is a drive.
    [GeneratedRegex("^[a-z][a-z0-9+.-]+:", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Link();
}
