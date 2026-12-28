using System.Text.RegularExpressions;

namespace WinContextMenuEditor.Application.Commands;

internal enum CommandTokenKind
{
    Text,

    /// <summary>A pair, which Windows turns into one percent sign.</summary>
    Percent,

    /// <summary>A percent sign that means nothing to Windows, which would drop it.</summary>
    LonePercent,

    /// <summary>An environment variable.</summary>
    Variable,

    /// <summary>What Windows fills in when the command is chosen, such as <c>%V</c>.</summary>
    Placeholder,

    /// <summary>A part of the name of what was clicked, such as <c>%BaseName%</c>. Windows knows none of them.</summary>
    Name,
}

/// <param name="IsQuoted">True between quotation marks; for a text, at its end.</param>
/// <param name="IsQuotedAtStart">The same at its start.</param>
internal readonly record struct CommandToken(CommandTokenKind Kind, string Text, bool IsQuoted, bool IsQuotedAtStart)
{
    /// <summary>True for a path that cmd takes itself, without the rules programs have for a backslash before a quotation mark.</summary>
    public bool IsReadByPrompt { get; init; }

    /// <summary>True for what may have a space in it.</summary>
    public bool NeedsQuotes => IsPath || Kind is CommandTokenKind.Name;

    /// <summary>True for a path: of what was clicked, or of the folder it is in.</summary>
    public bool IsPath => Kind is CommandTokenKind.Placeholder && (IsClickedPath || IsFolderPath);

    public bool IsClickedPath => Kind is CommandTokenKind.Placeholder && "01LVD".Contains(char.ToUpperInvariant(Text[1]), StringComparison.Ordinal);

    public bool IsFolderPath => Kind is CommandTokenKind.Placeholder && Text[1] is 'W' or 'w';

    /// <summary>False also for what only looks like a variable, such as <c>%D0%</c> in a link.</summary>
    public bool IsKnownVariable => Kind is CommandTokenKind.Variable && CommandTokens.IsKnownVariable(Text[1..^1]);
}

/// <summary>Reads a command line the way the shell of Windows does before it starts the command. None of it is documented in full;
/// each kind was seen to work so on Windows 11, build 26100.</summary>
internal static partial class CommandTokens
{
    /// <summary>The name of a file or a folder, with its extension; the letter of a drive.</summary>
    public const string FileName = "%FileName%";

    /// <summary>The same without the extension. A folder has none, whatever it is called.</summary>
    public const string BaseName = "%BaseName%";

    /// <summary>With its dot; empty for a folder.</summary>
    public const string Extension = "%Extension%";

    private const string PlaceholderNames = "0123456789*LVDWISHU";

    /// <param name="isForPrompt">True for a line that cmd reads: there a backslash before a mark means nothing.</param>
    public static List<CommandToken> Of(string text, bool isForPrompt = false)
    {
        List<CommandToken> tokens = [];
        var (isQuoted, wasQuoted, isInLink) = (false, false, false);
        var start = 0;
        for (var index = 0; index < text.Length;)
        {
            isInLink = text[index] is not (' ' or '\t' or '"') && (isInLink || text.AsSpan(..(index + 1)).EndsWith("://", StringComparison.Ordinal));
            if (IsQuotationMark(text, index, isForPrompt))
            {
                isQuoted = !isQuoted;
            }
            else if (text[index] is '%')
            {
                var (kind, length) = KindAt(text, index, isInLink);
                AddText(index);
                tokens.Add(new CommandToken(kind, text.Substring(index, length), isQuoted, isQuoted));
                wasQuoted = isQuoted;
                start = index += length;
                continue;
            }

            index++;
        }

        AddText(text.Length);
        return tokens;

        void AddText(int end)
        {
            if (end > start)
                tokens.Add(new CommandToken(CommandTokenKind.Text, text[start..end], isQuoted, wasQuoted));
        }
    }

