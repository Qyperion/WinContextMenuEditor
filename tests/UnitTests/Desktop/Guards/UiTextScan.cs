using System.Text.RegularExpressions;
using System.Xml.Linq;

using WinContextMenuEditor.Desktop;

namespace WinContextMenuEditor.UnitTests.Desktop.Guards;

/// <summary>Reads where the window's texts come from: markup, code and the resource files.</summary>
internal static partial class UiTextScan
{
    private const string ShownProperties =
        "Text|Content|Header|Title|Subtitle|Description|Message|Label|PlaceholderText|OnContent|OffContent" +
        "|PrimaryButtonText|SecondaryButtonText|CloseButtonText|ActionButtonContent" +
        "|ToolTipService.ToolTip|AutomationProperties.Name|AutomationProperties.HelpText";

    private static readonly HashSet<string> ShownAttributes = [.. ShownProperties.Split('|')];

    private const string QuotationMarks = "\"'`«»“”„‟‘’‚‛「」『』〝〞";

    /// <summary>The apostrophe among them.</summary>
    private static readonly Dictionary<string, string> QuotationMarksOf = new(StringComparer.Ordinal)
    {
        ["en-US"] = "“”’'",
        ["de-DE"] = "„“‚‘’",
        ["es-ES"] = "“”",
        ["fr-FR"] = "«»“”’",
        ["it-IT"] = "“”’",
        ["ja-JP"] = "「」『』",
        ["pl-PL"] = "„”«»’",
        ["pt-BR"] = "“”",
        ["ru-RU"] = "«»„“",
        ["tr-TR"] = "“”’",
        ["uk-UA"] = "«»’",
        ["zh-CN"] = "“”‘’",
    };

    private static readonly XName Uid = XName.Get("Uid", "http://schemas.microsoft.com/winfx/2006/xaml");

    /// <summary>Texts written into markup. An icon's glyph has no letter and is none.</summary>
    public static IEnumerable<string> LiteralsInMarkup(string xaml)
    {
        foreach (var element in XDocument.Parse(xaml).Descendants())
        {
            foreach (var attribute in element.Attributes())
            {
                if (ShownAttributes.Contains(attribute.Name.LocalName) && !attribute.Value.StartsWith('{') && attribute.Value.Any(char.IsLetter))
                    yield return $"{element.Name.LocalName}.{attribute.Name.LocalName}: {attribute.Value}";
            }

            foreach (var text in element.Nodes().OfType<XText>())
            {
                if (text.Value.Any(char.IsLetter))
                    yield return $"{element.Name.LocalName}: {text.Value.Trim()}";
            }
        }
    }

    public static IEnumerable<string> LiteralsInCode(string code) =>
        ShownPropertySetToText().Matches(code).Select(match => match.Value.Trim());

    /// <summary>What an exception says that has no kind of its own is shown as it is, and in no other language than here.</summary>
    public static IEnumerable<string> ErrorsInWords(string code) => ErrorInWords().Matches(code).Select(match => match.Value);

    public static IEnumerable<string> UidsIn(string xaml) =>
        XDocument.Parse(xaml).Descendants().Select(element => element.Attribute(Uid)?.Value).OfType<string>();

    /// <summary>The kinds of controls by the name their texts are found by.</summary>
    public static IEnumerable<(string Uid, string Control)> ControlsIn(string xaml) =>
        XDocument.Parse(xaml).Descendants().Where(element => element.Attribute(Uid) is not null).Select(element => (element.Attribute(Uid)!.Value, element.Name.LocalName));

    public static IEnumerable<string> KeysReadIn(string code) => ReadKey().Matches(code).Select(match => match.Groups["key"].Value);

    public static Dictionary<string, string> TextsIn(string resw) =>
        XDocument.Parse(resw).Descendants("data").ToDictionary(
            data => (string?)data.Attribute("name") ?? "",
            data => (string?)data.Element("value") ?? "",
            StringComparer.Ordinal);

