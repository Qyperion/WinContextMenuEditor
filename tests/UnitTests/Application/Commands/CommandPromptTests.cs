using AwesomeAssertions;

using System.Diagnostics;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Commands;

/// <summary>What is given to cmd. That nothing of a name is run is tried with the real one, in the integration tests.</summary>
public class CommandPromptTests
{
    private const string Cmd = @"%SystemRoot%\System32\cmd.exe";

    [Theory]
    [InlineData("/k pushd \"%V\"", "/s /k \"pushd \"%V\"\"")]
    [InlineData("/k pushd %V", "/s /k \"pushd \"%V\"\"")]
    [InlineData("/D /c copy \"%1\" \"%W\\old\" & pause", "/D /s /c \"copy \"%1\" \"%W\\old\" & pause\"")]
    [InlineData("/s /k pushd \"%1\"", "/s /k \"pushd \"%1\"\"")]
    [InlineData("/s /k \"cd /d \"%1\"\"", "/s /k \"cd /d \"%1\"\"")]
    [InlineData("/c \"cd /d \"%1\"\"", "/s /c \"cd /d \"%1\"\"")]
    [InlineData("/c \"cd /d %1\"", "/s /c \"cd /d \"%1\"\"")]
    [InlineData("/c \"\"C:\\my tool.bat\" \"%1\"\"", "/s /c \"\"C:\\my tool.bat\" \"%1\"\"")]
    [InlineData("/c \"C:\\my tool.bat\" \"%1\"", "/s /c \"\"C:\\my tool.bat\" \"%1\"\"")]
    [InlineData("/c \"%1\"", "/s /c \"\"%1\"\"")]
    // cmd takes away the first mark and the last, and what is between them may have marks of its own beside a path without any.
    [InlineData("/k \"cd /d %V && \"C:\\my tools\\env.bat\"\"", "/s /k \"cd /d \"%V\" && \"C:\\my tools\\env.bat\"\"")]
    [InlineData("/c \"\"C:\\a b\\x.exe\" %V\"", "/s /c \"\"C:\\a b\\x.exe\" \"%V\"\"")]
    [InlineData("/c \"\"C:\\a b\\x.exe\" --x=%V --y\"", "/s /c \"\"C:\\a b\\x.exe\" --x=\"%V\" --y\"")]
    [InlineData("/c \"tool.exe --x=\"%V\" -y\"", "/s /c \"tool.exe --x=\"%V\" -y\"")]
    [InlineData("/c \"C:\\tools\\x.exe %V\"", "/s /c \"C:\\tools\\x.exe \"%V\"\"")]
    [InlineData("/c \"C:\\a b\\x.exe\" --dir=\"%V\"", "/s /c \"\"C:\\a b\\x.exe\" --dir=\"%V\"\"")]
    [InlineData("/c \"C:\\my tools\\%FileName%\"", "/s /c \"\"C:\\my tools\\<:n>\"\"")]
    [InlineData("/c \"%V --x\"", "/s /c \"\"%V\" --x\"")]
    [InlineData("/k \"%V & exit\"", "/s /k \"\"%V\" & exit\"")]
    [InlineData("/c \"%V;b\"", "/s /c \"\"%V\";b\"")]
    [InlineData("/c \"for %%x in (*) do run.bat %%x\"", "/c \"for %%x in (*) do run.bat %%x\"")]
    [InlineData("/c \"%V&pause\"", "/s /c \"\"%V\"&pause\"")]
    [InlineData("/c \"%V\\run.bat a\" b", "/s /c \"\"%V\\run.bat\" a b\"")]
    [InlineData("/c \"%V\\run.bat\" a", "/s /c \"\"%V\\run.bat\" a\"")]
    [InlineData("/c \"%W\\my tools\\x.exe\" %V", "/s /c \"\"%W\\my tools\\x.exe\" \"%V\"\"")]
    [InlineData("/c \"cd /d %V\" & tool.exe", "/s /c \"cd /d \"%V\" & tool.exe\"")]
    [InlineData("/c \"C:\\tools\\x.exe --x=%V -y\"", "/s /c \"C:\\tools\\x.exe --x=\"%V\" -y\"")]
    [InlineData("/c \"C:\\tools\\x.exe /x:\"%V\"\"", "/s /c \"C:\\tools\\x.exe /x:\"%V\"\"")]
    [InlineData("/c \"C:\\R & D (new)\\x.exe\" %V", "/s /c \"\"C:\\R & D (new)\\x.exe\" \"%V\"\"")] // cmd itself would look for "C:\R"
    [InlineData("/c \"(\"%BaseName%\" )\"", "/s /c \"(\"<:b>\" )\"")]
    // A program is often written without its extension, and its path looks like one of a program all the same.
    [InlineData("/c \"C:\\tools\\ffmpeg -i \"%V\" \"%V.mp3\"\"", "/s /c \"C:\\tools\\ffmpeg -i \"%V\" \"%V.mp3\"\"")]
    [InlineData("/s /c \"C:\\tools\\ffmpeg -i \"%V\" \"%V.mp3\"\"", "/s /c \"C:\\tools\\ffmpeg -i \"%V\" \"%V.mp3\"\"")]
    [InlineData("/k \"C:\\tools\\python \"%V\"\"", "/s /k \"C:\\tools\\python \"%V\"\"")]
    [InlineData("/c \"%SystemRoot%\\System32\\attrib +h \"%V\" & echo done\"", "/s /c \"%SystemRoot%\\System32\\attrib +h \"%V\" & echo done\"")]
    [InlineData("/c \"C:\\tools\\find \" \" \"%V\"\"", "/s /c \"C:\\tools\\find \" \" \"%V\"\"")]
    [InlineData("/c \"explorer/select,%V\"", "/s /c \"explorer/select,\"%V\"\"")]
    [InlineData("/k \"cd/d\"%V\"\"", "/s /k \"cd/d\"%V\"\"")]
    [InlineData("/c \"explorer/select,\"%V\"\"", "/s /c \"explorer/select,\"%V\"\"")]
    [InlineData("/c \"C:\\tools\\7z x D:\\in\\%FileName%\"", "/s /c \"C:\\tools\\7z x \"D:\\in\\<:n>\"\"")]
    [InlineData("/c \"C:\\my tools\\python\" \"%V\"", "/s /c \"\"C:\\my tools\\python\" \"%V\"\"")]
    // What directly follows a path is a part of it.
    [InlineData("/c type %V\\sub.txt", "/s /c \"type \"%V\\sub.txt\"\"")]
    [InlineData("/c copy %V %W\\%BaseName%.bak", "/s /c \"copy \"%V\" \"%W\\<:b>.bak\"\"")]
    [InlineData("/c copy %V+%V,b", "/s /c \"copy \"%V\"+\"%V\",b\"")]
    [InlineData("/c tool.exe %BaseName%%Extension%", "/s /c \"tool.exe \"<:b><:e>\"\"")]
    [InlineData("/c tool.exe %V\\ b", "/s /c \"tool.exe \"%V\"\\ b\"")] // to a program \" would be a mark
    [InlineData("/c dir %V\\ /b", "/s /c \"dir \"%V\\\" /b\"")]
    [InlineData("/c tool.exe \"a b\"%V\"c d\"", "/s /c \"tool.exe \"a b%Vc d\"\"")]
    [InlineData("/c 7z a D:\\out\\%BaseName%.zip %V", "/s /c \"7z a \"D:\\out\\<:b>.zip\" \"%V\"\"")] // and to it C:\out\" as well
    [InlineData("/c tool.exe --out=D:\\out\\%BaseName% -xD:\\%FileName%", "/s /c \"tool.exe --out=\"D:\\out\\<:b>\" \"-xD:\\<:n>\"\"")]
    [InlineData("/c tool.exe \"D:\\my out\"\\%FileName%", "/s /c \"tool.exe \"D:\\my out\\<:n>\"\"")]
    [InlineData("/k cd\\%BaseName%", "/s /k \"cd\"\\<:b>\"\"")]
    [InlineData("/c tool.exe ^%V", "/s /c \"tool.exe \"%V\"\"")]
    [InlineData("/c if exist %V\\nul tool.exe", "/s /c \"if exist \"%V\\\" tool.exe\"")] // between marks there is no "nul" in a folder
    [InlineData("/c if exist \"%V\\nul\" tool.exe", "/s /c \"if exist \"%V\\nul\" tool.exe\"")]
    // Between marks "for /f" takes the path itself for the text, but for this option.
    [InlineData("/c for /f \"delims=\" %%x in (%V) do echo %%x", "/s /c \"for /f \"usebackq delims=\" %%x in (\"%V\") do echo %%x\"")]
    [InlineData("/c for /F %%x in ( %W\\%FileName% ) do echo %%x", "/s /c \"for /F \"usebackq\" %%x in ( \"%W\\<:n>\" ) do echo %%x\"")]
    [InlineData("/c for /f \"usebackq\" %%x in (%V) do echo %%x", "/s /c \"for /f \"usebackq\" %%x in (\"%V\") do echo %%x\"")]
    [InlineData("/c for /f \"delims=\" %%x in (\"%V\") do echo %%x", "/s /c \"for /f \"delims=\" %%x in (\"%V\") do echo %%x\"")]
    [InlineData("/c for %%x in (%V) do echo %%x", "/s /c \"for %%x in (\"%V\") do echo %%x\"")]
    // The first thing between marks is a title for "start".
    [InlineData("/c start %V", "/s /c \"start \"\" \"%V\"\"")]
    [InlineData("/c start /b /d %W %V", "/s /c \"start /b /d \"%W\" \"\" \"%V\"\"")]
    [InlineData("/c START/MIN %V", "/s /c \"START/MIN \"\" \"%V\"\"")]
    [InlineData("/c if exist %V start %V", "/s /c \"if exist \"%V\" start \"\" \"%V\"\"")]
    [InlineData("/c cd /d %W & @start %V", "/s /c \"cd /d \"%W\" & @start \"\" \"%V\"\"")]
    [InlineData("/c start /b D:\\out\\%BaseName%.exe %V", "/s /c \"start /b \"\" \"D:\\out\\<:b>.exe\" \"%V\"\"")]
    [InlineData("/c start \"\" %V", "/s /c \"start \"\" \"%V\"\"")]
    [InlineData("/c start \"My title\" /wait %V", "/s /c \"start \"My title\" /wait \"%V\"\"")]
    [InlineData("/c start notepad %V", "/s /c \"start notepad \"%V\"\"")]
    [InlineData("/c net start %V", "/s /c \"net start \"%V\"\"")]
    [InlineData("/c echo \"& start \" %V", "/s /c \"echo \"& start \" \"%V\"\"")]
    [InlineData("/v:on/cecho %1", "/v:on/s /c \"echo \"%1\"\"")]
    [InlineData("/c echo %V_%V", "/s /c \"echo \"%V_%V\"\"")]
    [InlineData("/c taskkill /im x & start y", "/c taskkill /im x & start y")] // nothing comes from a name
    [InlineData("/c \"echo\" \"x\"", "/c \"echo\" \"x\"")]
    [InlineData("\"%V\"", "\"%V\"")] // cmd runs nothing of it
    public void Paths_StandBetweenMarks_InWhateverWayTheUserWroteThem(string arguments, string stored)
    {
        // Act
        var line = new CommandLine(Cmd, arguments).For(MenuPlace.AllFiles);

        // Assert
        CommandLine.WithoutStarter(line.Text!).Should().Be($"\"{Cmd}\" {stored}");
        line.Text!.Contains("powershell.exe", StringComparison.Ordinal).Should().Be(CommandTokens.HasName(arguments), "the rest Windows alone can do");
    }

