using System.Globalization;

namespace WinContextMenuEditor.Application.Browsing;

/// <summary>A text of somebody else as it can be read: nothing in it is out of sight, turned around, or left out without a sign.</summary>
public static class ReadableText
{
    /// <param name="longest">How many letters stay of a longer text, most of them from its start.</param>
    public static string Of(string text, int longest)
    {
        var plain = Plain(text);
        return Cut(plain, longest * 2 / 3, longest);
    }

    /// <param name="longest">What is cut to it still names the whole program, however long that is.</param>
    public static string OfCommand(string line, int longest)
    {
        var plain = Plain(line);
        return Cut(plain, Math.Max(longest * 2 / 3, plain is ['"', ..] ? plain.IndexOf('"', 1) + 1 : 0), longest);
    }

    private static string Plain(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var letters = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Select(letter => char.GetUnicodeCategory(letter) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.PrivateUse ? '\uFFFD' : letter);
        return string.Concat(letters);
    }

    private static string Cut(string plain, int start, int longest)
    {
        var end = plain.Length - (longest / 3);
        return plain.Length > longest && start < end ? $"{plain[..start]} … {plain[end..]}" : plain;
    }
}
