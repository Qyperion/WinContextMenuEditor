using AwesomeAssertions;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Commands;

/// <summary>What is stored for a command. That programs then get what was meant is checked with a real one, in the integration
/// tests.</summary>
public class CommandLineTests
{
    private const string Program = @"C:\Мої програми\tool.exe";

    [Theory]
    [InlineData("", "\"{0}\"")]
    [InlineData("  --open \"%V\" ", "\"{0}\" --open \"%V\"")]
    [InlineData("50% 7%% %V% %q", "\"{0}\" 50%% 7%% %V%% %%q")]
    [InlineData("\"https://x/%D0%9C%D0%BE\"", "\"{0}\" \"https://x/%%D0%%9C%%D0%%BE\"")] // what only looks like a variable would become the path
    [InlineData("%%SystemRoot%% %%FileName%%", "\"{0}\" %%%*SystemRoot%% %%FileName%%")] // and one that is not meant would be filled in
    [InlineData("\"%1\" \"%W\"", "\"{0}\" \"%1\" \"%W\\.\"")]
    [InlineData("\"%W\\x\" %W", "\"{0}\" \"%W\\x\" %W")]
    public void Arguments_AreStoredForFiles(string arguments, string stored)
    {
        // Act
        var value = new CommandLine(Program, arguments).For(MenuPlace.AllFiles);

        // Assert
        value.Should().Be(RegistryValue.OfText(string.Format(null, stored, Program)));
    }

    [Theory]
    [InlineData("\"%V\" x", "\"%V\\.\" x")]
    [InlineData("\"--in=%l\"", "\"--in=%l\\.\"")]
    [InlineData("-c \"cd \\\"%V\\\"\"", "-c \"cd \\\"%V\\.\\\"\"")]
    [InlineData("\"%V.\"", "\"%V.\"")]
    [InlineData("%V", "%V")]
    [InlineData("'%V' \"x\"", "'%V' \"x\"")]
    public void PathOfADrive_DoesNotSwallowTheQuotationMark(string arguments, string stored)
    {
        // Act
        var value = new CommandLine("tool.exe", arguments).For(MenuPlace.Drive);

        // Assert
        value.Text.Should().Be($"\"tool.exe\" {stored}");
        CommandLine.Parse(value.Text!).Arguments.Should().Be(arguments, "the user is shown what they wrote");
    }

    [Theory]
    [InlineData("\"%1\"", "\"%V\\.\"")]
    [InlineData("\"%L\\x\" %d %*", "\"%V\\x\" %V %*")]
    public void PathInTheBackground_IsTheOneWindowsGivesThere(string arguments, string stored)
    {
        // Act
        var value = new CommandLine("tool.exe", arguments).For(MenuPlace.DirectoryBackground);

        // Assert
        value.Text.Should().Be($"\"tool.exe\" {stored}");
    }

    [Theory]
    [InlineData(@"%ProgramFiles%\tool.exe", "", true)]
    [InlineData("tool.exe", "%ProgramFiles(x86)%", true)]
    [InlineData("tool.exe", "\"%1\" \"%V\" 100%", false)]
    [InlineData("tool.exe", "%%SystemRoot%% https://x/%D0%9C%D0", false)]
    [InlineData(@"C:\100% тека\tool.exe", "", false)]
    public void Variables_MakeTheValueExpandable(string program, string arguments, bool isExpandable)
    {
        // Act
        var value = new CommandLine(program, arguments).For(MenuPlace.AllFiles);

        // Assert
        value.Type.Should().Be(isExpandable ? RegistryValueType.ExpandableText : RegistryValueType.Text);
        value.Text.Should().StartWith($"\"{program}\"", "Windows looks for the program before it reads the percent signs");
    }