    /// <summary>To a program a backslash before a mark has to be doubled, and by such a path cmd itself finds nothing.</summary>
    [Theory]
    [InlineData("/c dir %V", "/s /c \"dir \"C:\\\"\"", "/s /c \"dir \"%V\"\"")]
    [InlineData("/k pushd \"%V\"", "/s /k \"pushd \"C:\\\"\"", "/s /k \"pushd \"%V\"\"")]
    [InlineData("/c cd /d %V & tool.exe %V", "/s /c \"cd /d \"C:\\\" & tool.exe \"C:\\\\\"\"", "/s /c \"cd /d \"%V\" & tool.exe \"%V\\.\"\"")]
    [InlineData("/c start %V", "/s /c \"start \"\" \"C:\\\"\"", "/s /c \"start \"\" \"%V\"\"")]
    [InlineData("/c start /d %V tool.exe \"%V\"", "/s /c \"start /d \"C:\\\" tool.exe \"C:\\\\\"\"", "/s /c \"start /d \"%V\" tool.exe \"%V\\.\"\"")]
    [InlineData("/c for /f %%x in ('dir /b %V') do echo %%x", "/s /c \"for /f %x in ('dir /b \"C:\\\"') do echo %x\"", "/s /c \"for /f %%x in ('dir /b \"%V\"') do echo %%x\"")]
    [InlineData("/c for /r %V %%x in (*.txt) do echo %%x", "/s /c \"for /r \"C:\\\" %x in (*.txt) do echo %x\"", "/s /c \"for /r \"%V\" %%x in (*.txt) do echo %%x\"")]
    [InlineData("/c type.exe %V", "/s /c \"type.exe \"C:\\\\\"\"", "/s /c \"type.exe \"%V\\.\"\"")]
    [InlineData("/c call tool.exe %V", "/s /c \"call tool.exe \"C:\\\\\"\"", "/s /c \"call tool.exe \"%V\\.\"\"")]
    [InlineData("/c if exist \"%V\\\" (tool.exe %V) else (type %V)", "/s /c \"if exist \"C:\\\\\" (tool.exe \"C:\\\\\") else (type \"C:\\\")\"", "/s /c \"if exist \"%V\\\" (tool.exe \"%V\\.\") else (type \"%V\")\"")]
    [InlineData("/c \"C:\\a b\\dir.exe\" %V", "/s /c \"\"C:\\a b\\dir.exe\" \"C:\\\\\"\"", "/s /c \"\"C:\\a b\\dir.exe\" \"%V\\.\"\"")]
    [InlineData("/c tool.exe \"%V\\\"", "/s /c \"tool.exe \"C:\\\\\"\"", "/s /c \"tool.exe \"%V\\\"\"")] // it is doubled already
    // One more cmd reads it as this one does.
    [InlineData("/c cmd /c dir %V", "/s /c \"cmd /c dir \"C:\\\"\"", "/s /c \"cmd /c dir \"%V\"\"")]
    [InlineData("/c cmd.exe /v:on/cdir \"%V\"", "/s /c \"cmd.exe /v:on/cdir \"C:\\\"\"", "/s /c \"cmd.exe /v:on/cdir \"%V\"\"")]
    [InlineData("/c cmd /c tool.exe %V", "/s /c \"cmd /c tool.exe \"C:\\\\\"\"", "/s /c \"cmd /c tool.exe \"%V\\.\"\"")]
    [InlineData("/c start cmd /k if exist %V dir %V", "/s /c \"start cmd /k if exist \"C:\\\" dir \"C:\\\"\"", "/s /c \"start cmd /k if exist \"%V\" dir \"%V\"\"")]
    [InlineData("/c cmd /c start %V", "/s /c \"cmd /c start \"\" \"C:\\\"\"", "/s /c \"cmd /c start \"\" \"%V\"\"")]
    public void RootOfADrive_IsWrittenForWhoeverReadsIt(string arguments, string modern, string classic)
    {
        // Act
        var launch = Launch.Of(new CommandSettings { Line = new CommandLine(Cmd, arguments) }, new Selection([new SelectedItem(@"C:\", MenuPlace.Drive)], Count: 1)).Single().AsStarted;
        var stored = new CommandLine(Cmd, arguments).For(MenuPlace.Drive);

        // Assert
        launch.Arguments.Should().Be(modern);
        stored.Text.Should().Be($"\"{Cmd}\" {classic}");
        CommandLine.Parse(stored.Text!).For(MenuPlace.Drive).Should().Be(stored, "it stays so when it is saved again");
    }

    /// <summary>The form is that of this app, and what stands in it is not: somebody else may write it to have the rest pass for arguments.</summary>
    [Theory]
    [InlineData("\"C:\\tools\\good.exe\" & md \"made\"")]
    [InlineData("\"C:\\tools\\good.exe\" x")]
    [InlineData("\"C:\\tools\\run.bat\" & md \"made\"")]
    [InlineData("\"C:\\tools\\run.bat\" \"a\" | evil \"b\"")]
    [InlineData("\"C:\\tools\\run.bat\" > \"C:\\file\"")]
    [InlineData("\"C:\\tools\\run.bat\" \"a\r\nb\"")]
    [InlineData("\"C:\\tools\\run.bat\" \"a")]
    [InlineData("\"C:\\tools\\run.bat\" ^\" & md made & rem \"")] // this mark is a letter like any other
    // cmd fills in a part of its own line, and there is an ampersand in it.
    [InlineData("\"C:\\tools\\run.bat\" \"&\" %CMDCMDLINE:~-45,1% md \"made\"")]
    [InlineData("\"C:\\tools\\run.bat\" \"&\" %%CMDCMDLINE:~-45,1%% md \"made\"")]
    [InlineData("\"C:\\tools\\run.bat\" \"&\" %%C%*MDCMDLINE:~-45,1%% md \"made\"")]
    [InlineData("\"C:\\tools\\run.bat\" \"%%PATHEXT:;=&%%\"")]
    [InlineData("\"C:\\tools\\run.bat\" %%cmdcmdline%% \"& md made\"")]
    // Windows drops a sign that means nothing to it, also of a variable it does not know.
    [InlineData("\"C:\\tools\\run.bat\" %%CMDC%MDLINE%% \"& md made\"")]
    [InlineData("\"C:\\tools\\run.bat\" %%CMDC%MDLIN%E%% \"& md made\"")]
    // A path that Windows fills in has a colon, and so have some variables and "%I". Behind the name of a variable that has cmd put something else in the place of a part.
    [InlineData("\"C:\\tools\\run.bat\" %%ComSpe%V=\"%% & md made & %%ComSpe%V=\"%%")]
    [InlineData("\"C:\\tools\\run.bat\" %%ComSpe%SystemDrive%zzz=\"%% & md made & %%ComSpe%SystemDrive%zzz=\"%%")]
    [InlineData("\"C:\\tools\\run.bat\" %%CMDCMDLINE%I=x%% \"& md made& \"")]
    [InlineData("\"C:\\tools\\run.bat\" %%%*CMDCMDLINE%I=x%% \"& md made& \"")]
    [InlineData("\"C:\\tools\\run.bat\" x%%CMDCMDLINE:^%%y=\"& md made &\"x%%CMDCMDLINE:^%%y=")] // there may be a percent sign in what is looked for
    // It fills in a variable first, whatever stands around it.
    [InlineData("\"C:\\tools\\run.bat\" %%ComSpe%%SystemDrive%%zzz=\"%% & md made & %%ComSpe%%SystemDrive%%zzz=\"%%")]
    // It has nothing for this, and then the mark stands behind the caret.
    [InlineData("\"C:\\tools\\run.bat\" ^%*\" & md made & rem \"")]
    [InlineData("\"C:\\tools\\run.bat\" \"%V\" ^")] // and so does the last mark, once a name has cmd put in the whole line
    // A name may have a percent sign in it, such as "%PATHEXT".
    [InlineData("\"C:\\tools\\run.bat\" \"%V%I=\"%%\"& md made &\"%V%I=\"%%\"")]
    [InlineData("\"C:\\tools\\run.bat\" %V")]
    // What stands directly behind a mark belongs to the path.
    [InlineData("\"C:\\tools\\run.bat\"\\..\\good.exe x")]
    [InlineData("\"C:\\tools\\run.bat\"%*/../good.exe x")]
    public void LineThatRunsMoreThanABatchFile_IsShownAsItIs(string line)
    {
        // Arrange
        var stored = $"\"{Cmd}\" /e:on /v:off /s /c \"{line}\"";
        var system = new FakeSystem().WithFile(Cmd, new FileDetails("Windows", null, null)).WithFile(@"C:\tools\good.exe", new FileDetails("Good", null, null)).WithFile(@"C:\tools\run.bat");
        system.Registry.Add(@"HKCU\Software\Classes\*\shell\Tool\command", ("", RegistryValue.OfText(stored, RegistryValueType.ExpandableText)));

        // Act
        var read = CommandLine.Parse(stored);
        var item = system.ReadCatalog().Items.OfType<ShellVerb>().Single();
        var starts = StartsOf.In(Written(system, stored), system.Shortcuts).ToList();

        // Assert
        CommandLine.WithoutStarter(stored).Should().Be(stored);
        read.Program.Should().Be(Cmd);
        item.Owner.Name.Should().Be("Windows", "cmd runs it, whatever that is");
        starts.Should().ContainSingle().Which.Text.Should().Be(stored);

        static WriteList Written(FakeSystem system, string text)
        {
            var writes = new WriteList(system.Registry);
            writes.Set(new RegistryLocation(Hive.CurrentUser, @"Software\Classes\*\shell\Other\command"), "", RegistryValue.OfText(text, RegistryValueType.ExpandableText));
            return writes;
        }
    }

    /// <summary>When cmd puts its own line in the place of <c>%CMDCMDLINE%</c> in a name, the name comes in it once more. It is between marks there as well only when the
    /// number of those before it is even: cmd counts from the mark that stands before the name in the first place.</summary>
    [Fact]
    public void Name_StaysBetweenMarks_AlsoWhereCmdFillsInItsOwnLine()
    {
        // Arrange
        string[] ofCmd = ["/k pushd \"%V\"", "/c cd /d %V", "/c \"tool\" \"%V\" -x", "/c copy \"%V\" \"%V.bak\"", "/c \"cd /d \"%V\"\"", "/c \"tool %V\"", "/d /k title \"%BaseName%\" & type \"%V\""];
        string[] ofBatch = ["\"%V\"", "%V", "-x \"%V\" \"--out=%W\"", "\"a b\" \"%V\" \"%BaseName%.zip\""];
        var lines =
            from command in ofCmd.Select(arguments => (Program: Cmd, Arguments: arguments)).Concat(ofBatch.Select(arguments => (Program: @"C:\my tools\run.bat", Arguments: arguments)))
            from asAdministrator in new[] { false, true }
            select new CommandLine(command.Program, command.Arguments, asAdministrator);

        foreach (var line in lines)
        {
            // Act
            var launch = Launch.Of(new CommandSettings { Line = line }, new Selection([new SelectedItem(@"C:\NAME.txt", MenuPlace.AllFiles)], Count: 1)).Single().AsStarted;
            var modern = $"\"{launch.Program}\" {launch.Arguments}";
            var classic = CommandLine.WithoutStarter(line.For(MenuPlace.AllFiles).Text!).Replace("%V", "NAME", StringComparison.Ordinal).Replace("%W", "NAME", StringComparison.Ordinal).Replace("<:b>", "NAME", StringComparison.Ordinal);
            // Windows gives a batch file to cmd by itself, with a pair of marks around the whole.
            classic = classic.Contains(@"\cmd.exe""", StringComparison.Ordinal) ? classic : $"cmd.exe /c \"{classic}\"";

            // Assert
            foreach (var text in new[] { modern, classic })
            {
                var names = Enumerable.Range(0, text.Length).Where(index => text.AsSpan(index).StartsWith("NAME")).ToList();
                names.Should().NotBeEmpty("of {0}", text);
                names.Should().AllSatisfy(index => (text[..index].Count(letter => letter is '"') % 2).Should().Be(0, "of {0}", text));
            }
        }
    }

    [Theory]
    [InlineData(@"C:\my tools\run.bat", "\"%V\" 100%% %%OS%% 5%% at C:\\x")]
    [InlineData(Cmd, "/c for /f \"usebackq delims=\" %%x in (\"%V\") do echo %%x")]
    [InlineData(Cmd, "/k pushd \"%V\"")]
    [InlineData("cmd", "/d /c copy \"%V\" \"%W\\%BaseName%.bak\" & pause")]
    [InlineData(@"C:\my tools\100% run.bat", "\"%V\" 50%%")]
    [InlineData(@"%ProgramFiles%\run.CMD", "-x \"%FileName%\"")]
    [InlineData(@"C:\my tools\run.bat", "\"%V\" -resize 50%% --out=\"%TEMP%\\%BaseName%%Extension%\" --quality 80%%")]
    [InlineData(@"C:\run.cmd", "")]
    public void CommandLine_IsReadBackAsTheUserWroteIt(string program, string arguments)
    {
        foreach (var asAdministrator in new[] { false, true })
        {
            foreach (var place in new[] { MenuPlace.AllFiles, MenuPlace.Drive, MenuPlace.DirectoryBackground })
            {
                // Arrange
                var line = new CommandLine(program, arguments, asAdministrator);

                // Act
                var stored = line.For(place);

                // Assert
                CommandLine.Parse(stored.Text!).Should().Be(line, "of {0}", stored.Text);
            }
        }
    }

    [Theory]
    [InlineData("\"C:\\Windows\\System32\\cmd.exe\" /k pushd \"%V\"", "/k pushd \"%V\"")] // as earlier versions wrote it
    [InlineData("cmd.exe /s /k pushd \"%V\"", "/s /k pushd \"%V\"")] // as Windows has it
    [InlineData("cmd.exe /s /c \"echo x\"", "/s /c \"echo x\"")]
    [InlineData("cmd.exe /c \"\"C:\\a b.exe\" \"%1\"\"", "/c \"C:\\a b.exe\" \"%1\"")]
    [InlineData("cmd.exe /k \"cd /d %V && \"C:\\my tools\\env.bat\"\"", "/k cd /d %V && \"C:\\my tools\\env.bat\"")]
    public void WhatIsInTheMenus_IsReadWithoutTheMarksAroundTheWhole(string stored, string arguments) => CommandLine.Parse(stored).Arguments.Should().Be(arguments);

    /// <summary>As an administrator Windows itself gives it to cmd in a way that lets names out of their marks, and one with a percent sign in its path it does not
    /// start at all.</summary>
    [Theory]
    [InlineData(@"C:\my tools\run.bat", false, "%V", "\"C:\\my tools\\run.bat\" \"%V\"")]
    [InlineData(@"%ProgramFiles%\run.bat", false, "", "\"%ProgramFiles%\\run.bat\"")]
    [InlineData(@"C:\100% run.bat", false, "\"%V\"", "\"%SystemRoot%\\System32\\cmd.exe\" /e:on /v:off /s /c \"\"C:\\100%% run.bat\" \"%V\"\"")]
    [InlineData(@"C:\my tools\run.bat", true, "\"%V\"", "…#: A0 |\"%SystemRoot%\\System32\\cmd.exe\" /e:on /v:off /s /c \"\"C:\\my tools\\run.bat\" \"%V\"\"")]
    [InlineData(@"C:\my tools\run.bat", false, "%FileName%", "…#: -0 %V|\"%SystemRoot%\\System32\\cmd.exe\" /e:on /v:off /s /c \"\"C:\\my tools\\run.bat\" \"<:n>\"\"")]
    public void BatchFile_IsGivenToCmdHere_WhereWindowsDoesItWrong(string program, bool asAdministrator, string arguments, string expected)
    {
        // Act
        var stored = new CommandLine(program, arguments, asAdministrator).For(MenuPlace.AllFiles);

        // Assert
        stored.Text.Should().Match(expected.Replace('…', '*'));
        stored.Type.Should().Be(stored.Text!.Contains("%SystemRoot%", StringComparison.Ordinal) || program.StartsWith('%') ? RegistryValueType.ExpandableText : RegistryValueType.Text);
        CommandLine.WithoutStarter(stored.Text!).Should().StartWith($"\"{program.Replace("% ", stored.Text!.Contains("cmd.exe", StringComparison.Ordinal) ? "%% " : "% ", StringComparison.Ordinal)}\"");
        CommandLine.Parse(stored.Text!).Program.Should().Be(program, "whose it is, and whether it is there, goes by the file");
    }

    [Theory]
    [InlineData(@"C:\my tools\run.bat", "\"%V\" 5%", "/e:on /v:off /s /c \"\"C:\\my tools\\run.bat\" \"C:\\%%cd:~,%OS%%cd:~,% & x.txt\" 5%\"")]
    [InlineData(@"C:\my tools\run.cmd", "", "/e:on /v:off /s /c \"\"C:\\my tools\\run.cmd\"\"")]
    [InlineData(Cmd, "/c type %V", "/s /c \"type \"C:\\%%cd:~,%OS%%cd:~,% & x.txt\"\"")]
    [InlineData(Cmd, "/c echo %%OS%% & pause", "/c echo %OS% & pause")] // the user means the variable
    public void ModernMenu_KeepsPercentSignsOfNames_AndNoOthers(string program, string arguments, string expected)
    {
        // Act
        var launch = Launch.Of(new CommandSettings { Line = new CommandLine(program, arguments) }, new Selection([new SelectedItem(@"C:\%OS% & x.txt", MenuPlace.AllFiles)], Count: 1)).Single().AsStarted;

        // Assert
        launch.Program.Should().Be(Environment.ExpandEnvironmentVariables(Cmd));
        launch.Arguments.Should().Be(expected);
        launch.Folder.Should().Be(@"C:\", "only cmd reads signs in it");
    }

    /// <summary>What is not an argument comes once: behind a sign cmd would take the second path for a command, and start that file.</summary>
    [Theory]
    [InlineData(Cmd, "/c echo \"%V\"| clip", "/s /c \"echo \"C:\\a.cmd\" \"C:\\b.cmd\"| clip\"")]
    [InlineData(Cmd, "/c for %%x in (%V) do tool.exe %%x", "/s /c \"for %x in (\"C:\\a.cmd\" \"C:\\b.cmd\") do tool.exe %x\"")]
    [InlineData(Cmd, "/c (tool.exe --in=%V 2>&1)&&echo ok>>x.txt", "/s /c \"(tool.exe --in=\"C:\\a.cmd\" --in=\"C:\\b.cmd\" 2>&1)&&echo ok>>x.txt\"")]
    [InlineData(Cmd, "/c copy %V \"D:\\in\\\" & echo \"%V\"", "/s /c \"copy \"C:\\a.cmd\" \"C:\\b.cmd\" \"D:\\in\\\" & echo \"C:\\a.cmd\" \"C:\\b.cmd\"\"")]
    [InlineData(@"C:\run.bat", "\"%V\">x.txt", "/e:on /v:off /s /c \"\"C:\\run.bat\" \"C:\\a.cmd\" \"C:\\b.cmd\">x.txt\"")]
    public void PathsOfSeveral_StandOneBehindTheOther_AndNothingElseIsRepeated(string program, string arguments, string expected)
    {
        // Arrange
        var settings = new CommandSettings { Line = new CommandLine(program, arguments), SelectionLimit = SelectionLimit.Together };

        // Act
        var launch = Launch.Of(settings, new Selection([new SelectedItem(@"C:\a.cmd", MenuPlace.AllFiles), new SelectedItem(@"C:\b.cmd", MenuPlace.AllFiles)], Count: 2)).Single().AsStarted;

        // Assert
        launch.Arguments.Should().Be(expected);
    }

    [Theory]
    [InlineData(@"C:\tools\run.bat", "\"%V\"", "")]
    [InlineData(@"C:\tools\run.cmd", "\"%V\"", ";")]
    [InlineData(Cmd, "/c tool.exe \"%V\"", "")]
    public void MorePathsThanCmdTakes_AreGivenInParts(string program, string arguments, string separator)
    {
        // Arrange
        var paths = Enumerable.Range(0, 400).Select(index => $@"C:\{new string('x', 50)}\{index} 100%.txt").ToArray();
        var settings = new CommandSettings { Line = new CommandLine(program, arguments), SelectionLimit = SelectionLimit.Together, Modern = new ModernSettings { Separator = separator } };

        // Act
        var launches = Launch.Of(settings, new Selection([.. paths.Select(path => new SelectedItem(path, MenuPlace.AllFiles))], paths.Length)).Select(launch => launch.AsStarted.Arguments).ToList();

        // Assert
        launches.Should().HaveCountGreaterThan(3).And.HaveCountLessThan(8).And.AllSatisfy(text => text.Length.Should().BeLessThanOrEqualTo(7500));
        var given = string.Join('\n', launches).Replace("%%cd:~,%", "%", StringComparison.Ordinal);
        paths.Should().AllSatisfy(path => given.Split(path).Should().HaveCount(2, "each is given once"));
    }

    [Theory]
    [InlineData("%%")]
    [InlineData("%V")]
    [InlineData("%%a:")]
    [InlineData("%20")]
    [InlineData("%ab%")]
    public void LongestLineARegistryValueHolds_IsReadInAMoment(string part)
    {
        // Arrange
        var line = $@"""%SystemRoot%\System32\cmd.exe"" /e:on /v:off /s /c """"C:\run.bat"" {string.Concat(Enumerable.Repeat(part, MenuKeys.LongestValue / sizeof(char) / part.Length))}""";
        var clock = Stopwatch.StartNew();

        // Act
        CommandLine.Parse(line);

        // Assert
        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(5));
    }
}
