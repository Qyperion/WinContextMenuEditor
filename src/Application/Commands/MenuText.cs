using System.Text;

namespace WinContextMenuEditor.Application.Commands;

/// <summary>The text of an item as a menu takes it: an ampersand underlines the letter after it, a double one is shown.</summary>
public static class MenuText
{
    /// <summary>Windows leaves out an item with a longer text, and says nothing. The ampersands count.</summary>
    public const int Longest = 79;

    /// <summary>What to store for a text the user typed. An ampersand before no letter was meant to be seen.</summary>
    public static string ToStore(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var stored = new StringBuilder();
        var typed = text.Trim();
        for (var index = 0; index < typed.Length; index++)
        {
            var letter = typed[index];
            stored.Append(char.IsControl(letter) ? ' ' : letter);
            if (letter is not '&')
                continue;

            if (index + 1 == typed.Length || char.IsWhiteSpace(typed[index + 1]))
                stored.Append('&');
            else if (typed[index + 1] is '&')
                stored.Append(typed[++index]);
        }

        return stored.ToString();
    }

    /// <summary>Puts something around a text that the user typed, and leaves out as much of its end as it takes for Windows to show it.</summary>
    public static string Fitting(string text, Func<string, string> around)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(around);

        var made = around(text);
        while (text.Length > 0 && ToStore(made).Length > Longest)
        {
            text = text[..^(text is [.., _, >= '\uDC00' and <= '\uDFFF'] ? 2 : 1)].TrimEnd();
            made = around(text);
        }

        return made;
    }

    /// <summary>The text without what only the menu needs.</summary>
    public static string Shown(string stored)
    {
        ArgumentNullException.ThrowIfNull(stored);

        return stored.Replace("&&", "\0", StringComparison.Ordinal).Replace("&", "", StringComparison.Ordinal).Replace('\0', '&').Trim();
    }
}
