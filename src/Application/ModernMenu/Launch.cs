using System.Text;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.ModernMenu;

/// <summary>A program to start, with everything filled in.</summary>
/// <param name="Folder">Where it starts; null to leave that to Windows.</param>
public sealed record Launch(string Program, string Arguments, string? Folder, CommandWindow Window, bool AsAdministrator)
{
    /// <summary>True when cmd reads the arguments, and they may have names of files in them.</summary>
    private bool IsForPrompt { get; init; }

    /// <summary>Windows takes no more than 32767 characters, with the program and its quotation marks.</summary>
    private const int LongestArguments = 32000;

    /// <summary>What Windows is given to start it. Until then the arguments are those the program gets, but for the percent signs of names.</summary>
    public Launch AsStarted
    {
        get
        {
            if (!IsForPrompt)
                return this;
            if (!CommandPrompt.IsBatch(Program))
                return this with { Arguments = CommandPrompt.Wrapped(Arguments) };

            var (program, arguments) = CommandPrompt.BatchLaunch(Program, Arguments);
            return this with { Program = program, Arguments = arguments };
        }
    }

    /// <summary>What a command starts for what was clicked: a program for each item, or one for all.</summary>
    public static IEnumerable<Launch> Of(CommandSettings settings, Selection selection)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(selection);

        if (settings.SelectionLimit is not SelectionLimit.Together)
            return selection.Items.Select(item => Of(settings, [item], settings.Line.Arguments));

