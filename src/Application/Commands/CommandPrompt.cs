using System.Buffers;
using System.Text.RegularExpressions;

namespace WinContextMenuEditor.Application.Commands;

/// <summary>What goes through cmd, the Command Prompt: cmd itself and batch files. Whoever names a file may write signs of cmd into the name. Within
/// quotation marks they mean nothing, all but the percent sign: cmd fills in variables before it looks for the marks, and <c>%CMDCMDLINE%</c> has some.</summary>
/// <remarks>None of it is documented in full; each rule was seen on Windows 11, build 26100.</remarks>
internal static partial class CommandPrompt
{
    /// <summary>cmd takes 8191 characters with its own path. A batch file that hands its arguments on puts a program before them.</summary>
    public const int LongestArguments = 7500;

    public const string Program = @"%SystemRoot%\System32\cmd.exe";

    /// <summary>Windows starts a batch file as an administrator with its path and the arguments behind <c>/C</c> as they are. cmd takes away the first and the
    /// last quotation mark then, and what stood between marks stands outside of them. With one more pair and <c>/s</c> that pair is what goes.</summary>
    private const string BatchSwitches = "/e:on /v:off /s /c";

    private const string BatchStart = $"\"{Program}\" {BatchSwitches} \"";

    /// <summary>A percent sign, and then a variable that is always empty: so the sign is not the start of another one.</summary>
    private const string PercentSign = "%%cd:~,%";

    /// <summary>Longer lines are not looked at for what they start: cmd takes no more than 8191 signs, half of what is written here where each is doubled, and that look takes long.</summary>
    private const int LongestBatchCommand = 16 * 1024;

    /// <summary>In the place of what Windows fills in: a path, "%I" and some variables have a colon, and a name may have a percent sign.</summary>
    private const string Filled = "\uFFFF";

    /// <summary>What means something to cmd outside of quotation marks.</summary>
    private static readonly SearchValues<char> Signs = SearchValues.Create("&|<>()@^");

    /// <summary>What ends the name of a command.</summary>
    private static readonly SearchValues<char> Spaces = SearchValues.Create(" \t,;=");

    /// <summary>What stands directly behind a mark that ends something. Behind one that begins something is that itself.</summary>
    private static readonly SearchValues<char> BehindMark = SearchValues.Create(" \t,;=&|<>)");

    public static bool IsBatch(string program) => !CommandLine.IsLink(program) && Path.GetExtension(program).ToUpperInvariant() is ".BAT" or ".CMD";

    public static bool IsItself(string program) => !CommandLine.IsLink(program) && Path.GetFileName(CommandTokens.Expand(program)).ToUpperInvariant() is "CMD.EXE" or "CMD";

    public static bool Reads(string program) => IsBatch(program) || IsItself(program);

    /// <summary>True when a part of what was clicked is in the arguments.</summary>
    public static bool HasNames(string arguments) => CommandTokens.Of(arguments).Exists(token => token.NeedsQuotes);

    /// <summary>For arguments of cmd with marks around every name. Those around all of it are for a name with <c>%CMDCMDLINE%</c> in it: what cmd puts there
    /// is this line once more, and with one mark less before it the rest of the name would stand outside.</summary>
    public static string Wrapped(string arguments)
    {
        if (Run().Match(arguments) is not { Success: true } run)
            return arguments;

        var switches = run.Groups["switches"].Value;
        return $"{switches}{(HasStrip(switches) ? "" : "/s ")}/{run.Groups["run"].Value} \"{run.Groups["line"].Value}\"";
    }

    /// <summary>The opposite, also for marks that somebody else has put there. Without a name in them the arguments stay as they are.</summary>
    public static string Unwrapped(string arguments) => HasNames(arguments) ? AsPromptReads(arguments) : arguments;

