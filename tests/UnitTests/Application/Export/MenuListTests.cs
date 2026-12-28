using AwesomeAssertions;

using System.Xml.Linq;

using WinContextMenuEditor.Application.Export;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Export;

/// <summary>Lists with names from programs that mean no good.</summary>
public class MenuListTests
{
    // Excel begins a new row a few letters before the 32,767 it promises.
    private const int MostInACell = 32_700;

    [Fact]
    public void Csv_HasALineForEachItem_WithTheColumnsAboveThem()
    {
        // Arrange
        var list = new MenuList("Files", "", ["Name", "App"], [new MenuListPart("Modern", [["Edit \"it\"", "Зошит"]]), new MenuListPart("Classic", [["a,b", ""], ["one\r\ntwo", "x"]])]);

        // Act
        var csv = list.ToCsv(";");

        // Assert
        csv.Should().Be("\"Name\";\"App\"\r\n\"Edit \"\"it\"\"\";\"Зошит\"\r\n\"a,b\";\"\"\r\n\"one\ntwo\";\"x\"\r\n");
    }

    [Theory]
    [InlineData("Files", "Files 2026-03-09")]
    [InlineData("Search results “C:\\a.exe \"%1\"”", "Search results “C__a.exe _%1_” 2026-03-09")]
    [InlineData("a\r\nb...", "a__b 2026-03-09")]
    public void FileOfAList_IsNamedAfterItsTitleAndTheDay(string title, string expected)
    {
        // Act & Assert
        MenuList.FileNameFor(title, new DateTime(2026, 3, 9, 23, 59, 0)).Should().Be(expected);
    }

    [Fact]
    public void FileOfAList_HasAShortName_WhateverWasSearchedFor()
    {
        // Act & Assert
        MenuList.FileNameFor($"Search results “powershell -EncodedCommand {new string('A', 5000)}”", default).Should().HaveLength(80 + " 0001-01-01".Length)
            .And.StartWith("Search results “powershell -EncodedCommand AAA").And.EndWith("A 0001-01-01");
    }

    [Theory]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("+1", "'+1")]
    [InlineData("-1", "'-1")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("\t=1", "'\t'=1")]
    [InlineData("\ttext", "'\ttext")]
    [InlineData("  =1", "'  =1")]
    [InlineData("\u00A0\u200B=1", "'\u00A0\u200B=1")]
    [InlineData("\r\n=1", "\n'=1")]
    [InlineData("＝1", "'＝1")]
    [InlineData("\"=1\"", "'\"\"=1\"\"")]
    // Where the lines are cut at another sign than here, the second half is a cell of its own.
    [InlineData("a,=cmd|'/c calc'!A1", "a,'=cmd|'/c calc'!A1")]
    [InlineData("a; \"=1\"", "a;' \"\"=1\"\"")]
    [InlineData("a,-1+cmd|'/c calc'!A1", "a,'-1+cmd|'/c calc'!A1")]
    [InlineData("a,-", "a,'-")]
    public void Text_BecomesNoFormulaInExcel(string text, string expected)
    {
        // Act & Assert
        CsvOf(text).Should().Be($"\"{expected}\"");
    }

    [Theory]
    [InlineData("rundll32.exe \"C:\\a.dll\",-102 \"%1\" -x = @", false)]
    [InlineData(@"C:\a.dll,-102", true)]
    [InlineData("\"C:\\a.dll,-102\",+5;-7", true)]
    [InlineData("7-Zip", true)]
    [InlineData("C++ = @home", true)]
    [InlineData("a,=1", false)]
    [InlineData(@"HKCU\Software\Classes\Directory\shellex\-ContextMenuHandlers", true)]
    public void Command_StaysAsItIs_WhereNoFormulaCanBe(string text, bool isSame)
    {
        // Act & Assert
        (CsvOf(text) == $"\"{text.Replace("\"", "\"\"", StringComparison.Ordinal)}\"").Should().Be(isSame);
    }

    [Theory]
    [InlineData(",", ",")]
    [InlineData(";", ";")]
    [InlineData("", ",")]
    [InlineData("\"", ",")]
    [InlineData("\n", ",")]
    [InlineData("a", ",")]
    [InlineData("; ", ",")]
    public void Separator_IsThatOfWindows_UnlessItCouldBeInEveryText(string separator, string expected)
    {
        // Act & Assert
        new MenuList("", "", ["a", "b"], []).ToCsv(separator).Should().Be($"\"a\"{expected}\"b\"\r\n");
    }

    [Fact]
    public void Text_ThatNoCellHolds_IsCutInCsvAlone()
    {
        // Arrange
        var list = new MenuList("", "", [new string('x', 40_000)], []);

        // Act & Assert
        list.ToCsv(",").Length.Should().BeInRange(32_000, MostInACell);
        list.ToHtml("en").Should().Contain(new string('x', 40_000));
    }

    [Theory]
    [InlineData(",=")] // gets an apostrophe each time
    [InlineData("\"")] // is doubled
    public void Line_FitsIntoOneCell_WhateverIsPutIntoIt(string text)
    {
        // Arrange
        var evil = string.Concat(Enumerable.Repeat(text, 800)) + new string('x', 27_000) + string.Concat(Enumerable.Repeat(text, 2000));

        // Act
        var line = new MenuList("", "", ["Name", evil, "Starts", evil], []).ToCsv(";");

        // Assert
        line.Length.Should().BeInRange(31_000, MostInACell, "with another separator than Excel looks for, all of it is one cell");
        line.Should().StartWith("\"Name\";\"").And.Contain("…\";\"Starts\";\"").And.EndWith("…\"\r\n");
    }

    [Theory]
    [InlineData("x")]
    [InlineData("xx")]
    public void QuotationMark_IsNotCutInHalf_WhereverTheTextIsCut(string start)
    {
        // Act & Assert
        CsvOf(start + new string('"', 40_000)).Should().EndWith("…\"").And.Subject.Count(letter => letter is '"').Should().Match(count => count % 2 == 0, "one that is left alone would end the cell");
    }

    [Fact]
    public void Page_ShowsWhatPrograms_CallTheirItems_AndRunsNothingOfIt()
    {
        // Arrange
        const string evil = "</td></table><script>alert(1)</script><img src=x onerror='alert(2)'> & \"quoted\"\0\u0007";
        var list = new MenuList(evil, evil, [evil, "App"], [new MenuListPart(evil, [[evil, "Зошит"], ["one\r\ntwo", ""]])]);

        // Act
        var html = list.ToHtml("en\"><script>");

        // Assert
        html.Should().StartWith("<!DOCTYPE html>").And.NotContain("<script").And.NotContain("<img").And.NotContain("\0");
        var page = XDocument.Parse(html.Replace("<meta charset=\"utf-8\">", "", StringComparison.Ordinal).Replace("'unsafe-inline'\">", "'unsafe-inline'\"/>", StringComparison.Ordinal));
        page.Descendants("td").Select(cell => cell.Value).Should().Equal(evil.Replace('\0', '\uFFFD').Replace('\u0007', '\uFFFD'), "Зошит", "one\ntwo", "");
        page.Descendants("th").Should().HaveCount(3);
        page.Descendants().Attributes().Select(attribute => attribute.Name.LocalName).Distinct().Should().BeEquivalentTo("lang", "http-equiv", "content", "scope", "colspan");
        page.Descendants("meta").Single().Attribute("content")!.Value.Should().StartWith("default-src 'none'");
    }

    /// <summary>The only cell of a table, with its quotation marks.</summary>
    private static string CsvOf(string text) => new MenuList("", "", [text], []).ToCsv(";")[..^2];
}
