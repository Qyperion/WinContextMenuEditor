namespace WinContextMenuEditor.Desktop.Commands;

/// <summary>Puts a sign for a path or a name into the arguments of a command.</summary>
internal static class ArgumentsText
{
    /// <summary>In quotation marks unless it is between some already, and apart from what is an argument of its own.</summary>
    /// <param name="start">Where the cursor is.</param>
    /// <param name="length">What is selected from there on is replaced.</param>
    /// <returns>The arguments, and where the cursor is then.</returns>
    public static (string Text, int Cursor) Insert(string text, int start, int length, string sign)
    {
        var (before, after) = (text[..start], text[(start + length)..]);
        if (before.Count(letter => letter is '"') % 2 == 1)
            return (before + sign + after, start + sign.Length);

        var inserted = $"{(before is [] or [.., ' ' or '=' or ','] ? "" : " ")}\"{sign}\"";
        return ($"{before}{inserted}{(after is [] or [' ', ..] ? "" : " ")}{after}", start + inserted.Length);
    }
}