    /// <summary>The numbers that code puts into texts.</summary>
    /// <param name="code">That of the class with the texts.</param>
    public static IEnumerable<CountInText> CountsIn(string code)
    {
        foreach (var text in FilledText().Matches(code).Cast<Match>())
        {
            var values = text.Groups["values"].Value.Split(", ");
            foreach (var number in Number().Matches(text.Groups["parameters"].Value).Select(match => match.Groups["name"].Value))
                yield return new CountInText(text.Groups["key"].Value, Array.IndexOf(values, number), text.Groups["count"].Value == number);
        }
    }

    /// <summary>What a text says of its numbers that is wrong for some of them, such as "1 items".</summary>
    /// <param name="counts">See <see cref="CountsIn"/>.</param>
    /// <param name="forms">How many forms a text with a count has in the language.</param>
    /// <param name="alone">The placeholders that no word goes with, wherever they stand, by the texts they are in.</param>
    public static IEnumerable<string> CountMismatches(
        IReadOnlyDictionary<string, string> texts, IReadOnlyCollection<CountInText> counts, int forms, IReadOnlyDictionary<string, int[]> alone)
    {
        var counted = counts.Where(count => count.HasForms).Select(count => count.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var (key, text) in texts)
        {
            var (found, wanted) = (text.Split(Plural.Between).Length, counted.Contains(key) ? forms : 1);
            if (found != wanted)
                yield return $"{key} has {found} forms, not {wanted}";
        }

        // Where a word has one form alone, it goes with every number.
        if (forms == 1)
            yield break;

        // A text that has forms has them for one of its numbers alone.
        foreach (var count in counts.Where(count => !count.HasForms && alone.GetValueOrDefault(count.Key)?.Contains(count.Hole) is not true))
        {
            if (texts.TryGetValue(count.Key, out var text) && !text.Split(Plural.Between).All(form => Regex.IsMatch(form, $@"(: |\()\{{{count.Hole}\}}(?! \p{{L}})", RegexOptions.None, TimeSpan.FromSeconds(1))))
                yield return $"{count.Key} has {{{count.Hole}}} before what is counted, and no form for it";
        }
    }

    /// <summary>Texts whose forms are not in the order of the numbers.</summary>
    /// <param name="words">What is counted in the texts, each word in its forms and in that order.</param>
    public static IEnumerable<string> FormsOutOfOrder(IReadOnlyDictionary<string, string> texts, IReadOnlyCollection<string[]> words)
    {
        foreach (var (key, text) in texts.Where(text => text.Value.Contains(Plural.Between, StringComparison.Ordinal)))
        {
            var forms = text.Split(Plural.Between);
            if (!words.Any(word => word.Length == forms.Length && forms.Zip(word).All(pair => WordsIn(pair.First).Contains(pair.Second, StringComparer.OrdinalIgnoreCase))))
                yield return $"{key} has its forms in another order, or counts something that is not in the list: {text}";
        }
    }

    /// <summary>What a program finds of the slips one makes when writing a language.</summary>
    public static IEnumerable<string> SlipsIn(string language, string text)
    {
        if (language is "uk-UA" && RussianLetter().IsMatch(text))
            yield return "a letter of Russian";
        if (language is "ru-RU" && UkrainianLetter().IsMatch(text))
            yield return "a letter of Ukrainian";
        if (MixedWord().IsMatch(text))
            yield return "Latin and Cyrillic letters in one word";
        if (language is "uk-UA" or "ru-RU" && LatinWordOfOneLetter().IsMatch(text))
            yield return "a Latin letter that looks like a Cyrillic word";
        if (language is "fr-FR" && SpaceThatBreaks().IsMatch(text))
            yield return "a common space at a sign that would go to the next line alone";
        if (language is "ja-JP" or "zh-CN" && NarrowSign().IsMatch(text))
            yield return "a narrow sign after a wide one";

        // What the user is to type stays as it is typed.
        if (Typed().Replace(text, "").Any(sign => QuotationMarks.Contains(sign, StringComparison.Ordinal) && !QuotationMarksOf[language].Contains(sign, StringComparison.Ordinal)))
            yield return $"a quotation mark or an apostrophe other than {QuotationMarksOf[language]}";
        if (text.Contains("  ", StringComparison.Ordinal) || text.Trim() != text)
            yield return "a space too many";
    }

