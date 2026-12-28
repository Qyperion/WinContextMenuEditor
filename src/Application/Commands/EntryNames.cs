using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace WinContextMenuEditor.Application.Commands;

/// <summary>Names the keys of a submenu. Windows shows the entries in the order of these names and knows no other, so an entry is
/// moved by giving its key another name.</summary>
internal static partial class EntryNames
{
    private const int LongestName = 40;
    private const int Step = 10;
    private const int LargestNumber = 999;

    // Comes after every letter of the Latin alphabet.
    private const string AfterLetters = "~";

    /// <summary>The order Windows lists keys in.</summary>
    public static StringComparer Order => StringComparer.OrdinalIgnoreCase;

    /// <summary>A name in the letters every program can read back, since Windows still takes the names of commands as ANSI text.</summary>
    public static string From(string text, string fallback)
    {
        var name = new StringBuilder();
        foreach (var letter in text)
        {
            if (char.IsAsciiLetterOrDigit(letter))
                name.Append(letter);
            else if (name.Length > 0 && name[^1] is not '-')
                name.Append('-');
        }

        var made = name.ToString(0, Math.Min(name.Length, LongestName)).Trim('-');
        return made.Length > 0 ? made : fallback;
    }

    /// <summary>Windows runs a command with this name as an administrator, or asks for another user. It must keep the name, and the
    /// others are named around it.</summary>
    public static bool IsFixed(string name) => Order.Equals(name, "runas") || Order.Equals(name, "runasuser");

    public static IReadOnlyList<string> Numbered(IReadOnlyList<string> names) => Renumbered(names, taken: []);

    /// <summary>Finds names that put the keys into the wanted order, and changes no more of them than it takes.</summary>
    /// <param name="wanted">The names in the wanted order; that of a new entry has no number yet.</param>
    /// <param name="moved">The only one that may be out of place.</param>
    public static IReadOnlyList<string> Arrange(IReadOnlyList<string> wanted, int moved)
    {
        if (IsFixed(wanted[moved]) || Between(wanted.ElementAtOrDefault(moved - 1), wanted.ElementAtOrDefault(moved + 1)) is not { } number)
            return Renumbered(wanted, wanted);

        return [.. wanted.Select((name, index) => index == moved ? WithNumber(name, number) : name)];
    }

    /// <summary>False when two names are fixed, which leaves no way to change places.</summary>
    public static bool CanArrange(IEnumerable<string> names) => names.Count(IsFixed) < 2;

    private static int? Between(string? previous, string? next)
    {
        var (low, high) = (previous is null ? 0 : NumberOf(previous), next is null ? null : NumberOf(next));
        if (low is null || (next is not null && high is null))
            return null;

        var number = next is null ? low.Value + Step : (low.Value + high!.Value) / 2;
        return number > low && (next is null || number < high) && number <= LargestNumber ? number : null;
    }

    /// <param name="taken">No key may get the name of another that is still to be renamed.</param>
    private static List<string> Renumbered(IReadOnlyList<string> names, IReadOnlyList<string> taken)
    {
        for (var first = Step; ; first++)
        {
            var isAfterFixed = false;
            List<string> numbered = [];
            foreach (var name in names)
            {
                isAfterFixed |= IsFixed(name);
                numbered.Add(IsFixed(name) ? name : (isAfterFixed ? AfterLetters : "") + WithNumber(name, first + (numbered.Count * Step)));
            }

            if (!numbered.Where((name, index) => !Order.Equals(name, names[index]) && taken.Contains(name, Order)).Any())
                return numbered;
        }
    }

    private static string WithNumber(string name, int number) =>
        string.Create(CultureInfo.InvariantCulture, $"{number:000}.{Number().Replace(name, "")}");

    private static int? NumberOf(string name) =>
        Number().Match(name) is { Success: true } match && !name.StartsWith(AfterLetters, StringComparison.Ordinal)
            ? int.Parse(match.Groups["number"].ValueSpan, CultureInfo.InvariantCulture)
            : null;

    [GeneratedRegex(@"^~?(?<number>[0-9]{3})\.", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Number();
}
