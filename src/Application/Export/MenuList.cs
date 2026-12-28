using System.Globalization;
using System.Net;
using System.Text;

using WinContextMenuEditor.Application.FileMenus;

namespace WinContextMenuEditor.Application.Export;

/// <summary>A list of items for somebody to read or to compare: a table, every text of it in the words of the user.</summary>
/// <param name="Note">When and where it was made.</param>
public sealed record MenuList(string Title, string Note, IReadOnlyList<string> Columns, IReadOnlyList<MenuListPart> Parts)
{
    // A cell of Excel holds a little more than this, and what is beyond it becomes a cell of its own, a formula too. Where another separator is
    // usual than here, a whole line is one cell.
    private const int LongestLine = 32_000;

    private const string Separators = ",;\t\r\n";
    private const string StartsOfFormulas = "=+-@＝＋－＠";

    private const string Style = """
        :root { color-scheme: light dark; }
        body { margin: 2em; background: Canvas; color: CanvasText; font: 14px/1.4 "Segoe UI Variable Text", "Segoe UI", sans-serif; }
        h1 { margin: 0; font-size: 1.7em; font-weight: 600; }
        table { margin-top: 1.5em; border-collapse: collapse; }
        th, td { min-width: 6em; max-width: 26em; padding: .4em .7em; border: 1px solid color-mix(in srgb, CanvasText 20%, Canvas); text-align: left; vertical-align: top; white-space: pre-line; overflow-wrap: anywhere; }
        thead th { position: sticky; top: 0; background: color-mix(in srgb, CanvasText 10%, Canvas); }
        th[colspan] { max-width: none; background: color-mix(in srgb, CanvasText 5%, Canvas); }
        """;

    /// <summary>What to call its file, without the extension. A title may hold a whole command that was searched for, and Windows opens no dialog
    /// for a name that long.</summary>
    public static string FileNameFor(string title, DateTime day)
    {
        ArgumentNullException.ThrowIfNull(title);

        return $"{SendToPlanner.FileNameFor(title)} {day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
    }

    /// <summary>The table for Excel. The names in it come from other programs, so none of them may become a formula there.</summary>
    /// <param name="separator">What the Windows of the user puts between the items of a list: Excel looks for that, and for nothing else.</param>
    public string ToCsv(string separator)
    {
        ArgumentNullException.ThrowIfNull(separator);

        // More than one letter, or one that is in every text, separates nothing.
        var between = separator is [var letter] && letter is not '"' && !char.IsLetterOrDigit(letter) && !char.IsControl(letter) ? separator : ",";
        var text = new StringBuilder();
        foreach (var row in Parts.SelectMany(part => part.Rows).Prepend(Columns))
            text.AppendJoin(between, Shortened([.. row.Select(cell => WithoutFormulas(Plain(cell)).Replace("\"", "\"\"", StringComparison.Ordinal))]).Select(cell => $"\"{cell}\"")).Append("\r\n");
        return text.ToString();
    }

    /// <summary>A page that runs nothing and loads nothing.</summary>
    /// <param name="language">The language of the texts.</param>
    public string ToHtml(string language)
    {
        var text = new StringBuilder($"""
            <!DOCTYPE html>
            <html lang="{Escaped(language)}">
            <head>
            <meta charset="utf-8">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'">
            <title>{Escaped(Title)}</title>
            <style>
            {Style}
            </style>
            </head>
            <body>
            <h1>{Escaped(Title)}</h1>
            <p>{Escaped(Note)}</p>
            <table>
            <thead><tr>{Cells("th scope=\"col\"", Columns)}</tr></thead>

            """);
        foreach (var part in Parts)
        {
            text.Append(CultureInfo.InvariantCulture, $"<tbody>\n<tr><th scope=\"rowgroup\" colspan=\"{Columns.Count}\">{Escaped(part.Title)}</th></tr>\n");
            foreach (var row in part.Rows)
                text.Append(CultureInfo.InvariantCulture, $"<tr>{Cells("td", row)}</tr>\n");
            text.Append("</tbody>\n");
        }

        return text.Append("</table>\n</body>\n</html>\n").ToString();

        static string Cells(string tag, IEnumerable<string> cells) => string.Concat(cells.Select(cell => $"<{tag}>{Escaped(cell)}</{tag.Split(' ')[0]}>"));
    }

    private static string Escaped(string text) => WebUtility.HtmlEncode(Plain(text));

    /// <summary>One kind of line end, and nothing that is no letter.</summary>
    private static string Plain(string text) =>
        string.Concat(text.ReplaceLineEndings("\n").Select(letter => char.IsControl(letter) && letter is not ('\n' or '\t') ? '\uFFFD' : letter));

    /// <summary>Cuts the longest cells of a line, as they are in the file, until it is short enough.</summary>
    private static IEnumerable<string> Shortened(List<string> cells)
    {
        var (longest, left, others) = (LongestLine, LongestLine, cells.Count);
        foreach (var length in cells.Select(cell => cell.Length).Order())
        {
            if (length > left / others)
            {
                longest = left / others;
                break;
            }

            (left, others) = (left - length, others - 1);
        }

        // Half of a quotation mark would end the cell.
        return cells.Select(cell => cell.Length > longest ? $"{cell[..longest].TrimEnd('"')}…" : cell);
    }

    /// <summary>Puts an apostrophe before all that Excel would take for a formula. That is so at the start of a cell, and after any separator
    /// too: where another one is usual than here, Excel cuts the lines there, whatever stands in quotation marks.</summary>
    private static string WithoutFormulas(string text)
    {
        var safe = new StringBuilder(text.Length);
        for (var at = 0; at < text.Length;)
        {
            var end = text.AsSpan(at).IndexOfAny(Separators) is >= 0 and var found ? at + found + 1 : text.Length;
            var part = text.AsSpan(at, end - at);
            var start = part;
            while (start is [var letter, ..] && (letter is '"' || char.IsWhiteSpace(letter) || char.GetUnicodeCategory(letter) is UnicodeCategory.Format))
                start = start[1..];
            if (start is [var first, .. var rest] && StartsOfFormulas.Contains(first, StringComparison.Ordinal) ? at == 0 || first is not ('+' or '-') || !IsNumber(rest) : at == 0 && part is ['\t', ..])
                safe.Append('\'');
            safe.Append(part);
            at = end;
        }

        return safe.ToString();

        // Such as the number of an icon: a sign, digits, and then nothing more.
        static bool IsNumber(ReadOnlySpan<char> digits) => digits.TrimStart("0123456789") is var after && after.Length < digits.Length && (after.IsEmpty || after[0] is '"' || Separators.Contains(after[0], StringComparison.Ordinal));
    }
}

/// <param name="Title">What its rows have in common, such as the menu.</param>
/// <param name="Rows">For each item the texts for the columns.</param>
public sealed record MenuListPart(string Title, IReadOnlyList<IReadOnlyList<string>> Rows);