    /// <summary>What a use of the texts lacks in the resources, and what the resources hold that nothing uses.</summary>
    public static IEnumerable<string> KeyMismatches(IEnumerable<string> keys, IEnumerable<string> uids, IEnumerable<string> readKeys)
    {
        var (ofMarkup, ofCode) = (new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal));
        foreach (var key in keys)
            _ = key.Split('.', 2) is [var uid, _] ? ofMarkup.Add(uid) : ofCode.Add(key);

        var usedInMarkup = uids.ToHashSet(StringComparer.Ordinal);
        var usedInCode = readKeys.ToHashSet(StringComparer.Ordinal);

        return
        [
            .. usedInMarkup.Except(ofMarkup, StringComparer.Ordinal).Select(uid => $"x:Uid {uid} has no text"),
            .. usedInCode.Except(ofCode, StringComparer.Ordinal).Select(key => $"UiText.{key} has no text"),
            .. ofMarkup.Except(usedInMarkup, StringComparer.Ordinal).Select(uid => $"{uid}.* is used by no x:Uid"),
            .. ofCode.Except(usedInCode, StringComparer.Ordinal).Select(key => $"{key} is read by no UiText"),
        ];
    }

    public static IEnumerable<string> TranslationMismatches(IReadOnlyDictionary<string, string> english, IReadOnlyDictionary<string, string> translation) =>
    [
        .. english.Keys.Except(translation.Keys, StringComparer.Ordinal).Select(key => $"{key} is missing"),
        .. translation.Keys.Except(english.Keys, StringComparer.Ordinal).Select(key => $"{key} is not in English"),
        .. translation.Where(text => string.IsNullOrWhiteSpace(text.Value)).Select(text => $"{text.Key} is empty"),
        .. translation
            .Where(text => english.TryGetValue(text.Key, out var source) && text.Value.Split(Plural.Between).Any(form => !HolesIn(source).SetEquals(HolesIn(form))))
            .Select(text => $"{text.Key} has other placeholders than in English"),
    ];

    private static IEnumerable<string> WordsIn(string text) => Word().Matches(text).Select(match => match.Value);

    private static HashSet<string> HolesIn(string text) =>
        Hole().Matches(text).Select(match => match.Value).ToHashSet(StringComparer.Ordinal);

    [GeneratedRegex(@"\b(" + ShownProperties + @")\s*=\s*\$?""[^""]*\p{L}[^""]*""", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ShownPropertySetToText();

    [GeneratedRegex(@"new IOException\(\$?@?""[^""]*""", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ErrorInWords();

    [GeneratedRegex(@"static string (?<key>\w+) => Get\(\)", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ReadKey();

    [GeneratedRegex(@"\p{L}+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Word();

    [GeneratedRegex(@"\{\d+(:\w+)?\}", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Hole();

    [GeneratedRegex(@"static string \w+\((?<parameters>[^)]*)\) => (Format\((?<key>\w+), |Counted\((?<key>\w+), (?<count>\w+), )(?<values>[^)]*)\);", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex FilledText();

    [GeneratedRegex(@"\bint (?<name>\w+)", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Number();

    [GeneratedRegex("[ыэёъЫЭЁЪ]", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RussianLetter();

    [GeneratedRegex("[іїєґІЇЄҐ]", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex UkrainianLetter();

    [GeneratedRegex(@"« | [»:;!?]", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SpaceThatBreaks();

    [GeneratedRegex(@"[\p{IsCJKUnifiedIdeographs}\p{IsHiragana}\p{IsKatakana}」”][,:;?!]", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NarrowSign();

    [GeneratedRegex(@"[A-Za-z]\p{IsCyrillic}|\p{IsCyrillic}[A-Za-z]", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex MixedWord();

    [GeneratedRegex(@"(?<!\S)[aioyAIOYB](?!\S)", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LatinWordOfOneLetter();

    [GeneratedRegex(@"""%(\w|CD%)""|\\""", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Typed();
}

/// <summary>A number in a text.</summary>
/// <param name="Hole">The number of its placeholder.</param>
/// <param name="HasForms">True when the form of the text goes by it.</param>
internal sealed record CountInText(string Key, int Hole, bool HasForms);
