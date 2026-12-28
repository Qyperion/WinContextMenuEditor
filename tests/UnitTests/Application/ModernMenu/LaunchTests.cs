using AwesomeAssertions;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Domain;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.ModernMenu;

public class LaunchTests
{
    [Theory]
    [InlineData("\"%V\"", "\"C:\\a b.txt\" \"D:\\c.txt\"")]
    [InlineData("--in=\"%V\" -x \"%W\"", "--in=\"C:\\a b.txt\" --in=\"D:\\c.txt\" -x \"C:\\\\\"")]
    [InlineData("\"two words %V\" end", "\"two words C:\\a b.txt\" \"two words D:\\c.txt\" end")]
    [InlineData("a   b", "a b")]
    [InlineData("\\\"%V x", "\\\"C:\\a b.txt \\\"D:\\c.txt x")]
    [InlineData("", "")]
    public void Together_TheArgumentWithThePath_ComesOnceForEachItem(string arguments, string expected)
    {
        // Act
        var launches = Launch.Of(SettingsFor(arguments, SelectionLimit.Together), Files(@"C:\a b.txt", @"D:\c.txt"));

        // Assert
        launches.Should().ContainSingle().Which.Arguments.Should().Be(expected);
    }

    [Theory]
    [InlineData("\"%V\"", ";", "\"C:\\a b.txt;D:\\c.txt\"")]
    [InlineData("--in \"%V\" -x", "\" \"", "--in \"C:\\a b.txt\" \"D:\\c.txt\" -x")]
    [InlineData("\"%W\\%BaseName%.zip\" \"%V\"", "", "\"C:\\\\a b.zip\" \"C:\\a b.txt\" \"D:\\c.txt\"")]
    [InlineData("\"%FileName%=%V\"", "", "\"a b.txt=C:\\a b.txt\" \"c.txt=D:\\c.txt\"")]
    [InlineData("\"%extension%\"", "|", "\".txt\"")]
    public void Together_PathsMayBePutTogether_AndNamesAloneAreThoseOfTheFirst(string arguments, string separator, string expected)
    {
        // Arrange
        var settings = SettingsFor(arguments, SelectionLimit.Together) with { Modern = new ModernSettings { Separator = separator } };

        // Act
        var launches = Launch.Of(settings, Files(@"C:\a b.txt", @"D:\c.txt"));

        // Assert
        launches.Should().ContainSingle().Which.Arguments.Should().Be(expected);
    }