    /// <summary>The arguments without what cmd takes away before it reads the line.</summary>
    public static string AsPromptReads(string arguments)
    {
        if (Run().Match(arguments) is not { Success: true } run || run.Groups["line"].Value.TrimEnd() is not ['"', ..] line)
            return arguments;

        var (switches, end) = (run.Groups["switches"].Value, line.LastIndexOf('"'));
        return end > 0 && IsWhole(line[1..end], HasStrip(switches)) ? $"{Strip().Replace(switches, "")}/{run.Groups["run"].Value} {line[1..end]}{line[(end + 1)..]}" : arguments;
    }

    /// <summary>The switches of cmd, and the line it is to run. There are no switches when it runs nothing.</summary>
    public static (string Switches, string Line) Parted(string arguments) =>
        Run().Match(arguments) is { Success: true } run ? (arguments[..run.Groups["line"].Index], run.Groups["line"].Value) : ("", arguments);

    /// <param name="command">The batch file between quotation marks, and its arguments.</param>
    public static string BatchCommand(string command) => $"{BatchStart}{command}\"";

    /// <returns>Null when it is no such command. A line of the same form may start something else as well, or run more behind it: nobody is to take that for the
    /// file alone.</returns>
    public static string? WithoutBatchCommand(string command)
    {
        if (!command.StartsWith($"{BatchStart}\"", StringComparison.OrdinalIgnoreCase) || command.Length <= BatchStart.Length + 1 || command.Length > LongestBatchCommand || !command.EndsWith('"'))
            return null;

        var line = command[BatchStart.Length..^1];
        // What stands directly behind the mark cmd joins to the path, and that leads to another file then.
        return line.IndexOf('"', 1) is > 1 and var end && line[(end + 1)..] is "" or [' ', ..] && IsBatch(line[1..end]) && !RunsMore(line) ? line : null;
    }

    /// <summary>True when there is something in the line that ends a command, or sends what it writes elsewhere, or when cmd may fill it in: of its own line it can take a sign
    /// from anywhere.</summary>
    private static bool RunsMore(string line)
    {
        var isQuoted = false;
        foreach (var letter in line)
        {
            isQuoted ^= letter is '"';
            if (letter is '\r' or '\n' || (!isQuoted && letter is '&' or '|' or '<' or '>'))
                return true;
        }

        // Windows drops a percent sign that means nothing to it, and what stands around it may be a variable then. This app doubles each of them, keeps a variable between
        // doubled ones from being filled in, and puts marks around every name.
        var tokens = CommandTokens.Of(line, isForPrompt: true);
        return isQuoted
            || tokens.Exists(token => token is { NeedsQuotes: true, IsQuoted: false } || (token.Kind is not (CommandTokenKind.Text or CommandTokenKind.Percent or CommandTokenKind.Placeholder) && !token.IsKnownVariable))
            || CommandLine.Joined(tokens, (token, _) => token.Text) != line
            // Behind a caret a mark is a letter like any other, and the rest cannot be told by counting them.
            || new[] { "", Filled }.Select(filled => $"{FilledIn(tokens, filled)}\"").Any(text => text.Contains("^\"", StringComparison.Ordinal) || TakenApart().IsMatch(text));
    }

    /// <summary>The line as cmd gets it.</summary>
    /// <param name="filled">What Windows puts in for the rest. For arguments a menu does not have it puts in nothing.</param>
    private static string FilledIn(List<CommandToken> tokens, string filled) => string.Concat(tokens.Select(token =>
        token.Kind is CommandTokenKind.Text ? token.Text : token.Kind is CommandTokenKind.Percent ? "%" : token.Text[1] is '*' or (>= '2' and <= '9') ? "" : filled));

    /// <summary>The same as a program and its arguments, for whoever fills in the names itself.</summary>
    public static (string Program, string Arguments) BatchLaunch(string file, string arguments) =>
        (CommandTokens.Expand(Program), $"{BatchSwitches} \"\"{Escaped(file)}\"{(arguments.Length > 0 ? " " : "")}{arguments}\"");