        return Together(settings, selection);
    }

    /// <summary>More paths than fit into one command line are given to as many programs as it takes.</summary>
    private static IEnumerable<Launch> Together(CommandSettings settings, Selection selection)
    {
        var rest = selection.Items.ToList();
        var arguments = rest.Count > 1 && settings.Modern.ArgumentsForSeveral.Trim() is { Length: > 0 } ofSeveral ? ofSeveral : settings.Line.Arguments;
        while (rest.Count > 0)
        {
            var count = rest.Count;
            var launch = Of(settings, rest, arguments);
            var longest = launch.IsForPrompt ? CommandPrompt.LongestArguments : LongestArguments;
            while (launch.AsStarted.Arguments.Length is var length && length > longest && count > 1)
            {
                count = Math.Clamp((int)((long)count * longest / length), 1, count - 1);
                launch = Of(settings, rest[..count], arguments);
            }

            yield return launch;
            rest.RemoveRange(0, count);
        }
    }

    private static Launch Of(CommandSettings settings, List<SelectedItem> items, string arguments)
    {
        var program = CommandLine.IsLink(settings.Line.Program) ? settings.Line.Program : CommandTokens.Expand(settings.Line.Program);
        var isForPrompt = CommandPrompt.IsBatch(program) || (CommandPrompt.IsItself(program) && CommandPrompt.HasNames(arguments));
        return new Launch(
            program,
            ArgumentsFor(isForPrompt ? PromptLine.Read(program, arguments.Trim()).Tokens : CommandTokens.Of(arguments.Trim()), items, settings.Modern.Separator, isForPrompt),
            settings.Modern.WorkingFolder.Trim() is { Length: > 0 } folder ? Filled(CommandTokens.Of(folder.Trim('"')), items[..1], separator: "", isForPrompt: false)
                : settings.KeepsWorkingFolder ? null
                : FolderOf(items[0]),
            settings.Line.Window,
            settings.Line.AsAdministrator)
        {
            IsForPrompt = isForPrompt,
        };
    }

    /// <summary>An argument that has a path of what was clicked in it comes once for each item, unless the paths are to be put together. The
    /// others are filled in for the first.</summary>
    private static string ArgumentsFor(List<CommandToken> arguments, List<SelectedItem> items, string separator, bool isForPrompt)
    {
        var text = new StringBuilder();
        foreach (var (isBehindSpace, word) in WordsOf(arguments, isForPrompt))
        {
            var isForEach = separator.Length == 0 && word.Exists(token => token.IsClickedPath);
            text.Append(isBehindSpace && text.Length > 0 ? " " : "")
                .AppendJoin(' ', (isForEach ? items.Select(item => new List<SelectedItem> { item }) : [items]).Select(group => Filled(word, group, separator, isForPrompt)));
        }

        return text.ToString();
    }

    /// <summary>Splits the arguments at the spaces a program would split them at. A sign of cmd is a word of its own: were it repeated with a path, the next path would
    /// stand where cmd takes it for a command.</summary>
    private static List<(bool IsBehindSpace, List<CommandToken> Tokens)> WordsOf(List<CommandToken> tokens, bool isForPrompt)
    {
        List<(bool IsBehindSpace, List<CommandToken> Tokens)> words = [(false, [])];
        foreach (var token in tokens)
        {
            if (token.Kind is not CommandTokenKind.Text)
            {
                words[^1].Tokens.Add(token);
                continue;
            }

            // The marks within the text decide whether a space in it is quoted.
            var (start, isQuoted) = (0, token.IsQuotedAtStart);
            for (var index = 0; index < token.Text.Length; index++)
            {
                if (CommandTokens.IsQuotationMark(token.Text, index, isForPrompt))
                {
                    isQuoted = !isQuoted;
                }
                else if (!isQuoted && token.Text[index] is ' ' or '\t')
                {
                    AddText(token, start, index);
                    words.Add((true, []));
                    start = index + 1;
                }
                else if (!isQuoted && isForPrompt && token.Text[index] is '&' or '|' or '<' or '>' or '(' or ')')
                {
                    AddText(token, start, index);
                    words.Add((words[^1].IsBehindSpace && words[^1].Tokens.Count == 0, []));
                    AddText(token, index, index + 1);
                    words.Add((false, []));
                    start = index + 1;
                }
            }

            AddText(token, start, token.Text.Length);
        }

        return words.FindAll(word => word.Tokens.Count > 0);

        void AddText(CommandToken token, int start, int end)
        {
            if (end > start)
                words[^1].Tokens.Add(token with { Text = token.Text[start..end] });
        }
    }

    private static string Filled(List<CommandToken> tokens, List<SelectedItem> items, string separator, bool isForPrompt)
    {
        var item = items[0];
        var text = new StringBuilder();
        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];
            var value = token.Kind switch
            {
                CommandTokenKind.Text => token.Text,
                CommandTokenKind.Percent or CommandTokenKind.LonePercent => "%",
                CommandTokenKind.Variable => CommandTokens.Expand(token.Text),
                CommandTokenKind.Name => NameFor(PartOf(item, token.Text)),
                _ when token.IsClickedPath => Joined([.. items.Select(clicked => NameFor(clicked.Path))], separator),
                _ when token.IsFolderPath => NameFor(FolderOf(item)),
                _ => "",
            };
            text.Append(value);

            if (token.Kind is not CommandTokenKind.Text && !token.IsReadByPrompt && index + 1 < tokens.Count && tokens[index + 1].Text is ['"', ..])
                text.Remove(text.Length - value.Length, value.Length).Append(BeforeMark(value));
        }

        return text.ToString();

        string NameFor(string name) => isForPrompt ? CommandPrompt.Escaped(name) : name;
    }

    private static string Joined(List<string> paths, string separator) =>
        string.Join(separator, paths.Select((path, index) => separator is ['"', ..] && index < paths.Count - 1 ? BeforeMark(path) : path));

    /// <summary>Before a quotation mark a backslash means that the mark is a part of the argument. Doubled, it is itself.</summary>
    private static string BeforeMark(string text) => text + new string('\\', text.Length - text.TrimEnd('\\').Length);

    private static string PartOf(SelectedItem item, string part)
    {
        // Of the root of a share .NET gives no name, and PowerShell in the classic menu does.
        var path = item.Path.TrimEnd('\\');
        var name = path is [_, ':'] ? path[..1] : path[(path.LastIndexOf('\\') + 1)..];
        var extension = item.Place == MenuPlace.AllFiles ? Path.GetExtension(name) : "";
        return part.ToUpperInvariant() switch
        {
            "%EXTENSION%" => extension,
            "%BASENAME%" => name[..^extension.Length],
            _ => name,
        };
    }

    /// <summary>What <c>%W</c> stands for in the classic menu: the folder that was open when the item was clicked.</summary>
    private static string FolderOf(SelectedItem item) =>
        item.Place.IsBackground ? item.Path : Path.GetDirectoryName(item.Path) ?? item.Path;
}
