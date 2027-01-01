using AwesomeAssertions;

using System.Xml.Linq;

using WinContextMenuEditor.Application.Advice;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Names;
using WinContextMenuEditor.Desktop;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Desktop.Guards;

public class UiTextGuardTests
{
    private const string English = "en-US";

    private static readonly IReadOnlyDictionary<string, string> Markup = RepositoryFiles.SourcesOf("Desktop", ".xaml");

    private static readonly IReadOnlyDictionary<string, string> Code = RepositoryFiles.SourcesOf("Desktop", ".cs");

    private static readonly IReadOnlyDictionary<string, string> Resources = RepositoryFiles.SourcesOf("Desktop", ".resw");

    [Fact]
    public void Window_ShowsNoTextOfItsOwn()
    {
        // Act
        var literals = Markup.SelectMany(file => UiTextScan.LiteralsInMarkup(file.Value).Select(text => $"{file.Key}: {text}"))
            .Concat(Code.SelectMany(file => UiTextScan.LiteralsInCode(file.Value).Select(text => $"{file.Key}: {text}")));

        // Assert
        literals.Should().BeEmpty("a text outside Strings/ cannot be translated");
    }

    /// <summary>The window gives each kind of exception a text; what is no kind of its own comes through in English.</summary>
    [Fact]
    public void Errors_ThatTheUserIsTold_AreNotPutIntoWordsOutsideOfTheWindow()
    {
        // Act
        var errors = new[] { "Application", "Infrastructure.Windows", "Elevation" }
            .SelectMany(project => RepositoryFiles.SourcesOf(project, ".cs").SelectMany(file => UiTextScan.ErrorsInWords(file.Value).Select(error => $"{project}/{file.Key}: {error}")));

        // Assert
        ListOf(errors).Should().BeEmpty();
    }

    [Fact]
    public void EveryUse_HasAText_AndEveryText_AUse()
    {
        // Act
        var mismatches = UiTextScan.KeyMismatches(
            UiTextScan.TextsIn(Resources[$"Strings/{English}/Resources.resw"]).Keys,
            Markup.Values.SelectMany(UiTextScan.UidsIn),
            [.. UiTextScan.KeysReadIn(Code["UiText.cs"]), .. ReadyMade.Listed.SelectMany(KeysOf), .. KnownItems.All.SelectMany(KeysOfKnown), .. KnownNames.All.Where(name => KnownItems.All.All(known => known.Id != name.Id)).Select(name => $"Named{name.Id}")]);

        // Assert
        mismatches.Should().BeEmpty("a missing text leaves an empty control without an error");

        static IEnumerable<string> KeysOf(ReadyMade item) => item.Entries.Append(item.Command).Select(entry => $"ReadyMade{entry.Id}").Append($"ReadyMade{item.Id}Hint");

        static IEnumerable<string> KeysOfKnown(KnownItem item) => [$"Suggested{item.Id}", $"Suggested{item.Id}Loss"];
    }

    /// <summary>An item shows the text of its suggestion as another name of its own. One text for two commands would call each of them by the name of the other.</summary>
    [Fact]
    public void SuggestionThatNamesSeveralCommands_HasANameForEach()
    {
        // Arrange
        var texts = UiTextScan.TextsIn(Resources[$"Strings/{English}/Resources.resw"]);

        // Act
        var unnamed = KnownItems.All.Where(item => item.Signs.Count > 1 && texts[$"Suggested{item.Id}"].Contains(", ", StringComparison.Ordinal))
            .SelectMany(item => item.Signs.OfType<VerbSign>()).Where(sign => !KnownNames.All.Any(known => known.Signs.OfType<VerbSign>().Any(named => named.Key == sign.Key)));

        // Assert
        unnamed.Should().BeEmpty();
    }