    [Theory]
    [InlineData(@"C:\100% o'clock\tool.exe", "\"%V\" 50%")]
    [InlineData(@"%ProgramFiles%\tool.exe", "")]
    public void CommandOfAnAdministrator_IsReadBack(string program, string arguments)
    {
        // Arrange
        var line = new CommandLine(program, arguments, AsAdministrator: true);

        // Act
        var stored = line.For(MenuPlace.Directory);

        // Assert
        stored.Type.Should().Be(RegistryValueType.ExpandableText);
        stored.Text.Should().Contain(".Verb='RunAs'").And.EndWith($"#: A0 |\"{program.Replace("% ", "%% ", StringComparison.Ordinal)}\"{(arguments.Length > 0 ? " \"%V\" 50%%" : "")}");
        CommandLine.Parse(stored.Text!).Should().Be(line with { Arguments = arguments.Replace("50%", "50%%", StringComparison.Ordinal) });
    }

    /// <summary>What is in menus already is read like what is written now.</summary>
    [Theory]
    [InlineData(
        @"""$l=[Environment]::CommandLine;$l=$l.Substring($l.IndexOf(' #'+': ')+5);$q=$l.IndexOf([char]34);Start-Process -Verb RunAs $l.Substring(0,$q) (' '+$l.Substring($q+1))"" #: "
        + "\"C:\\100%% x\\tool.exe\" \"%V\" 50%%",
        "\"%V\" 50%%", true, CommandWindow.Usual)]
    [InlineData(
        @"""$l=[Environment]::CommandLine;$l=$l.Substring($l.IndexOf(' #'+': ')+4);$b=$l.IndexOf('|');$p=$l.Substring(3,$b-3);$f=$l.Substring($b+2);$q=$f.IndexOf([char]34);"
        + @"$n=[IO.Path]::GetFileName($p.TrimEnd('\'));$e='';if(!$n-and$p){$n=$p.Substring(0,1)};if(![IO.Directory]::Exists($p)){$e=[IO.Path]::GetExtension($n)};"
        + @"$a=$f.Substring($q+1).Replace('<:n>',$n).Replace('<:b>',$n.Substring(0,$n.Length-$e.Length)).Replace('<:e>',$e);"
        + @"$s=@{FilePath=$f.Substring(0,$q);WindowStyle=[int]$l.Substring(1,1)};if($a.Trim()){$s.ArgumentList=' '+$a};if($l[0]-eq'A'){$s.Verb='RunAs'};Start-Process @s"" #: "
        + "-2 %V|\"C:\\100%% x\\tool.exe\" \"<:b>.zip\"",
        "\"%BaseName%.zip\"", false, CommandWindow.Minimized)]
    public void LineOfAnEarlierVersion_IsReadBack(string stored, string arguments, bool asAdministrator, CommandWindow window) =>
        CommandLine.Parse(@"""%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"" -NoProfile -NonInteractive -WindowStyle Hidden -Command " + stored)
            .Should().Be(new CommandLine(@"C:\100% x\tool.exe", arguments, asAdministrator, window));

    /// <summary>All that PowerShell is needed for, in every combination, is read back from the line.</summary>
    [Fact]
    public void CommandPowerShellStarts_IsReadBack()
    {
        // Arrange
        var lines =
            from program in new[] { @"C:\100% o'clock\tool.exe", @"%ProgramFiles%\tool.exe", "https://example.com/?q=%E2%82%AC", "https://example.com/?q=%TEMP%", @"C:\Мої файли\", @"C:\%D0%\notes.txt", @"shell:AppsFolder\Some.App_8wekyb3d8bbwe!App" }
            from arguments in new[] { "", "\"%V\" x", "%%TEMP%% %TEMP% %%D0%%", "\"--out=%W\\%BaseName%.zip\" \"%V\"", "\"%FileName%\" \"%Extension%\"" }
            from asAdministrator in new[] { false, true }
            from window in Enum.GetValues<CommandWindow>()
            select new CommandLine(program, arguments, asAdministrator, window);

        foreach (var line in lines)
        {
            foreach (var place in new[] { MenuPlace.AllFiles, MenuPlace.Drive, null })
            {
                // Act
                var stored = line.For(place);

                // Assert
                CommandLine.Parse(stored.Text!).Should().Be(place is null ? line with { AsAdministrator = false, Window = CommandWindow.Usual } : line, "of {0}", stored.Text);
            }
        }
    }

    [Theory]
    [InlineData("tool.exe", "\"%V\"", false)]
    [InlineData("tool.EXE", "\"%V\"", false)]
    [InlineData("tool", "", false)]
    [InlineData("tool.exe", "\"%BaseName%\"", true)]
    [InlineData("tool.exe", "\"%basename%\"", true)]
    [InlineData("tool.exe", "%%BaseName%%", false)]
    [InlineData("tool.exe", "\"%V_%FileName%\"", true)]
    [InlineData("notes.txt", "", true)]
    [InlineData(@"C:\folder\", "", true)]
    [InlineData("ms-settings:display", "", true)]
    public void PowerShell_IsAskedOnlyForWhatWindowsCannotDo(string program, string arguments, bool isAsked) =>
        new CommandLine(program, arguments).For(MenuPlace.AllFiles).Text!.Contains("powershell.exe", StringComparison.Ordinal).Should().Be(isAsked);

    [Fact]
    public void PowerShellThatHidesItself_IsNotStartedByAnotherOne()
    {
        // Arrange
        var line = new CommandLine("powershell.exe", "-WindowStyle Hidden -File x.ps1", Window: CommandWindow.Hidden);

        // Act
        var stored = line.For(MenuPlace.AllFiles);

        // Assert
        stored.Text.Should().Be("\"powershell.exe\" -WindowStyle Hidden -File x.ps1");
        CommandLine.Parse(stored.Text!).Should().Be(line);
    }

    [Theory]
    [InlineData("\"C:\\Tools\\tool.exe\" \"%1\"", @"C:\Tools\tool.exe", "\"%1\"")]
    [InlineData("\"C:\\Tools\\tool.exe\"%1", @"C:\Tools\tool.exe", "%1")]
    [InlineData("C:\\My Tools\\tool.exe /x  %1", @"C:\My Tools\tool.exe", "/x  %1")]
    [InlineData("C:\\Gone Tools\\tool.exe %1", @"C:\Gone", "Tools\\tool.exe %1")]
    [InlineData("tool", "tool", "")]
    [InlineData("\"C:\\Tools", @"C:\Tools", "")]
    [InlineData("", "", "")]
    public void StoredCommand_IsReadInParts(string stored, string program, string arguments)
    {
        // Arrange
        var files = new FakeSystem().WithFile(@"C:\My Tools\tool.exe");

        // Act
        var line = CommandLine.Parse(stored, files);

        // Assert
        line.Should().Be(new CommandLine(program, arguments));
    }
}