    public static string Escaped(string name) => name.Replace("%", PercentSign, StringComparison.Ordinal);

    /// <summary>True for a line that is what cmd is to run, and false for one that only begins with something between marks.</summary>
    /// <param name="line">What stands between the first mark and the last: both of these cmd takes away.</param>
    /// <param name="isStripped">True when it does so in any case.</param>
    private static bool IsWhole(string line, bool isStripped) => line.IndexOf('"', StringComparison.Ordinal) switch
    {
        // Around one path to a program cmd lets them stand.
        < 0 => isStripped || !IsProgram(line),
        0 => !IsOdd(line),
        // It would take them away from "C:\my tool.exe" "%V" as well, and then find no "C:\my". In "C:\tool -i "%V"" there is no mark that ends a program.
        var first => !IsOdd(line) && (line[first - 1] is ' ' || !BehindMark.Contains(line[first + 1]) || !IsProgram(line[..first])),
    };

    /// <summary>True for one path, which may have spaces in it. Behind a program or a name a space is the end of that, and arguments follow.</summary>
    private static bool IsProgram(string text)
    {
        var tokens = CommandTokens.Of(text);
        var name = tokens.FindIndex(token => token.NeedsQuotes) is >= 0 and var index ? index : tokens.Count;
        var before = string.Concat(tokens.Take(name).Select(token => token.Text));
        var behind = string.Concat(tokens.Skip(name).Where(token => !token.NeedsQuotes).Select(token => token.Text));
        var isQualified = Path.IsPathFullyQualified(CommandTokens.Expand(before));
        if (ProgramAndMore().IsMatch(before) || before.LastIndexOf(':') > 1
            || (!isQualified && before.AsSpan().ContainsAny(Signs))
            || ((behind.AsSpan().ContainsAny(Signs) || behind.AsSpan().ContainsAny(Spaces)) && !ProgramInFolder().IsMatch(behind)))
        {
            return false;
        }

        var space = before.LastIndexOf(' ');
        var isPath = isQualified || space < 0;
        return name == tokens.Count ? EndOfProgram().IsMatch(before) || (isPath && !before.Contains('&', StringComparison.Ordinal))
            // Behind the last space there has to be a folder, or the name is an argument.
            : isPath && (before.Length == 0 || before.IndexOf('\\', Math.Max(space, 0)) >= 0);
    }

    /// <summary>False when a quotation mark is opened and never closed.</summary>
    public static bool IsClosed(string text) => !IsOdd(text);

    /// <summary>For cmd a backslash before a mark means nothing.</summary>
    private static bool IsOdd(string text) => text.Count(letter => letter is '"') % 2 == 1;

    private static bool HasStrip(string switches) => Strip().IsMatch(switches);

    [GeneratedRegex(@"^\s*(?<switches>(/[abdefqstuvxy](:\w+)?\s*)*)/(?<run>[ckr])\s*(?<line>\S.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture | RegexOptions.Singleline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Run();

    [GeneratedRegex(@"/s\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Strip();

    /// <summary>A part of what a variable holds, or a variable with something else in the place of a part. Where there is no "=" and no "~", or no variable of the name, cmd leaves the
    /// text as it is.</summary>
    [GeneratedRegex("""[%\uFFFF]([^%\uFFFF\s:"\\]*(:[^=~\uFFFF]*[=~\uFFFF]|\uFFFF)[^%\uFFFF]*|CMDCMDLINE)[%\uFFFF]""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TakenApart();

    [GeneratedRegex(@"\.(exe|com|bat|cmd)\s|[|<>]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ProgramAndMore();

    /// <summary>The rest of a path that begins with a folder that was clicked.</summary>
    [GeneratedRegex(@"^\\((?!\.(exe|com|bat|cmd)\s)[^|<>&])*\.(exe|com|bat|cmd)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ProgramInFolder();

    [GeneratedRegex(@"\.(exe|com|bat|cmd)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex EndOfProgram();
}
