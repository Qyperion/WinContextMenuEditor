using AwesomeAssertions;

using WinContextMenuEditor.Desktop;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Desktop;

public class PluralTests
{
    [Theory]
    [InlineData("one", 1)]
    [InlineData("many", 0, 2, 5, 11, 21, 101)]
    public void English_HasOneForm_ForOneAlone(string form, params int[] counts)
    {
        // Act & Assert
        counts.Select(count => Plural.Of("one|many", "en-US", count)).Should().OnlyContain(taken => taken == form);
    }

    [Theory]
    [InlineData("пункт", 1, 21, 31, 101, 121, 1001)]
    [InlineData("пункти", 2, 3, 4, 22, 24, 102, 104, 122)]
    [InlineData("пунктів", 0, 5, 9, 10, 11, 12, 13, 14, 15, 19, 20, 25, 30, 100, 111, 112, 114, 1011, 1012)]
    public void Ukrainian_GoesByTheLastFigure_ButForTheTeens(string form, params int[] counts)
    {
        // Act & Assert
        counts.Select(count => Plural.Of("пункт|пункти|пунктів", "uk-UA", count)).Should().OnlyContain(taken => taken == form);
    }

    [Theory]
    [InlineData("element", 1)]
    [InlineData("elementy", 2, 3, 4, 22, 24, 102, 104, 122)]
    [InlineData("elementów", 0, 5, 11, 12, 13, 14, 15, 20, 21, 25, 31, 100, 101, 111, 112, 114, 121, 1001)]
    public void Polish_HasOneForm_ForOneAlone_AndGoesByTheLastFigureForTheRest(string form, params int[] counts)
    {
        // Act & Assert
        counts.Select(count => Plural.Of("element|elementy|elementów", "pl-PL", count)).Should().OnlyContain(taken => taken == form);
    }

    [Theory]
    [InlineData("fr-FR")]
    [InlineData("pt-BR")]
    public void Nothing_IsCountedAsOne_InFrenchAndPortuguese(string language)
    {
        // Act & Assert
        new[] { 0, 1, 2, 21 }.Select(count => Plural.Of("one|many", language, count)).Should().Equal("one", "one", "many", "many");
    }

    [Theory]
    [InlineData("de-DE", 2)]
    [InlineData("es-ES", 2)]
    [InlineData("it-IT", 2)]
    [InlineData("ru-RU", 3)]
    [InlineData("ja-JP", 1)]
    [InlineData("tr-TR", 1)]
    [InlineData("zh-CN", 1)]
    public void OtherLanguages_HaveTheirForms(string language, int forms)
    {
        // Act & Assert
        Plural.FormsIn(language).Should().Be(forms);
    }

    /// <summary>Wherever a form is taken for none of the numbers, the rule and the count of forms do not agree.</summary>
    [Fact]
    public void EveryLanguage_TakesEachOfItsForms_AndNoOther()
    {
        // Act
        var taken = Plural.Languages.ToDictionary(language => language, language =>
        {
            var text = string.Join(Plural.Between, Enumerable.Range(0, Plural.FormsIn(language)));
            return Enumerable.Range(0, 1000).Select(count => Plural.Of(text, language, count)).Distinct().Count();
        });

        // Assert
        taken.Should().AllSatisfy(language => language.Value.Should().Be(Plural.FormsIn(language.Key)));
    }
}