    [Fact]
    public void NameOfTexts_StandsForOneKindOfControl()
    {
        // Act
        var shared = Markup.Values.SelectMany(UiTextScan.ControlsIn).Distinct().GroupBy(use => use.Uid, use => use.Control, StringComparer.Ordinal)
            .Where(uses => uses.Count() > 1).Select(uses => $"{uses.Key}: {string.Join(", ", uses)}");

        // Assert
        shared.Should().BeEmpty("a control that lacks a property another one has a text for ends the window when it opens");
    }

    [Fact]
    public void EveryLanguage_HasTheTextsOfEnglish()
    {
        // Arrange
        var english = UiTextScan.TextsIn(Resources[$"Strings/{English}/Resources.resw"]);

        // Act
        var mismatches = Resources.SelectMany(file =>
            UiTextScan.TranslationMismatches(english, UiTextScan.TextsIn(file.Value)).Select(mismatch => $"{file.Key}: {mismatch}"));

        // Assert
        ListOf(mismatches).Should().BeEmpty();
    }

    [Fact]
    public void EveryLanguage_HasARuleForItsNumbers()
    {
        // Act & Assert
        Resources.Keys.Select(LanguageOf).Should().BeSubsetOf(Plural.Languages, "a text with a count could not be shown in it");
    }

    /// <summary>"1 items" is no English, and other languages have more than two forms.</summary>
    [Fact]
    public void Numbers_GoWithTheWordsAroundThem_InEveryLanguage()
    {
        // Arrange
        var counts = UiTextScan.CountsIn(Code["UiText.cs"]).ToList();
        var alone = new Dictionary<string, int[]>(StringComparer.Ordinal)
        {
            ["PickedCountFormat"] = [0, 1],
            ["NamesAndMoreFormat"] = [1],
            ["EntriesCountFormat"] = [0, 1],
            ["LookLinesLeftOutFormat"] = [0],
            ["MeasuringItemFormat"] = [0, 1],
            // There are always several of them.
            ["AppsAddedItemsFormat"] = [1],
            // These have one number for ever.
            ["ProblemNameTooLongFormat"] = [0],
            ["TooManyEntriesFormat"] = [1, 2],
            ["LookTimedOutFormat"] = [0],
        };

        // Act
        var mismatches = Resources.SelectMany(file =>
            UiTextScan.CountMismatches(UiTextScan.TextsIn(file.Value), counts, Plural.FormsIn(LanguageOf(file.Key)), alone).Select(mismatch => $"{file.Key}: {mismatch}"));

        // Assert
        ListOf(mismatches).Should().BeEmpty();
        counts.Should().OnlyContain(count => count.Hole >= 0);
        counts.Count(count => count.HasForms).Should().BeGreaterThan(20, "else the scan has passed the texts by");
        alone.SelectMany(text => text.Value, (text, hole) => new CountInText(text.Key, hole, HasForms: false)).Should().BeSubsetOf(counts);
    }

    /// <summary>In a wrong order each number would still find a form.</summary>
    [Fact]
    public void FormsForNumbers_AreInTheirOrder_InEveryLanguage()
    {
        // Arrange
        var words = new Dictionary<string, string[][]>(StringComparer.Ordinal)
        {
            [English] = [["item", "items"], ["byte", "bytes"], ["time", "times"], ["command", "commands"]],
            ["de-DE"] = [["Eintrag", "Einträge"], ["Byte", "Bytes"], ["Mal", "Mal"], ["Befehl", "Befehle"]],
            ["es-ES"] = [["elemento", "elementos"], ["byte", "bytes"], ["vez", "veces"], ["comando", "comandos"]],
            ["fr-FR"] = [["élément", "éléments"], ["octet", "octets"], ["fois", "fois"], ["commande", "commandes"]],
            ["it-IT"] = [["voce", "voci"], ["byte", "byte"], ["volta", "volte"], ["comando", "comandi"]],
            ["pl-PL"] = [["element", "elementy", "elementów"], ["bajt", "bajty", "bajtów"], ["raz", "razy", "razy"], ["polecenie", "polecenia", "poleceń"]],
            ["pt-BR"] = [["item", "itens"], ["byte", "bytes"], ["vez", "vezes"], ["comando", "comandos"]],
            ["ru-RU"] = [["пункт", "пункта", "пунктов"], ["байт", "байта", "байт"], ["раз", "раза", "раз"], ["команда", "команды", "команд"]],
            ["uk-UA"] = [["пункт", "пункти", "пунктів"], ["байт", "байти", "байтів"], ["раз", "рази", "разів"], ["команду", "команди", "команд"]],
        };

        // Act
        var mismatches = Resources.SelectMany(file => UiTextScan.FormsOutOfOrder(UiTextScan.TextsIn(file.Value), words.GetValueOrDefault(LanguageOf(file.Key)) ?? []).Select(mismatch => $"{file.Key}: {mismatch}"));

        // Assert
        ListOf(mismatches).Should().BeEmpty();
    }

