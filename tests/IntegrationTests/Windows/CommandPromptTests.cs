using AwesomeAssertions;

using Microsoft.Win32;

using System.Diagnostics;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>Commands that go through cmd, with names somebody has made up to have cmd run what stands in them. The part of such a name would make a folder.</summary>
public sealed class CommandPromptTests : IDisposable
{
    private const string Made = "made by the name";

    /// <summary>cmd puts its own line in the place of the variable, and the marks in it end those around the name.</summary>
    private const string Tricky = $"%CMDCMDLINE%&md {Made}&";

    private readonly TemporaryRegistry _registry = new();
    private readonly ArgumentsProgram _program = new("Program 100% & [1]");
    private readonly string _folder;

    public CommandPromptTests()
    {
        _registry.Write(new RegistryLocation(Hive.CurrentUser, RegistryLocation.Classes));
        _folder = Path.GetDirectoryName(_program.ExecutablePath)!;
    }

    public void Dispose()
    {
        _registry.Dispose();
        _program.Dispose();
    }

    public static TheoryData<string, bool, bool> Folders
    {
        get
        {
            var data = new TheoryData<string, bool, bool>();
            foreach (var name in new[] { Tricky, $"Q&md {Made}&A", "100% %OS% ^x (1)" })
            {
                foreach (var asAdministrator in new[] { false, true })
                {
                    data.Add(name, asAdministrator, true);
                    data.Add(name, asAdministrator, false);
                }
            }

            return data;
        }
    }

    /// <summary>The ready-made command, but for the switch by which the window stays open.</summary>
    [Theory]
    [MemberData(nameof(Folders))]
    public async Task CommandPromptHere_RunsNothingOfTheNameOfTheFolder(string name, bool asAdministrator, bool isModern)
    {
        // Arrange
        var clicked = Directory.CreateDirectory(Path.Combine(_folder, name)).FullName;
        var line = ReadyMade.All.Single(item => item.Id == (asAdministrator ? "CommandPromptHereAsAdministrator" : "CommandPromptHere")).Command.Settings.Line;
        line.Arguments.Should().StartWith("/k ");
        line = line with { Arguments = $"/c {line.Arguments[3..]} & \"{_program.ExecutablePath}\"" };

        // Act
        var starts = await StartsOfAsync(line, MenuPlace.Directory, clicked, isModern);

        // Assert
        MadeFolders().Should().BeEmpty();
        if (IsExact(name, isModern))
            starts.Should().ContainSingle().Which.Folder.Should().Be(clicked);
    }

