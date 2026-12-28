namespace WinContextMenuEditor.Desktop;

/// <summary>The forms a word takes after a number. A text with a count holds the whole of itself once for each form of its language, parted by
/// <see cref="Between"/> and in the order of the numbers: "{0} item|{0} items".</summary>
internal static class Plural
{
    /// <summary>No text has this sign for anything else.</summary>
    public const char Between = '|';

    // 5 öğe, 5 个项目, 5 個の項目: the word stays as it is.
    private static readonly PluralRule Same = new(Forms: 1, _ => 0);

    // 1 item; 0, 2 items
    private static readonly PluralRule OneAlone = new(Forms: 2, count => count == 1 ? 0 : 1);

    // 0, 1 élément; 2 éléments
    private static readonly PluralRule UpToOne = new(Forms: 2, count => count <= 1 ? 0 : 1);

    // 1, 21, 101 пункт; 2, 3, 4, 22 пункти; 0, 5, 11, 12, 25 пунктів
    private static readonly PluralRule ByLastFigure = new(Forms: 3, count => count % 10 == 1 && count % 100 != 11 ? 0 : IsFew(count) ? 1 : 2);

    // 1 element; 2, 3, 4, 22 elementy; 0, 5, 11, 12, 21, 25 elementów
    private static readonly PluralRule OneAloneAndFew = new(Forms: 3, count => count == 1 ? 0 : IsFew(count) ? 1 : 2);

    private static readonly Dictionary<string, PluralRule> Rules = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en-US"] = OneAlone,
        ["de-DE"] = OneAlone,
        ["es-ES"] = OneAlone,
        ["fr-FR"] = UpToOne,
        ["it-IT"] = OneAlone,
        ["ja-JP"] = Same,
        ["pl-PL"] = OneAloneAndFew,
        ["pt-BR"] = UpToOne,
        ["ru-RU"] = ByLastFigure,
        ["tr-TR"] = Same,
        ["uk-UA"] = ByLastFigure,
        ["zh-CN"] = Same,
    };

    /// <summary>Those the app can have texts in.</summary>
    public static IReadOnlyCollection<string> Languages => Rules.Keys;

    /// <summary>How many forms a text with a count has in the language.</summary>
    public static int FormsIn(string language) => Rules[language].Forms;

    /// <summary>The form of the text that goes with the number.</summary>
    public static string Of(string text, string language, int count) => text.Split(Between)[Rules[language].FormOf(count)];

    private static bool IsFew(int count) => count % 10 is >= 2 and <= 4 && count % 100 is not (>= 12 and <= 14);

    private sealed record PluralRule(int Forms, Func<int, int> FormOf);
}