    /// <summary>They are added without a form that would say so.</summary>
    [Fact]
    public void NameOfReadyMadeCommand_IsShownByWindows_InEveryLanguage()
    {
        // Act
        var tooLong = Resources.SelectMany(file => UiTextScan.TextsIn(file.Value)
            .Where(text => ReadyMade.Listed.SelectMany(item => item.Entries.Append(item.Command)).Any(entry => text.Key == $"ReadyMade{entry.Id}") && MenuText.ToStore(text.Value).Length > MenuText.Longest)
            .Select(text => $"{file.Key}: {text.Key} is longer than {MenuText.Longest} characters"));

        // Assert
        ListOf(tooLong).Should().BeEmpty();
    }

    [Fact]
    public void EveryLanguage_IsWrittenInItsOwnWay()
    {
        // Act
        var slips = Resources.SelectMany(file => UiTextScan.TextsIn(file.Value)
            .SelectMany(text => UiTextScan.SlipsIn(LanguageOf(file.Key), text.Value).Select(slip => $"{file.Key}: {text.Key} has {slip}: {text.Value}")));

        // Assert
        ListOf(slips).Should().BeEmpty();
    }

    /// <summary>Whoever is asked about it is to find it among the installed apps, beside the app itself.</summary>
    [Fact]
    public void Package_IsCalledWhatWindowsCallsIt_InEveryLanguage()
    {
        // Arrange
        var manifest = XElement.Parse(RepositoryFiles.SourcesOf("ExplorerCommand", ".xml")["Package/AppxManifest.xml"]);
        var name = manifest.Descendants().Single(element => element.Name.LocalName == "DisplayName").Value;

        // Act
        var texts = Resources.Select(file => UiTextScan.TextsIn(file.Value)).SelectMany(texts => new[] { texts["RegisterPackageHint"], texts["RemovePackageHint"] });

        // Assert
        texts.Should().AllSatisfy(text => text.Should().Contain(name));
    }

    [Fact]
    public void EveryLanguage_NamesItself()
    {
        // Act
        var languages = Resources.Select(file => (Folder: LanguageOf(file.Key), Named: UiTextScan.TextsIn(file.Value)["Language"]));

        // Assert
        languages.Should().AllSatisfy(language => language.Named.Should().Be(language.Folder, "the texts of Windows' controls follow it"));
    }

    [Fact]
    public void Scan_FindsTextsInMarkup_AndLetsGlyphsAndBindingsThrough()
    {
        // Arrange
        const string xaml = """
            <StackPanel xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Button Content="Save" />
                <Button ToolTipService.ToolTip="Undo" />
                <TextBlock>Plain</TextBlock>
                <TextBlock Text="{x:Bind Name}" Style="{ThemeResource BodyTextBlockStyle}" />
                <FontIcon Glyph="&#xE8A5;" />
                <TextBlock x:Uid="Hint" Text="&#xE8A5;" />
            </StackPanel>
            """;

        // Act
        var literals = UiTextScan.LiteralsInMarkup(xaml);

        // Assert
        literals.Should().Equal("Button.Content: Save", "Button.ToolTipService.ToolTip: Undo", "TextBlock: Plain");
    }