    public static TheoryData<string, string, bool, bool> Files
    {
        get
        {
            var data = new TheoryData<string, string, bool, bool>();
            foreach (var (name, arguments) in new[] { (Tricky, "\"%V\""), ($"Q&md {Made}&A.txt", "\"%V\""), ($"Q&md {Made}&A.txt", "%V"), ("%OS% 100% ^x (1)!.txt", "\"%V\"") })
            {
                foreach (var asAdministrator in new[] { false, true })
                {
                    data.Add(name, arguments, asAdministrator, true);
                    data.Add(name, arguments, asAdministrator, false);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Files))]
    public async Task BatchFile_GetsTheName_AndNothingOfItIsRun(string name, string arguments, bool asAdministrator, bool isModern)
    {
        // Arrange
        var batch = Path.Combine(_folder, "my tool.bat");
        await File.WriteAllTextAsync(batch, $"@\"%~dp0{Path.GetFileName(_program.ExecutablePath)}\" %*", TestContext.Current.CancellationToken);
        var clicked = Path.Combine(_folder, name);

        // Act
        var starts = await StartsOfAsync(new CommandLine(batch, $"-x {arguments} end", asAdministrator), MenuPlace.AllFiles, clicked, isModern);

        // Assert
        MadeFolders().Should().BeEmpty();
        if (IsExact(name, isModern))
            starts.Should().ContainSingle().Which.Arguments.Should().Equal("-x", clicked, "end");
    }

    public static TheoryData<string, string, string, bool> Lines
    {
        get
        {
            var data = new TheoryData<string, string, string, bool>();
            foreach (var isModern in new[] { true, false })
            {
                foreach (var name in new[] { "a.txt", $"Q&md {Made}&A.txt" })
                {
                    data.Add("/c \"cd /d %W && \"{program}\" %V\"", name, "{clicked}", isModern);
                    data.Add("/c \"\"{program}\" --x=%V\"", name, "--x={clicked}", isModern);
                    data.Add("/c \"\"{program}\" \"%V\"\"", name, "{clicked}", isModern);
                    data.Add("/c \"{program}\" %V", name, "{clicked}", isModern);
                    data.Add("/c \"{program}\" C:\\out\\%FileName%", name, $"C:\\out\\{name}", isModern);
                    data.Add("/c start /b \"\" \"{program}\" %V", name, "{clicked}", isModern);
                    data.Add("/c if not exist %V \"{program}\" %V", name, "{clicked}", isModern);
                }
            }

            return data;
        }
    }

    /// <summary>All of these cmd has always taken, for a name without a space or a sign.</summary>
    [Theory]
    [MemberData(nameof(Lines))]
    public async Task LineWithPathsOutsideOfMarks_StillStartsItsProgram_WithTheWholeName(string line, string name, string argument, bool isModern)
    {
        // Arrange
        var clicked = Path.Combine(_folder, name);
        var command = new CommandLine(@"%SystemRoot%\System32\cmd.exe", line.Replace("{program}", _program.ExecutablePath.Replace("%", "%%", StringComparison.Ordinal), StringComparison.Ordinal));

        // Act
        var starts = await StartsOfAsync(command, MenuPlace.AllFiles, clicked, isModern);

        // Assert
        MadeFolders().Should().BeEmpty();
        starts.Should().ContainSingle().Which.Arguments.Should().Equal(argument.Replace("{clicked}", clicked, StringComparison.Ordinal));
    }

    public static TheoryData<string, string, string, bool> WholeLines
    {
        get
        {
            var data = new TheoryData<string, string, string, bool>();
            foreach (var isModern in new[] { true, false })
            {
                foreach (var name in new[] { "a.txt", "my a.txt", $"Q&md {Made}&A.txt" })
                {
                    data.Add("/c \"{program} -i \"%V\" \"%V.mp3\"\"", name, "-i|{clicked}|{clicked}.mp3", isModern);
                    data.Add("/s /c \"{program} \"%V\" & rem\"", name, "{clicked}", isModern);
                    data.Add("/c \"\"{program}\" \"%V\"\"", name, "{clicked}", isModern);
                    data.Add("/c \"{program}\" \"%V\"", name, "{clicked}", isModern);
                    data.Add("/c \"{program} \" \" \"%V\"\"", name, " |{clicked}", isModern);
                }
            }

            return data;
        }
    }

    /// <summary>Without its extension a program looks like the beginning of a path, and what follows it like the rest.</summary>
    /// <param name="arguments">Parted by a bar.</param>
    [Theory]
    [MemberData(nameof(WholeLines))]
    public async Task MarksAroundTheLine_GoWhereCmdTakesThemAway_AlsoWithAProgramWithoutItsExtension(string line, string name, string arguments, bool isModern)
    {
        // Arrange
        using var program = new ArgumentsProgram("Program");
        var clicked = Path.Combine(_folder, name);
        var command = new CommandLine(@"%SystemRoot%\System32\cmd.exe", line.Replace("{program}", Path.ChangeExtension(program.ExecutablePath, null), StringComparison.Ordinal));

        // Act
        var starts = await StartsOfAsync(command, MenuPlace.AllFiles, clicked, isModern, program: program);

        // Assert
        MadeFolders().Should().BeEmpty();
        starts.Should().ContainSingle().Which.Arguments.Should().Equal(arguments.Replace("{clicked}", clicked, StringComparison.Ordinal).Split('|'));
    }

    /// <summary>Behind a sign of cmd the path of a second file would be a command.</summary>
    [Theory]
    [InlineData("/c echo \"%V\"| \"{program}\" end", "end")]
    [InlineData("/c for %%x in (\"%V\") do \"{program}\" %%x", "{one}|{two}")]
    [InlineData("/c (\"{program}\" \"%V\")", "{one} {two}")]
    [InlineData("/c \"{program}\" \"%V\">nul&rem", "{one} {two}")]
    public async Task SeveralBatchFilesAtOnce_AreNamedInTheLine_AndNotStarted(string line, string expected)
    {
        // Arrange
        var files = new[] { "one.cmd", "two.cmd" }.Select(name => Path.Combine(_folder, name)).ToList();
        files.ForEach(file => File.WriteAllText(file, $"@md \"%~dp0{Made}\""));
        Add(new CommandLine(@"%SystemRoot%\System32\cmd.exe", line.Replace("{program}", _program.ExecutablePath.Replace("%", "%%", StringComparison.Ordinal), StringComparison.Ordinal)), [MenuPlace.AllFiles], SelectionLimit.Together);
        var arguments = expected.Replace("{one}", $"\"{files[0]}\"", StringComparison.Ordinal).Replace("{two}", $"\"{files[1]}\"", StringComparison.Ordinal).Split('|');

        // Act
        var starts = await _program.StartsOfAsync(arguments.Length, () => OpenedMenu.ForAsync(_registry, "Tool", options: [], [.. files.Select(file => ("file", file))]));

        // Assert
        MadeFolders().Should().BeEmpty();
        starts.Select(start => string.Join(' ', start.Arguments)).Should().Equal(arguments.Select(argument => argument.Replace("\"", "", StringComparison.Ordinal)));
    }

    public static TheoryData<string, string, string, bool> Forms
    {
        get
        {
            var data = new TheoryData<string, string, string, bool>();
            foreach (var isModern in new[] { true, false })
            {
                foreach (var name in new[] { "a", $"Q&md {Made}&" })
                {
                    // Around a whole line cmd takes the marks away.
                    data.Add("/c \"%V --x\"", $"{name}.cmd", "--x", isModern);
                    data.Add("/c \"%V -y & rem\"", $"{name}.cmd", "-y", isModern);
                    data.Add("/k \"%V & exit\"", $"{name}.cmd", "", isModern);
                    data.Add("/c for /f \"delims=\" %%x in (%V) do \"{program}\" %%x", $"{name}.txt", "one|two", isModern);
                    data.Add("/c for /f %%x in (%V) do \"{program}\" %%x", $"{name}.txt", "one|two", isModern);
                    data.Add("/c if exist %V\\nul \"{program}\" folder", name, "folder", isModern);
                    data.Add("/c if exist %V\\sub.txt \"{program}\" file", name, "file", isModern);
                    data.Add("/c if not exist %V\\nul \"{program}\" file", $"{name}.txt", "file", isModern);
                }
            }

            return data;
        }
    }

    /// <summary>What some forms do is not the same with marks around the path, unless the line is written for them.</summary>
    /// <param name="arguments">What the program gets, one start behind the other.</param>
    [Theory]
    [MemberData(nameof(Forms))]
    public async Task LineThatReadsThePathItself_DoesWhatItDoesWithoutMarks(string line, string name, string arguments, bool isModern)
    {
        // Arrange
        var clicked = Path.Combine(_folder, name);
        if (Path.HasExtension(name))
        {
            await File.WriteAllTextAsync(clicked, name.EndsWith(".cmd", StringComparison.Ordinal) ? $"@\"%~dp0{Path.GetFileName(_program.ExecutablePath)}\" %*" : "one\r\ntwo\r\n", TestContext.Current.CancellationToken);
        }
        else
        {
            Directory.CreateDirectory(clicked);
            await File.WriteAllTextAsync(Path.Combine(clicked, "sub.txt"), "", TestContext.Current.CancellationToken);
        }

        var command = new CommandLine(@"%SystemRoot%\System32\cmd.exe", line.Replace("{program}", _program.ExecutablePath.Replace("%", "%%", StringComparison.Ordinal), StringComparison.Ordinal));
        var expected = arguments.Split('|');

        // Act
        var starts = await StartsOfAsync(command, Path.HasExtension(name) ? MenuPlace.AllFiles : MenuPlace.Directory, clicked, isModern, expected.Length);

        // Assert
        MadeFolders().Should().BeEmpty();
        starts.Select(start => string.Join(' ', start.Arguments)).Should().Equal(expected);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Start_OpensWhatWasClicked_AndTakesItForNoTitle(bool isModern)
    {
        // Act
        var starts = await StartsOfAsync(new CommandLine(@"%SystemRoot%\System32\cmd.exe", "/c start /b %V"), MenuPlace.AllFiles, _program.ExecutablePath, isModern);

        // Assert
        starts.Should().ContainSingle().Which.Arguments.Should().BeEmpty();
    }

    [Theory]
    [InlineData("dir /b /ad %V", true)]
    [InlineData("dir /b /ad %V", false)]
    [InlineData("cmd /c dir /b /ad %V", true)]
    [InlineData("cmd /c dir /b /ad %V", false)]
    [InlineData("pushd \"%V\" & dir /b /ad", true)]
    [InlineData("pushd \"%V\" & dir /b /ad", false)]
    [InlineData("(for /f \"delims=\" %%x in ('dir /b /ad %V') do @echo %%x)", true)]
    [InlineData("(for /f \"delims=\" %%x in ('dir /b /ad %V') do @echo %%x)", false)]
    [InlineData("cd /d %V & dir /b /ad", true)]
    [InlineData("cd /d %V & dir /b /ad", false)]
    public async Task CommandOfCmd_FindsTheRootOfADrive_AndAProgramGetsIt(string line, bool isModern)
    {
        // Arrange
        var list = Path.Combine(_folder, "list.txt");
        var root = Path.GetPathRoot(Environment.SystemDirectory)!;
        var command = new CommandLine(@"%SystemRoot%\System32\cmd.exe", $"/c {line} > \"{list.Replace("%", "%%", StringComparison.Ordinal)}\" & \"{_program.ExecutablePath.Replace("%", "%%", StringComparison.Ordinal)}\" %V");

        // Act
        var starts = await StartsOfAsync(command, MenuPlace.Drive, root, isModern);

        // Assert
        starts.Should().ContainSingle().Which.Arguments.Should().ContainSingle().Which.Should().Match(got => Path.GetFullPath(got) == root);
        (await File.ReadAllLinesAsync(list, TestContext.Current.CancellationToken)).Should().Contain("Windows");
    }

    /// <summary>The same commands chosen in the menu of Windows itself.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClassicMenu_RunsNothingOfTheName(bool isBatch)
    {
        // Arrange
        var batch = Path.Combine(_folder, "my tool.bat");
        await File.WriteAllTextAsync(batch, $"@\"%~dp0{Path.GetFileName(_program.ExecutablePath)}\" %*", TestContext.Current.CancellationToken);
        var line = isBatch ? new CommandLine(batch, "%V") : new CommandLine(@"%SystemRoot%\System32\cmd.exe", $"/c pushd \"%V\" & \"{_program.ExecutablePath}\"");
        Add(line, [MenuPlace.Directory], SelectionLimit.Fifteen, CommandMenus.Classic);
        var (usual, tricky) = (Directory.CreateDirectory(Path.Combine(_folder, "Q&A 100% (1)")).FullName, Directory.CreateDirectory(Path.Combine(_folder, Tricky)).FullName);

        // Act
        var ofUsual = await _program.StartsOfAsync(1, () => Task.Run(() => ClassicMenu.StartUnseen(_registry, usual, "Tool", MenuPlace.Directory)));
        var both = await _program.StartsOfAsync(2, () => Task.Run(() => ClassicMenu.StartUnseen(_registry, tricky, "Tool", MenuPlace.Directory)));

        // Assert
        (isBatch ? ofUsual.Single().Arguments.Single() : ofUsual.Single().Folder).Should().Be(usual);
        both.Should().HaveCountGreaterThan(1);
        MadeFolders().Should().BeEmpty();
    }

    /// <summary>What the form says of such a line: no marks help, because the second cmd fills in the variable with a line of its own.</summary>
    [Theory]
    [InlineData("cmd /c type \"%V\"", true)]
    [InlineData("cmd /c type \"%V\"", false)]
    [InlineData("for /f %%x in ('type \"%V\"') do @echo %%x", true)]
    [InlineData("for /f %%x in ('type \"%V\"') do @echo %%x", false)]
    [InlineData("set \"f=%V\"& echo %%f%%| findstr x", true)]
    [InlineData("set \"f=%V\"& echo %%f%%| findstr x", false)]
    public async Task SecondCmd_RunsWhatIsInTheName(string line, bool isModern)
    {
        // Arrange
        var clicked = Path.Combine(_folder, Tricky);
        await File.WriteAllTextAsync(clicked, "", TestContext.Current.CancellationToken);
        var command = new CommandLine(@"%SystemRoot%\System32\cmd.exe", $"/c ({line}) & \"{_program.ExecutablePath.Replace("%", "%%", StringComparison.Ordinal)}\"");

        // Act
        await StartsOfAsync(command, MenuPlace.AllFiles, clicked, isModern);

        // Assert
        MadeFolders().Should().NotBeEmpty();
    }

    /// <summary>Why this app does not leave it to Windows to start a batch file as an administrator: a file only has to be called so.</summary>
    [Fact]
    public async Task BatchFileOfAnAdministrator_AsWindowsStartsIt_RunsWhatIsInTheName()
    {
        // Arrange
        var batch = Path.Combine(_folder, "my tool.bat");
        await File.WriteAllTextAsync(batch, "@rem", TestContext.Current.CancellationToken);
        using var key = Registry.ClassesRoot.OpenSubKey(@"batfile\shell\runas\command")!;
        var command = $"{key.GetValue("")}".Replace("%1", batch, StringComparison.Ordinal).Replace("%*", $"\"{Path.Combine(_folder, $"Q&md {Made}&A.txt")}\"", StringComparison.Ordinal);
        command.Should().StartWithEquivalentOf(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "%1 and %* are all there is to fill in");

        // Act
        var end = command.IndexOf(' ', StringComparison.Ordinal);
        using var process = Process.Start(new ProcessStartInfo(command[..end], command[end..]) { CreateNoWindow = true, WorkingDirectory = _folder })!;
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        // Assert
        MadeFolders().Should().NotBeEmpty();
    }

    /// <summary>Without the parts cmd would say in a window that closes at once that the line is too long, and do nothing.</summary>
    [Fact]
    public async Task BatchFileForHundredsOfFiles_GetsThemAll()
    {
        // Arrange
        var batch = Path.Combine(_folder, "my tool.bat");
        await File.WriteAllTextAsync(batch, $"@\"%~dp0{Path.GetFileName(_program.ExecutablePath)}\" %*", TestContext.Current.CancellationToken);
        var files = Enumerable.Range(0, 150).Select(index => $@"C:\{new string('x', 60)}\{index} 100%.txt").ToArray();
        Add(new CommandLine(batch, "\"%V\""), [MenuPlace.AllFiles], SelectionLimit.Together);

        // Act
        var starts = await _program.StartsOfAsync(2, () => OpenedMenu.ForAsync(_registry, "Tool", options: [], [.. files.Select(file => ("file", file))]));

        // Assert
        starts.SelectMany(start => start.Arguments).Should().BeEquivalentTo(files);
    }

    /// <summary>In the classic menu nobody spells out the percent signs for cmd. What stands between two of them comes as the value of that variable, when there is one.</summary>
    private static bool IsExact(string name, bool isModern) => isModern || !name.Contains("%OS%", StringComparison.Ordinal) && name != Tricky;

    private async Task<List<(string Folder, string[] Arguments)>> StartsOfAsync(CommandLine line, MenuPlace place, string clicked, bool isModern, int count = 1, ArgumentsProgram? program = null)
    {
        program ??= _program;
        // Nothing flashes, and nobody is asked for rights. Of the way as an administrator the rest is the same. A console of its own opens in the terminal of the user,
        // whatever desktop it is meant for, unless it is to be hidden.
        if (line.NeedsPowerShell)
            line = line with { Window = CommandWindow.Hidden };
        if (isModern)
        {
            Add(line with { AsAdministrator = false }, [place], SelectionLimit.Fifteen);
            return await program.StartsOfAsync(count, () => OpenedMenu.ForAsync(_registry, "Tool", options: [], (place == MenuPlace.AllFiles ? "file" : "folder", clicked)));
        }

        return await program.StartsOfAsync(count, () =>
        {
            ArgumentsProgram.Start(line.For(place), place, clicked, _folder, startsIn: _folder);
            return Task.CompletedTask;
        });
    }

    private void Add(CommandLine line, IReadOnlyList<MenuPlace> places, SelectionLimit limit, CommandMenus menus = CommandMenus.Modern)
    {
        // The classic menu would have PowerShell hide the window, and the way through it is another one.
        var draft = new CommandDraft(new CommandSettings
        {
            Name = "Tool",
            Line = menus is CommandMenus.Modern ? line with { Window = CommandWindow.Hidden } : line,
            SelectionLimit = limit,
            Modern = new ModernSettings { WorkingFolder = _folder },
        });
        new ChangeWriter(_registry).Write(new CommandPlanner(_registry).Add(draft, places, Hive.CurrentUser, CommandPlanner.NewKeyName(draft), menus).Writes);
    }

    private IEnumerable<string> MadeFolders() => Directory.EnumerateDirectories(_folder, "*", SearchOption.AllDirectories).Where(folder => Path.GetFileName(folder) is "made" or "by" or "the" or "name" or Made);
}
