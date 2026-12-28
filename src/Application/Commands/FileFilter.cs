using System.Text.RegularExpressions;

using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Commands;

public enum FileFilterKind
{
    All,
    Extensions,

    /// <summary>A regular expression for the name. The classic menu knows none.</summary>
    NamePattern,
}

/// <summary>Which files a command is shown for.</summary>
/// <param name="Text">The extensions or the expression, as the user wrote them.</param>
public sealed partial record FileFilter(FileFilterKind Kind, string Text)
{
    /// <summary>A menu that is being opened waits for no more than this.</summary>
    private static readonly TimeSpan LongestMatch = TimeSpan.FromMilliseconds(20);

    public static readonly FileFilter None = new(FileFilterKind.All, "");

    /// <summary>Each with its dot, and once: users write "*.jpg", ".jpg" and "jpg".</summary>
    public IReadOnlyList<string> Extensions { get; } = Kind is FileFilterKind.Extensions
        ? [.. Text.Split([' ', ',', ';', '|', '\t'], StringSplitOptions.RemoveEmptyEntries).Select(part => $".{part.TrimStart('*').TrimStart('.')}").Distinct(StringComparer.OrdinalIgnoreCase)]
        : [];

    /// <summary>The list of the extensions follows from the text, and as an object of its own would be equal to no other.</summary>
    public bool Equals(FileFilter? other) => other is not null && (Kind, Text) == (other.Kind, other.Text);

    public override int GetHashCode() => HashCode.Combine(Kind, Text);

    /// <summary>The condition for the classic menu, in the language Windows has for it; null when there is none, or none it could
    /// keep to.</summary>
    internal string? Condition => Extensions.Count == 0 ? null : string.Join(" OR ", Extensions.Select(extension => $"System.FileExtension:=\"{extension}\""));

    public static bool IsExtension(string extension) => Extension().IsMatch(extension);

    /// <returns>False when Windows could make nothing of the expression.</returns>
    public static bool IsPattern(string pattern) => Expression(pattern) is not null;

    /// <summary>The filter behind a condition this app wrote.</summary>
    /// <returns>Null when somebody else wrote it.</returns>
    internal static FileFilter? OfCondition(string? condition)
    {
        if (string.IsNullOrEmpty(condition))
            return null;

        var found = new FileFilter(FileFilterKind.Extensions, string.Join(' ', ConditionPart().Matches(condition).Select(part => part.Groups["extension"].Value)));
        return found.Condition == condition ? found with { Text = found.Stored } : null;
    }

    /// <summary>The filter that a condition of any app comes to. Windows reads more than one spelling of it, but no "or" in small letters.</summary>
    /// <returns>Null when the condition is about anything but the extension.</returns>
    internal static FileFilter? Understood(string condition)
    {
        var parts = condition.Split(" OR ").Select(part => OneExtension().Match(part)).ToList();
        return parts.TrueForAll(part => part.Success)
            ? new FileFilter(FileFilterKind.Extensions, string.Join(", ", parts.Select(part => part.Groups["extension"].Value).Distinct(StringComparer.OrdinalIgnoreCase)))
            : null;
    }

    /// <summary>What a command in these places is shown for when its files may have no other extensions: their types take the place of all files. No folder has an extension.</summary>
    /// <param name="extensions">None when there is no such limit.</param>
    public static IReadOnlyList<MenuPlace> Narrowed(IReadOnlyList<MenuPlace> places, IReadOnlyList<string> extensions) => extensions.Count == 0 ? places
        : [.. places.SelectMany(place => place == MenuPlace.AllFiles || place == MenuPlace.AllObjects ? extensions.Select(extension => new FileType(extension).OwnPlace) : [place]).Distinct()];

    /// <summary>The extensions as they are written down.</summary>
    internal string Stored => string.Join(", ", Extensions);

    /// <summary>Makes the test for the names of files. An expression that takes too long matches nothing.</summary>
    public Func<string, bool> ToTest()
    {
        switch (Kind)
        {
            case FileFilterKind.Extensions:
                return name => Extensions.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase);
            case FileFilterKind.NamePattern:
                var expression = Expression(Text);
                return name => Matches(expression, name);
            default:
                return _ => true;
        }

        static bool Matches(Regex? expression, string name)
        {
            try
            {
                return expression?.IsMatch(name) is true;
            }
            catch (RegexMatchTimeoutException)
            {
                return false;
            }
        }
    }

    private static Regex? Expression(string pattern)
    {
        try
        {
            return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, LongestMatch);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    [GeneratedRegex(@"^\.[^\s.""*?<>|/\\:]+$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Extension();

    [GeneratedRegex(@"System\.FileExtension:=""(?<extension>[^""]+)""", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ConditionPart();

    [GeneratedRegex(
        @"^\s*(?<open>\()?(System\.(FileExtension|ItemType):=(?<mark>""?)|System\.FileName:~?(?<mark>""?)\*)(?<extension>\.[^\s.""*?<>|/\\:()]+)\k<mark>(?(open)\))\s*$",
        RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex OneExtension();
}