    [Fact]
    public void Scan_FindsTextsInCode()
    {
        // Arrange
        const string code = """
            Title = "Editor";
            card.Header = $"{count} items";
            Title = UiText.AppName;
            var subtitle = "-";
            """;

        // Act
        var literals = UiTextScan.LiteralsInCode(code);

        // Assert
        literals.Should().Equal("Title = \"Editor\"", "Header = $\"{count} items\"");
    }

    [Fact]
    public void Scan_FindsAUseWithoutAText_AndATextWithoutAUse()
    {
        // Act
        var mismatches = UiTextScan.KeyMismatches(["Save.Content", "Old.Text", "AppName", "Unread"], ["Save", "Undo"], ["AppName", "Gone"]);

        // Assert
        mismatches.Should().BeEquivalentTo(
            "x:Uid Undo has no text", "UiText.Gone has no text", "Old.* is used by no x:Uid", "Unread is read by no UiText");
    }

    [Fact]
    public void Scan_FindsWhatATranslationLacks()
    {
        // Arrange
        var english = new Dictionary<string, string>(StringComparer.Ordinal) { ["Save"] = "Save", ["Undo"] = "Undo {0}", ["Exit"] = "Exit", ["Sizes"] = "{0:N0} byte|{0:N0} bytes" };
        var translation = new Dictionary<string, string>(StringComparer.Ordinal) { ["Undo"] = "Скасувати", ["Exit"] = " ", ["Extra"] = "Зайве", ["Sizes"] = "{0:N0} байт|{0:N0} байти|байтів" };

        // Act
        var mismatches = UiTextScan.TranslationMismatches(english, translation);

        // Assert
        mismatches.Should().BeEquivalentTo(
            "Save is missing", "Extra is not in English", "Exit is empty", "Undo has other placeholders than in English", "Sizes has other placeholders than in English");
    }

    [Fact]
    public void Scan_FindsWhatDoesNotGoWithEveryNumber()
    {
        // Arrange
        const string code = """
            public static string Deleted(string app, int items) => Counted(DeletedFormat, items, app, items);
            public static string Found(int items) => Format(FoundFormat, items);
            public static string Kept(int items) => Format(KeptFormat, items);
            public static string Picked(int items) => Format(PickedFormat, items);
            public static string Saved(string app) => Format(SavedFormat, app);
            public static string Added(string app, int others, int items) => Counted(AddedFormat, others, app, others, items);
            """;
        var texts = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["DeletedFormat"] = "{0}: {1} пункт|{0}: {1} пункти",
            ["FoundFormat"] = "Знайдено: {0}",
            ["KeptFormat"] = "{0} пунктів лишилося",
            ["PickedFormat"] = "{0}",
            ["SavedFormat"] = "{0}|{0}",
            ["AddedFormat"] = "{0} та ще {1}: {2} пункт|{0} та ще {1}: {2} пункти|{0} та ще {1}: {2} пунктів",
        };

        // Act
        var counts = UiTextScan.CountsIn(code).ToList();
        var mismatches = UiTextScan.CountMismatches(texts, counts, forms: 3, new Dictionary<string, int[]>(StringComparer.Ordinal) { ["PickedFormat"] = [0] });