    [Theory]
    [InlineData(@"\\nas\photos", @"Directory\Background", "photos|photos|")]
    [InlineData(@"\\nas\photos\", "Directory", "photos|photos|")]
    [InlineData(@"\\nas\photos.old\a.b.txt", "*", "a.b.txt|a.b|.txt")]
    [InlineData(@"C:\", "Drive", "C|C|")]
    [InlineData(@"C:\Version 1.5", "Directory", "Version 1.5|Version 1.5|")]
    public void PartsOfAName_AreThoseTheClassicMenuGives(string path, string place, string expected)
    {
        // Act
        var launch = Launch.Of(SettingsFor("%FileName%|%BaseName%|%Extension%", SelectionLimit.Fifteen), new Selection([new SelectedItem(path, new MenuPlace(place))], Count: 1)).Single();

        // Assert
        launch.Arguments.Should().Be(expected);
    }

    /// <summary>Of the two percent signs in <c>%V_%</c> the second belongs to what comes after it, unless there is such a variable.</summary>
    [Theory]
    [InlineData("%V_%SystemRoot%.bak", @"C:\a.txt_{0}.bak")]
    [InlineData("%l_%%random%%.bak", @"C:\a.txt_%random%.bak")]
    [InlineData("%V_%FileName%", @"C:\a.txt_a.txt")]
    [InlineData("%V_%1", @"C:\a.txt_C:\a.txt")]
    [InlineData("%Off%SystemRoot%", "%Off{0}")]
    [InlineData("%SystemRoot%%V", @"{0}C:\a.txt")]
    [InlineData("%V_none% x", "%V_none% x")]
    [InlineData("https://x/a%20b%2Fc/%F0%9F%98%80/%D0%9C%D1%8F", "https://x/a%20b%2Fc/%F0%9F%98%80/%D0%9C%D1%8F")]
    [InlineData("\"https://x/?q=%BaseName%%20%1\" %2", "\"https://x/?q=a%20C:\\a.txt\" ")]
    public void VariableNobodyKnows_TakesNoSignFromWhatComesAfterIt(string arguments, string expected)
    {
        // Act
        var launch = Launch.Of(SettingsFor(arguments, SelectionLimit.None), Files(@"C:\a.txt")).Single();

        // Assert
        launch.Arguments.Should().Be(string.Format(null, expected, Environment.GetEnvironmentVariable("SystemRoot")));
    }

    [Fact]
    public void Together_DrivesBetweenQuotationMarks_StayApart()
    {
        // Arrange
        var settings = SettingsFor("\"%V\"", SelectionLimit.Together) with { Modern = new ModernSettings { Separator = "\" \"" } };

        // Act
        var launch = Launch.Of(settings, new Selection([new SelectedItem(@"C:\", MenuPlace.Drive), new SelectedItem(@"D:\", MenuPlace.Drive)], Count: 2)).Single();

        // Assert
        StartPreview.Split(launch.Arguments).Should().Equal(@"C:\", @"D:\");
    }

    [Theory]
    [InlineData(SelectionLimit.Together, 1, "one \"C:\\0.txt\"")]
    [InlineData(SelectionLimit.Together, 2, "all \"C:\\0.txt\" \"C:\\1.txt\"")]
    [InlineData(SelectionLimit.None, 2, "one \"C:\\0.txt\"|one \"C:\\1.txt\"")]
    public void SeveralItems_MayHaveArgumentsOfTheirOwn(SelectionLimit limit, int count, string expected)
    {
        // Arrange
        var settings = SettingsFor("one \"%V\"", limit) with { Modern = new ModernSettings { ArgumentsForSeveral = " all \"%V\" " } };

        // Act
        var launches = Launch.Of(settings, Files([.. Enumerable.Range(0, count).Select(index => $@"C:\{index}.txt")]));

        // Assert
        string.Join('|', launches.Select(launch => launch.Arguments)).Should().Be(expected);
    }

    [Theory]
    [InlineData("https://example.com/a%20b?q=%E2%82%AC", "https://example.com/a%20b?q=%E2%82%AC")]
    [InlineData(@"%NoSuchVariable%\notes.txt", @"%NoSuchVariable%\notes.txt")]
    public void LaunchCarries_TheWindowAndTheRights_AndLeavesALinkAsItIs(string program, string expected)
    {
        // Act
        var launch = Launch.Of(new CommandSettings { Line = new CommandLine(program, "", AsAdministrator: true, CommandWindow.Maximized) }, Files(@"C:\a.txt")).Single();

        // Assert
        (launch.Program, launch.Window, launch.AsAdministrator).Should().Be((expected, CommandWindow.Maximized, true));
    }

    [Fact]
    public void Together_MorePathsThanALineTakes_AreGivenToSeveralPrograms()
    {
        // Arrange
        var paths = Enumerable.Range(0, 900).Select(index => $@"C:\{new string('x', 90)}\{index}.txt").ToArray();

        // Act
        var launches = Launch.Of(SettingsFor("\"%V\"", SelectionLimit.Together), Files(paths)).ToList();

        // Assert
        launches.Should().HaveCountGreaterThan(2).And.HaveCountLessThan(6).And.AllSatisfy(launch => launch.Arguments.Length.Should().BeLessThanOrEqualTo(32000));
        string.Join(' ', launches.Select(launch => launch.Arguments)).Should().Be(string.Join(' ', paths.Select(path => $"\"{path}\"")));
    }

    [Theory]
    [InlineData(CommandWindow.Usual, false, SelectionLimit.Fifteen)]
    [InlineData(CommandWindow.Usual, true, SelectionLimit.Fifteen)]
    [InlineData(CommandWindow.Minimized, false, SelectionLimit.One)]
    [InlineData(CommandWindow.Maximized, true, SelectionLimit.None)]
    [InlineData(CommandWindow.Hidden, false, SelectionLimit.Together)]
    [InlineData(CommandWindow.Hidden, true, SelectionLimit.Together)]
    public void EachProgram_GetsTheWindowAndTheRightsTheUserSaid(CommandWindow window, bool asAdministrator, SelectionLimit limit)
    {
        // Arrange
        var settings = SettingsFor("\"%V\"", limit) with { Line = new CommandLine("tool.exe", "\"%V\"", asAdministrator, window) };

        // Act
        var launches = Launch.Of(settings, Files(@"C:\a.txt", @"C:\b.txt")).ToList();

        // Assert
        launches.Should().HaveCount(limit is SelectionLimit.Together ? 1 : 2);
        launches.Should().AllSatisfy(launch => (launch.Program, launch.Window, launch.AsAdministrator).Should().Be(("tool.exe", window, asAdministrator)));
    }

    [Theory]
    [InlineData("", false, @"C:\folder")]
    [InlineData("", true, null)]
    [InlineData("%V", false, @"C:\folder\a.txt")]
    [InlineData("\"%W\\in\"", true, @"C:\folder\in")]
    [InlineData(@"%NoSuchVariable%\100%", false, @"%NoSuchVariable%\100%")]
    public void Program_StartsInTheFolderOfWhatWasClicked_OrWhereTheUserSaid(string folder, bool keepsFolder, string? expected)
    {
        // Arrange
        var settings = SettingsFor("", SelectionLimit.Fifteen) with { KeepsWorkingFolder = keepsFolder, Modern = new ModernSettings { WorkingFolder = folder } };

        // Act
        var launch = Launch.Of(settings, Files(@"C:\folder\a.txt")).Single();

        // Assert
        launch.Folder.Should().Be(expected);
    }

    private static CommandSettings SettingsFor(string arguments, SelectionLimit limit) =>
        new() { Line = new CommandLine("tool.exe", arguments), SelectionLimit = limit };

    private static Selection Files(params string[] paths) => new([.. paths.Select(path => new SelectedItem(path, MenuPlace.AllFiles))], paths.Length);
}
