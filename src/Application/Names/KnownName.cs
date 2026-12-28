using WinContextMenuEditor.Application.Advice;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Names;

/// <summary>A plainer name for an item whose own says nothing to anybody, such as "EPP".</summary>
/// <param name="Id">The history keeps it, and this app has its own text by it. It never comes to stand for anything else.</param>
/// <param name="TextsOfWindows">Where Windows has the text of the entry, which is then the word of the menu in the language of Windows. When the item adds several
/// entries, the text of each.</param>
/// <param name="Signs">One of them is enough.</param>
public sealed record KnownName(string Id, IReadOnlyList<string> TextsOfWindows, params IReadOnlyList<ItemSign> Signs)
{
    /// <summary>Where the item has its own text from, for a command whose text is worse than this one.</summary>
    public string? InsteadOf { get; init; }

    /// <summary>True where the text of Windows has the letter for the keyboard in brackets behind it, in every language: "AI actions (N)".</summary>
    public bool HasLetterBehind { get; init; }

    public bool Fits(MenuItem item) => Signs.Any(sign => sign.Fits(item));
}
