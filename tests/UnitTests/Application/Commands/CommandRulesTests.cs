using AwesomeAssertions;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Commands;

public class CommandRulesTests
{
    private const string Program = @"C:\Tools\tool.exe";

    private static readonly CommandSettings Good = new() { Name = "Tool", Line = new CommandLine(Program, "\"%V\"") };

    private readonly CommandRules _rules = new(new FakeSystem().WithFile(Program).WithFile(@"C:\Tools\notes.txt"));

    [Fact]
    public void CommandThatWorks_HasNoProblem() => Check(Good).Should().BeEmpty();

    [Theory]
    [InlineData("", CommandProblemKind.NameMissing)]
    [InlineData(" & ", null)] // an ampersand to be seen
    [InlineData("\t", CommandProblemKind.NameMissing)]
    [InlineData("@home", CommandProblemKind.NameIsReference)]
    public void Name_IsChecked(string name, CommandProblemKind? problem) => KindsOf(Good with { Name = name }).Should().Equal(Only(problem));

    [Theory]
    [InlineData(79, 0, null)]
    [InlineData(80, 0, CommandProblemKind.NameTooLong)]
    [InlineData(78, 1, null)]
    [InlineData(79, 1, CommandProblemKind.NameTooLong)]
    public void LongName_IsRefused_BeforeWindowsLeavesItOut(int letters, int marks, CommandProblemKind? problem) =>
        KindsOf(Good with { Name = new string('&', marks) + new string('я', letters) }).Should().Equal(Only(problem));