        // Assert
        counts.Should().Equal(
            new CountInText("DeletedFormat", Hole: 1, HasForms: true), new CountInText("FoundFormat", 0, false), new CountInText("KeptFormat", 0, false), new CountInText("PickedFormat", 0, false),
            new CountInText("AddedFormat", 1, true), new CountInText("AddedFormat", 2, false));
        mismatches.Should().BeEquivalentTo(
            "DeletedFormat has 2 forms, not 3", "SavedFormat has 2 forms, not 1", "KeptFormat has {0} before what is counted, and no form for it",
            "AddedFormat has {2} before what is counted, and no form for it");
    }

    [Theory]
    [InlineData("Вимкнути {0} пункт?|Вимкнути {0} пункти?|Вимкнути {0} пунктів?", 0)]
    [InlineData("{0:N0} байт|{0:N0} байти|{0:N0} байтів", 0)]
    [InlineData("Без числа", 0)]
    [InlineData("Вимкнути {0} пунктів?|Вимкнути {0} пункти?|Вимкнути {0} пункт?", 1)]
    [InlineData("{0} пункт|{0} пунктів", 1)]
    [InlineData("{0} байт|{0} пункти|{0} пунктів", 1)]
    public void Scan_FindsFormsInAnotherOrder(string text, int mismatches)
    {
        // Act & Assert
        UiTextScan.FormsOutOfOrder(new Dictionary<string, string>(StringComparer.Ordinal) { ["Text"] = text }, [["пункт", "пункти", "пунктів"], ["байт", "байти", "байтів"]])
            .Should().HaveCount(mismatches);
    }

    [Fact]
    public void Scan_FindsErrorsInWords()
    {
        // Arrange
        const string code = """
            throw new IOException($"{key} is gone.");
            throw new IOException(exception.Message, exception);
            throw new KeyGoneException(key);
            """;

        // Act & Assert
        UiTextScan.ErrorsInWords(code).Should().Equal("new IOException($\"{key} is gone.\"");
    }

    [Theory]
    [InlineData("Вимкнути «{0}»? Комп’ютер, Win+X, .reg-файл і \"%V\" — усе гаразд.", 0)]
    [InlineData("Объект", 1)]
    [InlineData("Пункт меню з літeрою", 1)]
    [InlineData("Файли i теки", 1)]
    [InlineData("Меню \"Створити\"", 1)]
    [InlineData("Комп'ютер", 1)]
    [InlineData("Меню “Створити”", 1)]
    [InlineData("Два  пробіли", 1)]
    [InlineData("Пробіл у кінці ", 1)]
    public void Scan_FindsSlipsInUkrainian(string text, int slips)
    {
        // Act & Assert
        UiTextScan.SlipsIn("uk-UA", text).Should().HaveCount(slips);
    }

    [Theory]
    [InlineData("de-DE", "„{0}“ deaktivieren? \"%V\"", 0)]
    [InlineData("de-DE", "“{0}” deaktivieren?", 1)]
    [InlineData("fr-FR", "Désactiver «\u00A0{0}\u00A0»\u00A0? L’élément\u00A0: {1}", 0)]
    [InlineData("fr-FR", "Désactiver « {0} »\u00A0?", 1)]
    [InlineData("fr-FR", "Éléments : {0}", 1)]
    [InlineData("fr-FR", "L'élément", 1)]
    [InlineData("ja-JP", "「{0}」をオフにしますか？", 0)]
    [InlineData("ja-JP", "「{0}」をオフにしますか?", 1)]
    [InlineData("zh-CN", "关闭“{0}”？项目：{1}", 0)]
    [InlineData("zh-CN", "已找到项目: {0}", 1)]
    [InlineData("ru-RU", "Отключить «{0}»?", 0)]
    [InlineData("ru-RU", "Пункт увімкнено", 1)]
    [InlineData("ru-RU", "Папка с фaйлами", 1)]
    public void Scan_FindsSlipsInOtherLanguages(string language, string text, int slips)
    {
        // Act & Assert
        UiTextScan.SlipsIn(language, text).Should().HaveCount(slips);
    }

    private static string LanguageOf(string file) => file.Split('/')[1];

    /// <summary>A translator is to see all of them at once, not only the first.</summary>
    private static string ListOf(IEnumerable<string> mismatches) => string.Join(Environment.NewLine, mismatches);
}
