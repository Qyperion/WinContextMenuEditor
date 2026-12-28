using System.Globalization;

namespace WinContextMenuEditor.Application.Browsing;

/// <summary>A word somebody looks for. Hardly anybody types a name with all of its signs and spaces, so it is looked for without them as well: "7zip" is in "7-Zip"
/// and "sendto" in "Send to". A word that starts or ends with a sign is meant as it is: "c++" is not every word with a C.</summary>
internal sealed class SearchWord(string typed)
{
    /// <summary>Null when there is nothing to leave out of it that could be left out.</summary>
    private readonly string? _letters = typed is [var first, .., var last] && IsLetter(first) && IsLetter(last) ? string.Concat(typed.Where(IsLetter)) : null;

    public bool IsIn(string text) => text.Contains(typed, StringComparison.OrdinalIgnoreCase) || (_letters is not null && Enumerable.Range(0, text.Length).Any(at => StartsWord(text, at) && HasLettersAt(text, at)));

    public override string ToString() => typed;

    /// <summary>Nobody starts to type in the middle of a word, and without the spaces that would find a lot that nobody means.</summary>
    private static bool StartsWord(string text, int at) => IsLetter(text[at]) && (at == 0 || !IsLetter(text[at - 1]) || (char.IsUpper(text[at]) && !char.IsUpper(text[at - 1])));

    private bool HasLettersAt(string text, int at)
    {
        var found = 0;
        for (; at < text.Length && found < _letters!.Length; at++)
        {
            if (!IsLetter(text[at]))
                continue;
            if (char.ToUpperInvariant(text[at]) != char.ToUpperInvariant(_letters[found]))
                return false;
            found++;
        }

        return found == _letters!.Length;
    }

    /// <summary>False for an apostrophe too, whichever of them it is.</summary>
    private static bool IsLetter(char sign) => char.IsLetterOrDigit(sign) && char.GetUnicodeCategory(sign) is not UnicodeCategory.ModifierLetter;
}