    [Theory]
    [InlineData("", CommandProblemKind.ProgramMissing)]
    [InlineData(@"C:\Tools\gone.exe", CommandProblemKind.ProgramNotFound)]
    [InlineData(@"C:\Tools\notes.txt", null)]
    [InlineData(@"C:\Tools\", null)]
    [InlineData("https://example.com", null)]
    [InlineData("ms-settings:display", null)]
    [InlineData(@"C:gone", CommandProblemKind.ProgramNotFound)]
    public void Program_IsChecked(string program, CommandProblemKind? problem) =>
        KindsOf(Good with { Line = new CommandLine(program, CommandLine.IsProgram(program) ? "\"%V\"" : "") }).Should().Equal(Only(problem));

    [Theory]
    [InlineData("https://example.com")]
    [InlineData(@"C:\Tools\notes.txt")]
    [InlineData(@"C:\Tools\")]
    public void WhatIsOnlyOpened_TakesNoArguments(string program) =>
        Check(Good with { Line = new CommandLine(program, "\"%V\"") }).Should().Equal(new CommandProblem(CommandField.Arguments, CommandProblemKind.ArgumentsUnused, IsFatal: false));

    /// <summary>For cmd a path is put between quotation marks in any case. A batch file finds them in what it gets.</summary>
    [Theory]
    [InlineData(Program, CommandProblemKind.PathNotQuoted)]
    [InlineData(@"C:\Tools\run.cmd", CommandProblemKind.MarksTakenAlong)]
    [InlineData(@"C:\Windows\System32\cmd.exe", null)]
    public void PathWithoutMarks_FallsApart_ButForCmd(string program, CommandProblemKind? problem) => OfPrompt(program, "/c type %V").Should().Equal(Only(problem));

    [Theory]
    // Nothing to say.
    [InlineData("/k pushd \"%V\"", "")]
    [InlineData("/c copy %V %V.bak & tool.exe --x=%V", "")]
    [InlineData("/c start notepad.exe %V", "")]
    [InlineData("/c start \"\" tool %V", "")]
    [InlineData("/c start http://example.com/?q=%BaseName%", "")]
    [InlineData("/c start %W", "")]
    [InlineData("/c start run.bat & tool.exe %V", "")]
    [InlineData("/c if exist \"%V\\\" cd /d %V", "")]
    [InlineData("/c echo \"%V\"", "")]
    [InlineData("/c for %%x in (%V\\*.txt) do tool.exe %%x", "")]
    [InlineData("/c for /f \"delims=\" %%x in ('ver') do tool.exe %%x %V", "")]
    [InlineData("/c echo cmd-files & type \"%V\"", "")]
    [InlineData("/c echo \"a\\\" b", "")] // no name is in it
    // A backslash before a mark is nothing special to cmd, and the programs read the rest as they always have.
    [InlineData("/c tool.exe \"%V\" \"D:\\Backup\\\" /e", "")]
    [InlineData("/c tool.exe \"%V\" -o\"%W\\\"", "")]
    [InlineData("/c tool.exe \"%V_bak\\\" \"%V\"", "")]
    [InlineData("/c tool.exe \"D:\\Backup\\\" & tool.exe %V", "")]
    // The other cmd is none, or gets nothing.
    [InlineData("/k title CMD & cd /d \"%V\"", "")]
    [InlineData("/c tool.exe \"%V\" & title Cmd done", "")]
    [InlineData("/c tool.exe run cmd -- \"%V\"", "")]
    [InlineData("/c start \"\" /d \"%V\" cmd", "")]
    [InlineData("/c start \"\" /max /d \"%W\" \"%ComSpec%\" /k ver", "")]
    [InlineData("/c start \"\" \"%W\\%BaseName%.pdf\"", "")]
    [InlineData("/c for %%x in (\"%V\\*.mp4\") do start \"\" \"%%~x\"", "")]
    [InlineData("/c for /d %%x in (\"%V\\*\") do start \"\" \"%%x\"", "")]
    [InlineData("/c for %%x in (\"%V\") do tool.exe \"%%~x\" & start \"\" \"%%~dpnx.pdf\"", "")]
    [InlineData("/c echo Done! %DATE% & dir \"%V\" | clip", "")]
    [InlineData("/v:on /c set \"f=%V\" & type \"!f!\" | clip", "")]
    // The marks become a part of a text.
    [InlineData("/c echo %V| clip", "MarksTakenAlong")]
    [InlineData("/c echo.%V", "MarksTakenAlong")]
    [InlineData("/c set x=%V", "MarksTakenAlong")]
    [InlineData("/c if %Extension%==.txt tool.exe", "MarksTakenAlong")]
    [InlineData("/c if /i not a equ %BaseName% tool.exe", "MarksTakenAlong")]
    [InlineData("/c for %%x in (%V) do echo %%x", "MarksTakenAlong")]
    [InlineData("/c for %%x in (%V) do echo %%~nxx", "")] // and here they are taken off again
    [InlineData("/c for %%x in (%V\\*.txt) do echo %%x", "")] // what is found has none
    [InlineData("/c for %%x in (%V\\*.txt %V) do echo %%x", "MarksTakenAlong")]
    [InlineData("/c for /f \"usebackq\" %%x in ('%V') do tool.exe %%x", "MarksTakenAlong")]
    [InlineData("/c call run.bat %V", "MarksTakenAlong")]
    [InlineData("/c run %V", "MarksTakenAlong")]
    // Another cmd gets the name.
    [InlineData("/c start run.bat \"%V\"", "SecondPrompt")]
    [InlineData("/c start /min \"\" run \"%V\"", "SecondPrompt")]
    [InlineData("/c start \"\" \"%V\"", "SecondPrompt")]
    [InlineData("/c start \"%V\"", "SecondPrompt")]
    [InlineData("/c start dir \"%V\"", "SecondPrompt")]
    [InlineData("/c start nosuch \"%V\"", "SecondPrompt")]
    [InlineData("/c cmd /c type \"%V\"", "SecondPrompt")]
    [InlineData("/c %ComSpec% /c type \"%V\"", "SecondPrompt")]
    [InlineData("/c \"%ComSpec%\" /d /s/c \"type \"%V\"\"", "SecondPrompt")]
    // %CMDCMDLINE% in a name brings this line once more, and the marks stand elsewhere in it.
    [InlineData("/c cd /d \"%V\" & cmd.exe /k ver", "SecondPrompt")]
    [InlineData("/c cd /d \"%V\" & cmd", "SecondPrompt")]
    [InlineData("/c tool.exe -d \"%V\" cmd /k ver", "SecondPrompt")]
    [InlineData("/c echo \"%V\"| cmd", "SecondPrompt")]
    [InlineData("/c for /f %%x in ('type \"%V\"') do tool.exe %%x", "SecondPrompt")]
    [InlineData("/c for /f \"usebackq\" %%x in (`type \"%V\"`) do tool.exe %%x", "SecondPrompt")]
    [InlineData("/c for %%x in (\"%V\") do start run.bat \"%%x\"", "SecondPrompt")]
    [InlineData("/c for %%x in (\"%V\") do type %%x | tool.exe", "SecondPrompt")]
    [InlineData("/c start run.bat %V", "SecondPrompt,MarksTakenAlong")]
    [InlineData("/c start \"%V\" /d \"%W\" cmd", "SecondPrompt")]
    [InlineData("/c start /d \"%V\" cmd", "SecondPrompt")] // without a title it takes the parts of the line for others
    [InlineData("/c cd /d \"%V\" & start \"\" cmd", "SecondPrompt")]
    [InlineData("/c start \"\" /d \"%V\" cmd & cd /d \"%V\" & cmd", "SecondPrompt")]
    // What "start" opens may be held by a variable.
    [InlineData("/c for %%x in (\"%V\") do start \"\" \"%%~x\"", "SecondPrompt")]
    [InlineData("/c for %x in (\"%W\\*.cmd\") do start \"\" \"%x\"", "SecondPrompt")]
    [InlineData("/c for /r \"%V\" %%x in (*) do start \"\" \"%%x\"", "SecondPrompt")]
    [InlineData("/c for %%x in (*.txt) do for /f \"delims=\" %%y in ('dir /b') do start \"\" \"%%y\"", "SecondPrompt")]
    [InlineData("/c set \"f=%V\" & call start \"\" \"%%f%%\"", "SecondPrompt")]
    [InlineData("/v:on /c set \"f=%V\" & start \"\" \"!f!\"", "SecondPrompt")]
    // The one behind a pipe gets a line in which the variable is filled in, or fills it in itself.
    [InlineData("/v:on /c set \"f=%V\" & echo !f!| clip", "SecondPrompt")]
    [InlineData("/c set \"f=%V\" & echo %%f%%| clip", "SecondPrompt")]
    // Nobody knows.
    [InlineData("/z /c tool.exe \"%V\"", "PromptNotUnderstood")]
    [InlineData("/c tool.exe ^\"%V^\"", "PromptNotUnderstood")]
    [InlineData("/c tool.exe \"a \\\"%V\\\" b\"", "PromptNotUnderstood")]
    [InlineData("/c tool.exe \"D:\\in\\\" %V", "PromptNotUnderstood")]
    [InlineData("/c tool.exe \"%V\" ^", "PromptNotUnderstood")]
    [InlineData("/c tool.exe \"%V\" %%CMDCMDLINE%%", "PromptNotUnderstood")]
    [InlineData("/c for /f delims^= %%x in (%V) do tool.exe %%x", "PromptNotUnderstood")]
    [InlineData("/c for %%x (%V) do tool.exe %%x", "PromptNotUnderstood")]
    [InlineData("/c for /f %%x in (\"%V\") do run.bat %%x", "PromptNotUnderstood")]
    [InlineData("/c for %%x in (\"%V\") do run \"%%~x\"", "PromptNotUnderstood")]
    [InlineData("/c for %%x in (*) do run.bat %%x", "PromptNotUnderstood")] // whatever they are called
    [InlineData("/c for %%x in (\"%V\") do run.bat \"%W\"", "PromptNotUnderstood")] // %CMDCMDLINE% in a name brings the variable of the loop
    [InlineData("/c run.bat \"%V\" & for %%x in (*) do tool.exe %%x", "")]
    [InlineData("/c \"for %%x in (*) do start run.bat %%x\"", "SecondPrompt")]
    [InlineData("/c for %%x in (*) do tool.exe %%x", "")]
    // cmd puts the folder that was clicked there, as it puts its own signs there.
    [InlineData("/c echo %CD%| clip", "FolderNotMarked")]
    [InlineData("/c \"echo %%CD%%\"", "FolderNotMarked")]
    [InlineData("/c tool.exe \"%V\" %cd:~0,-1%", "FolderNotMarked")]
    [InlineData("/c tool.exe \"%V\" \"%CD%\"", "")]
    [InlineData("/c \"tool.exe \"%%CD%%\\x\"\"", "")]
    [InlineData("/c start \"\" \"%CD%\"", "")]
    [InlineData("/c start \"\" \"%CD%\\\"", "")]
    [InlineData("/c start tool.exe \"%CD%\"", "")]
    [InlineData("/c start \"\" \"%CD%\\here.bat\"", "SecondPrompt")]
    [InlineData("/c start \"\" here.bat \"%%__CD__%%\"", "SecondPrompt")]
    [InlineData("/c cmd /c tool.exe \"%CD%\"", "SecondPrompt")]
    [InlineData("/c start cmd /k title \"%%CD%%\"", "SecondPrompt")]
    [InlineData("/c start \"\" %CD%\\here.bat", "FolderNotMarked,SecondPrompt")]
    [InlineData("/v:on /c start \"\" \"!CD!\\here.bat\"", "SecondPrompt")]
    [InlineData("/v:on /c start \"\" \"!CD!\"", "")]
    [InlineData("/v:on /c echo !CD!| clip", "FolderNotMarked")] // the one behind the pipe reads it as a part of the line
    [InlineData("/v:on /c echo \"!CD!\"| clip", "")]
    [InlineData("/v:on /c echo !CD!", "")]
    [InlineData("/c copy \"%V\" %CD%\\%FileName%", "")] // the marks for the name are around it too
    [InlineData("/c for /l %%x in (1,1,5) do cmd /c echo %%x", "")]
    [InlineData("/c forfiles /m *.txt /c \"cmd /c echo @file\"", "SecondPrompt")]
    [InlineData("/c forfiles /m *.txt /c \"tool.exe @file\"", "")]
    [InlineData("/c forfiles /p \"%V\" /m *.txt | clip", "")]
    [InlineData("/c cmd /c echo x", "")]
    public void LineForCmd_ThatCannotKeepItsPromise_SaysSo(string arguments, string problems) =>
        string.Join(',', OfPrompt(@"C:\Windows\System32\cmd.exe", arguments)).Should().Be(problems);

    /// <summary>A folder and a drive are no batch file, and what may be one is started by another cmd.</summary>
    [Theory]
    [InlineData("Directory", false)]
    [InlineData("Drive", false)]
    [InlineData("*", true)]
    [InlineData(".bat", true)]
    public void WhatWasClicked_MayNeedAnotherCmd_WhereItMayBeAFile(string place, bool isTold) =>
        OfPrompt(@"C:\Windows\System32\cmd.exe", "/c start \"\" \"%V\"", new MenuPlace(place)).Should().Equal(Only(isTold ? CommandProblemKind.SecondPrompt : null));

    /// <summary>In "D:\" there is nothing a cmd could run. What is found there has names again.</summary>
    [Theory]
    [InlineData("/c start cmd /k cd /d %V", "")]
    [InlineData("/k cd /d %V & cmd", "")]
    [InlineData("/c start cmd /k dir %V", "")]
    [InlineData("/c cmd /c echo %V", "MarksTakenAlong")]
    [InlineData("/c for /f \"delims=\" %%x in ('dir /b %V') do tool.exe \"%%x\"", "")]
    [InlineData("/c start run.bat %V", "MarksTakenAlong")]
    [InlineData("/c for /f \"delims=\" %%x in ('dir /b %V') do start \"\" \"%V%%x\"", "SecondPrompt")]
    [InlineData("/c for %%x in (%V*.txt) do cmd /c type \"%%x\"", "SecondPrompt")]
    [InlineData("/c forfiles /p %V /m *.txt /c \"cmd /c echo @file\"", "SecondPrompt")]
    public void Drive_HasNoNameToRun(string arguments, string problems)
    {
        // Act
        var (ofDrive, ofBoth) = (OfPrompt(@"C:\Windows\System32\cmd.exe", arguments, MenuPlace.Drive), OfPrompt(@"C:\Windows\System32\cmd.exe", arguments, MenuPlace.Drive, MenuPlace.Directory));

        // Assert
        string.Join(',', ofDrive).Should().Be(problems);
        ofBoth.Should().Contain(CommandProblemKind.SecondPrompt);
    }

    [Theory]
    [InlineData("*", ".exe", false)]
    [InlineData("*", ".exe, .cmd", true)]
    [InlineData("*", "", true)]
    [InlineData(@"SystemFileAssociations\.txt", "", false)]
    [InlineData(@"SystemFileAssociations\.bat", "", true)]
    [InlineData("exefile", "", false)]
    [InlineData(@"SystemFileAssociations\system", "", true)] // several extensions
    public void WhatWasClicked_NeedsNoOtherCmd_WhenItsExtensionIsThatOfNoBatchFile(string place, string extensions, bool isTold)
    {
        // Arrange
        const string cmd = @"C:\Windows\System32\cmd.exe";
        var rules = new CommandRules(new FakeSystem().WithFile(cmd));
        var files = extensions.Length > 0 ? new FileFilter(FileFilterKind.Extensions, extensions) : FileFilter.None;

        // Act
        var problems = rules.Check(Good with { Line = new CommandLine(cmd, "/c start \"\" /high \"%V\""), Files = files }, before: null, hasProgram: true, [new MenuPlace(place)], choosesPlaces: true);

        // Assert
        problems.Select(problem => problem.Kind).Should().Equal(Only(isTold ? CommandProblemKind.SecondPrompt : null));
    }

    /// <summary>The paths of several files stand one behind the other. Where cmd has room for one it takes the next for a command, and starts that file.</summary>
    [Theory]
    [InlineData("/c if exist \"%V\" tool.exe", "", "", true)]
    [InlineData("/c if \"%V\"==\"x\" tool.exe", "", "", true)]
    [InlineData("/c start \"\" /d \"%V\" tool.exe", "", "", true)]
    [InlineData("/c start \"%V\" tool.exe", "", "", true)]
    [InlineData("/c >>\"%V\" echo x", "", "", true)]
    [InlineData("/c tool.exe & (<\"%V\" find \"x\")", "", "", true)]
    [InlineData("/c echo x>>\"%V\"", "", "", false)]
    [InlineData("/c if exist \"%V\" tool.exe", "/c tool.exe \"%V\"", "", false)]
    [InlineData("/c tool.exe \"%V\"", "/c if exist \"%V\" tool.exe", "", true)]
    [InlineData("/c if exist \"%V\" tool.exe", "", ";", false)]
    [InlineData("/c if /i \"%Extension%\"==\".txt\" tool.exe \"%V\"", "", "", false)] // that of the first
    [InlineData("/c start \"\" tool.exe \"%V\"", "", "", false)]
    public void RoomForOnePath_IsTold_WhereSeveralComeAtOnce(string arguments, string forSeveral, string separator, bool isTold)
    {
        // Arrange
        const string cmd = @"C:\Windows\System32\cmd.exe";
        var rules = new CommandRules(new FakeSystem().WithFile(cmd).WithFile("tool.exe"));
        var settings = Good with { Line = new CommandLine(cmd, arguments), SelectionLimit = SelectionLimit.Together, Modern = new ModernSettings { ArgumentsForSeveral = forSeveral, Separator = separator } };

        // Act
        var (inModern, inClassic) = (Kinds(settings, CommandMenus.Both), Kinds(settings, CommandMenus.Classic));

        // Assert
        inModern.Should().Equal(Only(isTold ? CommandProblemKind.RoomForOnePath : null));
        inClassic.Should().BeEmpty("it starts one for each");
        Kinds(settings with { SelectionLimit = SelectionLimit.One }, CommandMenus.Both).Should().BeEmpty();

        IEnumerable<CommandProblemKind> Kinds(CommandSettings settings, CommandMenus menus) =>
            rules.Check(settings, before: null, hasProgram: true, [MenuPlace.AllFiles], choosesPlaces: true, menus).Select(problem => problem.Kind);
    }

    [Theory]
    [InlineData("https://example.com", false)]
    [InlineData("ms-settings:display", false)]
    [InlineData(@"C:\Tools\notes.txt", false)]
    [InlineData(@"C:\Tools\", false)]
    [InlineData(@"C:\Tools\tree.com", false)] // Windows has no way to start it so
    [InlineData(Program, true)]
    [InlineData(@"C:\Tools\run.CMD", true)]
    [InlineData(@"C:\Tools\tool.lnk", true)]
    [InlineData(@"C:\Tools\disks.msc", true)]
    [InlineData(@"shell:AppsFolder\Microsoft.WindowsTerminal_8wekyb3d8bbwe!App", true)]
    public void Administrator_IsOnlyForWhatWindowsCanStartAsOne(string program, bool isPossible)
    {
        // Arrange
        var rules = new CommandRules(new FakeSystem().WithFile(program));
        var settings = Good with { Line = new CommandLine(program, "", AsAdministrator: true) };

        // Act
        var problems = rules.Check(settings, before: null, hasProgram: true, [MenuPlace.AllFiles], choosesPlaces: true, CommandMenus.Both);

        // Assert
        problems.Should().Equal(isPossible ? [] : [new CommandProblem(CommandField.Administrator, CommandProblemKind.NotForAdministrator, IsFatal: true)]);
        rules.Check(settings with { Name = "Renamed" }, settings, hasProgram: true, [MenuPlace.AllFiles], choosesPlaces: true).Should().BeEmpty("the user did not touch it");
        rules.Check(settings, settings with { Line = settings.Line with { AsAdministrator = false } }, hasProgram: true, [MenuPlace.AllFiles], choosesPlaces: true).Should().HaveCount(isPossible ? 0 : 1);
    }

    [Theory]
    [InlineData("127.0.0.1 localhost", CommandProblemKind.ProgramIsDocument)]
    [InlineData("", CommandProblemKind.ProgramIsDocument)]
    [InlineData("MZ\u0090", null)]
    [InlineData(null, null)] // too large to look into
    public void FileWithoutAnExtension_IsAProgramOnlyByWhatIsInIt(string? content, CommandProblemKind? problem)
    {
        // Arrange
        const string file = @"C:\Tools\hosts";
        var system = new FakeSystem().WithFile(file);
        if (content is not null)
            system.WithOnDisk(file, text: content);

        // Act
        var problems = new CommandRules(system).Check(Good with { Line = new CommandLine(file, "") }, before: null, hasProgram: true, [MenuPlace.AllFiles], choosesPlaces: true);

        // Assert
        problems.Select(found => found.Kind).Should().Equal(Only(problem));
    }

    [Theory]
    [InlineData(CommandMenus.Both, SelectionLimit.Together, true)]
    [InlineData(CommandMenus.Classic, SelectionLimit.Together, false)]
    [InlineData(CommandMenus.Both, SelectionLimit.None, false)]
    public void ArgumentsForSeveral_AreCheckedWhereTheyAreUsed(CommandMenus menus, SelectionLimit limit, bool isChecked)
    {
        // Arrange
        var settings = Good with { SelectionLimit = limit, Modern = new ModernSettings { ArgumentsForSeveral = "\"%V" } };

        // Act
        var problems = _rules.Check(settings, before: null, hasProgram: true, [MenuPlace.AllFiles], choosesPlaces: true, menus);

        // Assert
        problems.Should().Equal(isChecked ? [new CommandProblem(CommandField.ArgumentsForSeveral, CommandProblemKind.QuotationNotClosed, IsFatal: true)] : []);
    }

    [Theory]
    [InlineData(@"C:\Tools\run.bat", null)]
    [InlineData(@"C:\Tools\run.CMD", null)]
    [InlineData(@"C:\Tools\more.com", null)]
    [InlineData(@"C:\Tools\tool.exe", null)]
    [InlineData(@"C:\Tools\script.vbs", CommandProblemKind.ArgumentsUnused)]
    [InlineData(@"C:\Tools\script.js", CommandProblemKind.ArgumentsUnused)]
    [InlineData(@"C:\Tools\script.wsf", CommandProblemKind.ArgumentsUnused)]
    [InlineData(@"C:\Tools\script.ps1", CommandProblemKind.ArgumentsUnused)]
    public void FileOfThisKind_IsStartedByItself_OrNeedsAProgram(string file, CommandProblemKind? problem)
    {
        // Arrange
        var rules = new CommandRules(new FakeSystem().WithFile(file).WithFile(@"%SystemRoot%\System32\wscript.exe").WithFile(@"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"));

        // Act
        var (typed, picked) = (CommandRules.LineFor(file, "\"%V\"") with { Program = file }, CommandRules.LineFor(file, "\"%V\""));

        // Assert
        KindsOf(typed).Should().Equal(Only(problem));
        KindsOf(picked).Should().BeEmpty("the app finds the program for a file that is picked");
        (picked.Program == file).Should().Be(problem is null);
        CommandRules.IsScript(file).Should().Be(problem is not null, "one that is typed is taken for picked then");

        IEnumerable<CommandProblemKind> KindsOf(CommandLine line) =>
            rules.Check(Good with { Line = line }, before: null, hasProgram: true, [MenuPlace.AllFiles], choosesPlaces: true).Select(found => found.Kind);
    }

    [Theory]
    [InlineData("\"%V", CommandProblemKind.QuotationNotClosed, true)]
    [InlineData("--in=\\\"%V\"", CommandProblemKind.QuotationNotClosed, true)]
    [InlineData("--in=%1", CommandProblemKind.PathNotQuoted, false)]
    [InlineData("\"a\" %W", CommandProblemKind.PathNotQuoted, false)]
    [InlineData("--out=%BaseName%.zip", CommandProblemKind.PathNotQuoted, false)]
    [InlineData("\"it is '%V'\" 50% %S", null, false)]
    public void Arguments_AreChecked(string arguments, CommandProblemKind? problem, bool isFatal)
    {
        // Act
        var problems = Check(Good with { Line = Good.Line with { Arguments = arguments } });

        // Assert
        problems.Select(found => found.Kind).Should().Equal(Only(problem));
        problems.Should().AllSatisfy(found => found.IsFatal.Should().Be(isFatal));
    }

    [Fact]
    public void ItemOfTheShell_IsRefusedInTheBackground()
    {
        // Arrange
        var settings = Good with { Line = Good.Line with { Arguments = "%I" } };

        // Act & Assert
        _rules.Check(settings, before: null, hasProgram: true, [MenuPlace.AllFiles], choosesPlaces: true).Should().BeEmpty();
        _rules.Check(settings, before: null, hasProgram: true, [MenuPlace.AllFiles, MenuPlace.DesktopBackground], choosesPlaces: true).Should().ContainSingle()
            .Which.Kind.Should().Be(CommandProblemKind.ItemOfBackground);
    }

    [Theory]
    [InlineData(CommandMenus.None, "\"%V\"", "", CommandProblemKind.MenuMissing)]
    [InlineData(CommandMenus.Modern, "%I", "", CommandProblemKind.ItemOfModernMenu)]
    [InlineData(CommandMenus.Both, "%I", "", CommandProblemKind.ItemOfModernMenu)]
    [InlineData(CommandMenus.Modern, "\"%V\"", @"C:\gone.ico", CommandProblemKind.IconNotFound)]
    [InlineData(CommandMenus.Classic, "\"%V\"", @"C:\gone.ico", null)]
    public void WhatTheMenuCannotDo_IsTold(CommandMenus menus, string arguments, string iconOnDark, CommandProblemKind? problem)
    {
        // Arrange
        var settings = Good with { Line = Good.Line with { Arguments = arguments }, Modern = new ModernSettings { IconOnDark = iconOnDark } };

        // Act
        var problems = _rules.Check(settings, before: null, hasProgram: true, [MenuPlace.AllFiles], choosesPlaces: true, menus);

        // Assert
        problems.Select(found => found.Kind).Should().Equal(Only(problem));
    }

    [Theory]
    [InlineData(CommandMenus.Modern, true)]
    [InlineData(CommandMenus.Both, true)]
    [InlineData(CommandMenus.Classic, false)]
    public void PlaceTheModernMenuDoesNotHave_IsNotEnoughForIt(CommandMenus menus, bool isProblem) =>
        _rules.Check(Good, before: null, hasProgram: true, [MenuPlace.ThisPC], choosesPlaces: true, menus).Select(found => found.Kind)
            .Should().Equal(Only(isProblem ? CommandProblemKind.PlaceNotInModernMenu : null));

    [Theory]
    [InlineData(FileFilterKind.All, "", null)]
    [InlineData(FileFilterKind.Extensions, "jpg, *.png;.7z", null)]
    [InlineData(FileFilterKind.Extensions, " , ", CommandProblemKind.ExtensionMissing)]
    [InlineData(FileFilterKind.Extensions, ".tar.gz", CommandProblemKind.ExtensionInvalid)]
    [InlineData(FileFilterKind.Extensions, "a?b", CommandProblemKind.ExtensionInvalid)]
    [InlineData(FileFilterKind.NamePattern, @"^a\d+$", null)]
    [InlineData(FileFilterKind.NamePattern, "(", CommandProblemKind.PatternInvalid)]
    [InlineData(FileFilterKind.NamePattern, "", CommandProblemKind.PatternInvalid)]
    public void Files_AreChecked(FileFilterKind kind, string text, CommandProblemKind? problem) =>
        KindsOf(Good with { Files = new FileFilter(kind, text) }).Should().Equal(Only(problem));

    [Fact]
    public void IconAndPlaces_AreChecked()
    {
        // Act
        var problems = _rules.Check(Good with { Icon = @"C:\gone.ico,-1" }, before: null, hasProgram: true, [], choosesPlaces: true);

        // Assert
        problems.Should().Equal(
            new CommandProblem(CommandField.Icon, CommandProblemKind.IconNotFound, IsFatal: true),
            new CommandProblem(CommandField.Places, CommandProblemKind.PlaceMissing, IsFatal: true));
        Check(Good with { Icon = $"\"{Program}\",3" }).Should().BeEmpty();
    }

    [Fact]
    public void FilterTheUserDidNotTouch_IsTheSame_ThoughTheFormMakesItAnew()
    {
        // Arrange
        var before = Good with { Files = new FileFilter(FileFilterKind.Extensions, ".tar.gz") };
        var after = before with { Files = new FileFilter(FileFilterKind.Extensions, ".tar.gz") };

        // Act & Assert
        after.Should().Be(before);
        _rules.Check(after, before, hasProgram: true, [MenuPlace.AllFiles], choosesPlaces: true).Should().BeEmpty();
    }

    [Fact]
    public void WhatTheUserDidNotTouch_IsNotHeldAgainstThem()
    {
        // Arrange
        var settings = new CommandSettings { Name = "", Icon = "gone.ico", Line = new CommandLine("gone.exe", "\"%V") };

        // Act & Assert
        _rules.Check(settings with { NeedsShift = true }, settings, hasProgram: true, [], choosesPlaces: false).Should().BeEmpty();
        _rules.Check(Good with { Line = new CommandLine("", "") }, before: null, hasProgram: false, [], choosesPlaces: false).Should().BeEmpty("a submenu starts nothing");
    }

    /// <summary>What may only go wrong is told of a command of this app each time, and of one of another program once the user changes what it starts.</summary>
    [Theory]
    [InlineData("tool.exe", "\"%V\"", "run.bat", "%V", CommandProblemKind.MarksTakenAlong, CommandProblemKind.MarksTakenAlong)]
    [InlineData("tool.exe", "%V", "run.bat", "%V", CommandProblemKind.MarksTakenAlong, CommandProblemKind.MarksTakenAlong)]
    [InlineData("tool.exe", "%V", "tool.exe", "%V", CommandProblemKind.PathNotQuoted, null)]
    [InlineData("run.bat", "%V", "run.bat", "%V", CommandProblemKind.MarksTakenAlong, null)]
    [InlineData("tool.exe", "\"%V", "run.bat", "\"%V", null, null)] // it was so before, and would keep the user from saving
    public void WhatMayGoWrong_IsToldOfWhatIsNotChangedToo(string programBefore, string argumentsBefore, string program, string arguments, CommandProblemKind? ofOwn, CommandProblemKind? ofOther)
    {
        // Arrange
        var rules = new CommandRules(new FakeSystem().WithFile("tool.exe").WithFile("run.bat"));
        var (before, after) = (Good with { Line = new CommandLine(programBefore, argumentsBefore) }, Good with { Line = new CommandLine(program, arguments) });

        // Act & Assert
        Kinds(isOwn: true).Should().Equal(Only(ofOwn));
        Kinds(isOwn: false).Should().Equal(Only(ofOther));

        IEnumerable<CommandProblemKind> Kinds(bool isOwn) => rules.Check(after, before, hasProgram: true, [], choosesPlaces: false, isOwn: isOwn).Select(problem => problem.Kind);
    }

    [Theory]
    [InlineData(@"C:\Tools\tool.exe", @"C:\Tools\tool.exe", "\"%V\"")]
    [InlineData(@"C:\Tools\notes.pdf", @"C:\Tools\notes.pdf", "")]
    [InlineData(@"C:\100% мої\run.ps1", @"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe", "-ExecutionPolicy Bypass -File \"C:\\100%% мої\\run.ps1\" \"%V\"")]
    [InlineData(@"C:\Tools\run.bat", @"C:\Tools\run.bat", "\"%V\"")]
    [InlineData(@"C:\Tools\run.CMD", @"C:\Tools\run.CMD", "\"%V\"")]
    [InlineData(@"C:\Tools\more.com", @"C:\Tools\more.com", "\"%V\"")]
    [InlineData(@"C:\Tools\a b.vbs", @"%SystemRoot%\System32\wscript.exe", "\"C:\\Tools\\a b.vbs\" \"%V\"")]
    [InlineData(@"C:\Tools\100%.JS", @"%SystemRoot%\System32\wscript.exe", "\"C:\\Tools\\100%%.JS\" \"%V\"")]
    [InlineData(@"C:\Tools\run.wsf", @"%SystemRoot%\System32\wscript.exe", "\"C:\\Tools\\run.wsf\" \"%V\"")]
    [InlineData(@"C:\Windows\System32\devmgmt.MSC", @"%SystemRoot%\System32\mmc.exe", "\"C:\\Windows\\System32\\devmgmt.MSC\" \"%V\"")]
    public void PickedFile_IsStartedByTheProgramForItsKind(string file, string program, string arguments) =>
        CommandRules.LineFor(file, "\"%V\"").Should().Be(new CommandLine(program, arguments));

    [Theory]
    [InlineData(@"C:\Tools\tool.exe", @"C:\Tools\tool.exe")]
    [InlineData(@"C:\Tools\build.bat", @"%SystemRoot%\System32\cmd.exe")]
    [InlineData(@"C:\Tools\build.CMD", @"%SystemRoot%\System32\cmd.exe")]
    [InlineData(@"C:\Tools\a b.vbs", @"%SystemRoot%\System32\wscript.exe")]
    [InlineData("", "")]
    public void FileWithoutAnIcon_HasThatOfWhatRunsIt(string file, string icon) => CommandRules.IconFor(file).Should().Be(icon);

    [Theory]
    [InlineData(" \"C:\\Tools\\tool.exe\" ", @"C:\Tools\tool.exe")]
    [InlineData("C:\\Tools\\tool.exe ", @"C:\Tools\tool.exe")]
    [InlineData("\"a\" \"b\"", "\"a\" \"b\"")]
    public void PastedProgram_LosesItsQuotationMarks(string typed, string program) => CommandRules.ProgramFrom(typed).Should().Be(program);

    [Theory]
    [InlineData("cmd.exe", @"C:\Windows\System32\cmd.exe")]
    [InlineData(@"C:\Tools\tool.exe", @"C:\Tools\tool.exe")]
    [InlineData(@"%SystemRoot%\System32\cmd.exe", @"%SystemRoot%\System32\cmd.exe")]
    [InlineData("gone.exe", "gone.exe")]
    [InlineData("https://example.com", "https://example.com")]
    public void ProgramWithoutAFolder_IsStoredWithTheOneItWasFoundIn(string typed, string stored) =>
        new CommandRules(new FakeSystem().WithFile(@"C:\Windows\System32\cmd.exe").WithFile(Program)).Stored(typed).Should().Be(stored);

    /// <summary>By its extension a batch file is told from a program, and nothing of a name is run then.</summary>
    [Theory]
    [InlineData(@"C:\Tools\run", @"C:\Tools\run.bat")]
    [InlineData(@"C:\Tools\tool", @"C:\Tools\tool.exe")]
    [InlineData(@"C:\Tools\plain", @"C:\Tools\plain")]
    [InlineData(@"C:\Tools\gone", @"C:\Tools\gone")]
    public void ProgramWithoutItsExtension_IsStoredWithIt(string typed, string stored)
    {
        // Arrange
        var rules = new CommandRules(new FakeSystem().WithFile(@"C:\Tools\run.bat").WithFile(Program).WithFile(@"C:\Tools\plain"));

        // Act & Assert
        rules.Stored(typed).Should().Be(stored);
    }

    [Theory]
    [InlineData(@"C:\Tools\run.bat", "\"%V\"", true)]
    [InlineData(@"C:\Tools\run.cmd", "\"%FileName%\"", true)]
    [InlineData(@"C:\Tools\run.cmd", "/all", false)] // there is no name in it
    [InlineData(@"C:\Tools\tool.exe", "\"%V\"", false)]
    public void ShortcutToABatchFile_IsNotTaken_WhereItWouldGetNames(string target, string arguments, bool isFatal)
    {
        // Arrange
        const string shortcut = @"C:\Tools\Tool.lnk";
        var rules = new CommandRules(new FakeSystem().WithFile(shortcut).WithOnDisk(shortcut, text: FakeShortcuts.Text(target)), new FakeShortcuts());
        var settings = Good with { Line = new CommandLine(shortcut, arguments, AsAdministrator: true) };

        // Act
        var problems = rules.Check(settings, before: null, hasProgram: true, [MenuPlace.AllFiles], choosesPlaces: true);
        var ofOld = rules.Check(settings with { Name = "Other" }, settings, hasProgram: true, [MenuPlace.AllFiles], choosesPlaces: true);

        // Assert
        problems.Where(problem => problem.IsFatal).Select(problem => problem.Kind).Should().Equal(isFatal ? [CommandProblemKind.ShortcutToBatchFile] : []);
        ofOld.Should().NotContain(problem => problem.IsFatal, "the user has changed only the name");
    }

    private static CommandProblemKind[] Only(CommandProblemKind? problem) => problem is { } kind ? [kind] : [];

    /// <summary>What is said of a line, where "tool" and "notepad" are programs, and "run" is a batch file.</summary>
    private static IEnumerable<CommandProblemKind> OfPrompt(string program, string arguments, params MenuPlace[] places)
    {
        var system = new FakeSystem().WithFile(program).WithFile("tool.exe").WithFile("notepad.exe").WithFile("run.bat");
        return new CommandRules(system).Check(Good with { Line = new CommandLine(program, arguments) }, before: null, hasProgram: true, places is [] ? [MenuPlace.AllFiles] : places, choosesPlaces: true, CommandMenus.Classic).Select(problem => problem.Kind);
    }

    private IEnumerable<CommandProblemKind> KindsOf(CommandSettings settings) => Check(settings).Select(problem => problem.Kind);

    private IReadOnlyList<CommandProblem> Check(CommandSettings settings) => _rules.Check(settings, before: null, hasProgram: true, [MenuPlace.AllFiles], choosesPlaces: true);
}