    /// <summary>False when a quotation mark is opened and never closed.</summary>
    public static bool IsClosed(string text) => text.Where((_, index) => IsQuotationMark(text, index)).Count() % 2 == 0;

    /// <summary>False for a mark that is a part of the argument it stands in.</summary>
    public static bool IsQuotationMark(string text, int index, bool isForPrompt = false) => text[index] is '"' && (isForPrompt || !IsEscaped(text, index));

    /// <summary>Fills in the environment variables. One nobody knows stays as it is written, as Windows has it.</summary>
    public static string Expand(string text) => Variable().Replace(text, name => Environment.GetEnvironmentVariable(name.Value.Trim('%')) ?? name.Value);

    public static bool HasVariable(string text) => Of(text).Exists(token => token.Kind is CommandTokenKind.Variable);

    public static bool HasName(string text) => Of(text).Exists(token => token.Kind is CommandTokenKind.Name);

    public static bool IsKnownVariable(string name) => Environment.GetEnvironmentVariable(name) is not null;

    private static bool IsName(string text) => new[] { FileName, BaseName, Extension }.Contains(text, StringComparer.OrdinalIgnoreCase);

    private static (CommandTokenKind Kind, int Length) KindAt(string text, int index, bool isInLink)
    {
        var name = VariableAt(text, index);
        if (name is not null && (IsName(name) || IsKnownVariable(name[1..^1])))
            return (IsName(name) ? CommandTokenKind.Name : CommandTokenKind.Variable, name.Length);

        // A percent sign that spells a letter in an address, such as "%20" in "https://…".
        if (isInLink && text.Length > index + 2 && IsLetterOfLink(text.AsSpan(index + 1, 2)))
            return (CommandTokenKind.LonePercent, 1);

        // A letter of a link that is written without its address looks like a variable of two signs.
        if (name is not null && (IsLetterOfLink(name.AsSpan(1..^1)) || !Opens(text, index + name.Length - 1)))
            return (CommandTokenKind.Variable, name.Length);

        return index + 1 == text.Length ? (CommandTokenKind.LonePercent, 1)
            : text[index + 1] is '%' ? (CommandTokenKind.Percent, 2)
            : IsPlaceholder(text[index + 1]) ? (CommandTokenKind.Placeholder, 2)
            : (CommandTokenKind.LonePercent, 1);
    }

    /// <summary>True for a percent sign that means something with what is behind it. In <c>%V_%USERNAME%</c> the second one is of the user's
    /// name, and closes nothing: Windows knows no variable "V_", and leaves the sign for what comes after it.</summary>
    private static bool Opens(string text, int index) =>
        index + 1 < text.Length && (text[index + 1] is '%' || IsPlaceholder(text[index + 1]) || VariableAt(text, index) is not null);

    private static bool IsLetterOfLink(ReadOnlySpan<char> signs) => signs.Length == 2 && char.IsAsciiHexDigit(signs[0]) && char.IsAsciiHexDigit(signs[1]);

    private static bool IsPlaceholder(char letter) => PlaceholderNames.Contains(char.ToUpperInvariant(letter), StringComparison.Ordinal);

    private static string? VariableAt(string text, int index) => VariableHere().Match(text, index) is { Success: true } variable ? variable.Value : null;

    /// <summary>A program takes a quotation mark after an odd number of backslashes for a part of its argument.</summary>
    private static bool IsEscaped(string text, int index)
    {
        var backslashes = 0;
        while (index > backslashes && text[index - backslashes - 1] is '\\')
            backslashes++;

        return backslashes % 2 == 1;
    }

    // One letter alone is a placeholder: in %V%1 no variable is meant.
    [GeneratedRegex(@"%[A-Za-z_][A-Za-z0-9_()]+%", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Variable();

    [GeneratedRegex(@"\G%[A-Za-z_][A-Za-z0-9_()]+%", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex VariableHere();
}
