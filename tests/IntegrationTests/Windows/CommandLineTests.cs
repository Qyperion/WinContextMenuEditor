using AwesomeAssertions;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>A command as the app stores it, started for real: the program tells which arguments came through.</summary>
public sealed class CommandLineTests : IDisposable
{
    // Every letter a name can have that means something to Windows, to cmd or to PowerShell.
    private const string OddName = @"D:\Мої файли\it's $(calc) `x` & 100% %TEMP% [1] #a;^ 'є'.txt";
    private const string Folder = @"D:\Мої файли";
    private const string OddBase = "%Extension% %FileName% %V #; it's $n &100%";
    private const string OddFile = OddBase + ".txt";

    private readonly ArgumentsProgram _program = new("Програма 100% 'наша' [1]");

    public void Dispose() => _program.Dispose();

    [Theory]
    [InlineData("\"%V\"", OddName)]
    [InlineData("\"%1\" end", OddName, "end")]
    [InlineData("--in \"%W\\x\" \"--file=%V\"", "--in", Folder + @"\x", "--file=" + OddName)]
    [InlineData("50% 7%% \"100%\" \"%V\"", "50%", "7%", "100%", OddName)]
    [InlineData("\"%SystemDrive%\" 5% \"%V\"", "C:", "5%", OddName)]
    [InlineData("--title=\"a \\\"b\\\" c\" \"\" \"%V\"", "--title=a \"b\" c", "", OddName)]
    [InlineData("\"C:\\Temp\\\\\" \"%V\"", @"C:\Temp\", OddName)]
    [InlineData("\"https://x/%D0%9C%D0%BE\" \"%V\"", "https://x/%D0%9C%D0%BE", OddName)]
    [InlineData("\"https://x/a%20b%2Fc%F0%9F%98%80%D1\" \"%V\"", "https://x/a%20b%2Fc%F0%9F%98%80%D1", OddName)]
    [InlineData("%%SystemDrive%% \"%SystemDrive%\" %%FileName%%", "%SystemDrive%", "C:", "%FileName%")]
    [InlineData("")]
    public async Task ArgumentsForAExecutablePathComeThrough(string arguments, params string[] expected)
    {
        // Arrange
        var line = new CommandLine(_program.ExecutablePath, arguments);

        // Act
        var got = await _program.RunAsync(line.For(MenuPlace.AllFiles), MenuPlace.AllFiles, OddName, Folder);
        var gotByAdministrator = await _program.RunAsync((line with { AsAdministrator = true }).For(MenuPlace.AllFiles), MenuPlace.AllFiles, OddName, Folder);

        // Assert
        got.Should().Equal(expected.Select(OfThisComputer));
        gotByAdministrator.Should().Equal(got, "the way through PowerShell changes nothing");
    }

    /// <summary>What Windows cannot fill in itself, for a file that is called like all the signs in between.</summary>
    [Theory]
    [InlineData("\"%FileName%\"", OddFile)]
    [InlineData("\"%BaseName%\" \"%V\" \"%Extension%\"", OddBase, @"D:\Мої файли\" + OddFile, ".txt")]
    [InlineData("\"%V_%FileName%\"", @"D:\Мої файли\" + OddFile + "_" + OddFile)]
    [InlineData("--out=\"%W\\%basename% 100% %SystemDrive%.zip\" -x", @"--out=D:\Мої файли\" + OddBase + " 100% C:.zip", "-x")]
    public async Task PartsOfAName_ComeThrough(string arguments, params string[] expected)
    {
        // Arrange
        var line = new CommandLine(_program.ExecutablePath, arguments);

        // Act
        var got = await _program.RunAsync(line.For(MenuPlace.AllFiles), MenuPlace.AllFiles, @"D:\Мої файли\" + OddFile, @"D:\Мої файли");
        var gotByAdministrator = await _program.RunAsync((line with { AsAdministrator = true, Window = CommandWindow.Minimized }).For(MenuPlace.AllFiles), MenuPlace.AllFiles, @"D:\Мої файли\" + OddFile, @"D:\Мої файли");
        var launch = Launch.Of(new CommandSettings { Line = line }, new Selection([new SelectedItem(@"D:\Мої файли\" + OddFile, MenuPlace.AllFiles)], Count: 1)).Single();

        // Assert
        got.Should().Equal(expected.Select(argument => argument.Replace(" C:", $" {Environment.GetEnvironmentVariable("SystemDrive")}", StringComparison.Ordinal)));
        gotByAdministrator.Should().Equal(got);
        StartPreview.Split(launch.Arguments).Should().Equal(got, "the modern menu fills them in by itself, and to the same");
    }

    [Fact]
    public async Task FolderHasNoExtension_WhateverItIsCalled()
    {
        // Arrange
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(_program.ExecutablePath)!, "Version 1.5")).FullName;
        var line = new CommandLine(_program.ExecutablePath, "\"%BaseName%\" \"%Extension%\"");

        // Act
        var clicked = await _program.RunAsync(line.For(MenuPlace.Directory), MenuPlace.Directory, folder, Path.GetDirectoryName(folder)!);
        var inside = await _program.RunAsync(line.For(MenuPlace.DirectoryBackground), MenuPlace.DirectoryBackground, folder, folder);
        var drive = await _program.RunAsync(line.For(MenuPlace.Drive), MenuPlace.Drive, @"C:\", @"C:\");

        // Assert
        clicked.Should().Equal("Version 1.5", "");
        inside.Should().Equal("Version 1.5", "");
        drive.Should().Equal("C", "");
    }

    [Theory]
    [InlineData(CommandWindow.Usual, 1)]
    [InlineData(CommandWindow.Minimized, 2)]
    [InlineData(CommandWindow.Maximized, 3)]
    [InlineData(CommandWindow.Hidden, 0)]
    public async Task Window_StartsAsTheUserWants(CommandWindow window, int expected)
    {
        // Arrange
        var line = new CommandLine(_program.ExecutablePath, "--window", Window: window);

        // Act
        var got = await _program.RunAsync(line.For(MenuPlace.AllFiles), MenuPlace.AllFiles, OddName, Folder);

        // Assert
        got.Should().Equal("--window", $"{expected}");
    }

    /// <summary>PowerShell takes brackets for a pattern: it would find the other folder, or none, and then its own.</summary>
    [Theory]
    [InlineData(false, CommandWindow.Hidden, "\"%BaseName%.zip\"", "a [1].zip")]
    [InlineData(true, CommandWindow.Usual, "\"%V\"", null)]
    public async Task Program_StartsInTheFolderOfWhatWasClicked_WhateverItIsCalled(bool asAdministrator, CommandWindow window, string arguments, string? expected)
    {
        // Arrange
        var beside = Path.GetDirectoryName(Path.GetDirectoryName(_program.ExecutablePath))!;
        var (folder, _) = (Directory.CreateDirectory(Path.Combine(beside, "Photos [2024]")).FullName, Directory.CreateDirectory(Path.Combine(beside, "Photos 2")));
        var line = new CommandLine(_program.ExecutablePath, arguments, asAdministrator, window);
        var clicked = Path.Combine(folder, "a [1].txt");

        // Act
        var starts = await _program.StartsOfAsync(1, () =>
        {
            ArgumentsProgram.Start(line.For(MenuPlace.AllFiles), MenuPlace.AllFiles, clicked, folder, startsIn: folder);
            return Task.CompletedTask;
        });

        // Assert
        starts.Should().ContainSingle().Which.Folder.Should().Be(folder);
        starts[0].Arguments.Should().Equal(expected ?? clicked);
    }

    /// <summary>The question for the arguments is answered by the test.</summary>
    [Fact]
    public async Task ProgramThatIsRunWithArguments_IsTheOneThatWasClicked()
    {
        // Arrange
        var folder = Path.GetDirectoryName(_program.ExecutablePath)!;
        var clicked = Path.Combine(folder, "setup[1].exe");
        File.Copy(_program.ExecutablePath, clicked);
        File.Copy(Path.Combine(Environment.SystemDirectory, "hostname.exe"), Path.Combine(folder, "setup1.exe"));
        var line = ReadyMade.All.Single(item => item.Id == "RunWithArguments").Command.Settings.Line;
        const string question = "[Microsoft.VisualBasic.Interaction]::InputBox($n,$n)";
        line.Arguments.Should().Contain(question);
        line = line with { Arguments = line.Arguments.Replace(question, "'--typed'", StringComparison.Ordinal) };

        // Act
        var starts = await _program.StartsOfAsync(1, () =>
        {
            ArgumentsProgram.Start(line.For(MenuPlace.AllFiles), MenuPlace.AllFiles, clicked, folder, startsIn: folder);
            return Task.CompletedTask;
        });

        // Assert
        starts.Should().ContainSingle().Which.Folder.Should().Be(folder);
        starts[0].Arguments.Should().Equal("--typed");
    }

    /// <summary>What a program really gets, for the preview to show the same.</summary>
    [Fact]
    public async Task Preview_TakesArgumentsApartAsPrograms()
    {
        // Arrange
        string[] lines =
        [
            "", " ", "a b  c", "\"a b\" c", "a\"b c\"d", "\"\"", "\"\" x", @"C:\", @"\\server\share x", @"""C:\"" x""", @"""C:\\"" x", @"a\\\""b c", @"a\\\\""b c"" d", "\"a \"\"b\"\" c\" d",
            "a\tb", "\"not closed x", @"--in=""C:\a b\\"" -y", "\"\"\"\"", "\"\"\"a b\"\"\" c",
        ];

        foreach (var line in lines)
        {
            // Act
            var got = await _program.RunAsync(RegistryValue.OfText($"\"{_program.ExecutablePath}\" {line}"), MenuPlace.AllFiles, OddName, Folder);

            // Assert
            StartPreview.Split(line).Should().Equal(got, "of {0}", line);
        }
    }

    [Theory]
    [InlineData("Drive", @"C:\", @"C:\")]
    [InlineData("Directory", @"C:\Мої файли", @"C:\")]
    [InlineData(@"Directory\Background", @"C:\", @"C:\")]
    [InlineData(@"Directory\Background", @"C:\Мої файли", @"C:\Мої файли")]
    [InlineData("DesktopBackground", @"C:\Стіл", @"C:\Стіл")]
    public async Task PathOfAFolder_StaysAPathOfItsOwn(string place, string clicked, string folder)
    {
        // Arrange
        var line = new CommandLine(_program.ExecutablePath, "\"%V\" \"--in=%W\" \"%1\" end");

        // Act
        var got = await _program.RunAsync(line.For(new MenuPlace(place)), new MenuPlace(place), clicked, folder);

        // Assert
        got.Should().HaveCount(4, "a path that ends with a backslash would take the quotation mark and the next argument with it");
        got.Select(argument => Path.GetFullPath(argument.Replace("--in=", "", StringComparison.Ordinal)))
            .Take(3).Should().Equal(clicked, folder, clicked);
        got[^1].Should().Be("end");
    }

    [Fact]
    public async Task SeveralFiles_AreGivenEachToAProgramOfItsOwn()
    {
        // Arrange
        string[] files = [OddName, @"C:\a b.txt", @"C:\Перший.txt"];
        var stored = new CommandLine(_program.ExecutablePath, "\"%V\" %*").For(MenuPlace.AllFiles);

        // Act
        List<string[]> got = [];
        foreach (var file in files)
            got.Add(await _program.RunAsync(stored, MenuPlace.AllFiles, file, Folder));

        // Assert
        got.Should().BeEquivalentTo(files.Select(file => new[] { file }), options => options.WithStrictOrdering());
    }

    /// <summary>The terminal takes a semicolon for the start of another command, unless there is a backslash before it.</summary>
    [Theory]
    [InlineData("TerminalHere", @"C:\a;calc.exe;$(b) 'c'", @"C:\a\;calc.exe\;$(b) 'c'\.")]
    [InlineData("TerminalHereAsAdministrator", @"C:\a;calc.exe", @"C:\a\;calc.exe\.")]
    [InlineData("TerminalHere", @"C:\", @"C:\")]
    public async Task TerminalInAFolder_StartsNothingThatTheFolderIsCalled(string id, string clicked, string expected)
    {
        // Arrange
        using var terminal = new ArgumentsProgram("Terminal");
        var place = clicked.Length > 3 ? MenuPlace.Directory : MenuPlace.Drive;
        var settings = ReadyMade.All.Single(item => item.Id == id).Command.Settings;
        settings = settings with { Line = settings.Line with { Arguments = settings.Line.Arguments.Replace(@"$env:LOCALAPPDATA\Microsoft\WindowsApps\wt.exe", terminal.ExecutablePath, StringComparison.Ordinal) } };
        var launch = Launch.Of(settings, new Selection([new SelectedItem(clicked, place)], Count: 1)).Single();

        // Act
        var got = await terminal.RunAsync(settings.Line.For(place), place, clicked, @"C:\");
        var gotInModernMenu = await terminal.RunAsync(RegistryValue.OfText($"\"{launch.Program}\" {launch.Arguments}"), place, clicked, @"C:\");

        // Assert
        foreach (var arguments in new[] { got, gotInModernMenu })
        {
            arguments.Should().HaveCount(2).And.HaveElementAt(0, "-d");
            Path.GetFullPath(arguments[1]).Should().Be(Path.GetFullPath(expected));
            arguments[1].Should().EndWith(@"\.", "a path that ends with a backslash alone would take the quotation mark with it");
        }
    }

    /// <summary>The number of the profile goes before the folder, and what is done to the path of that stays as it is.</summary>
    [Theory]
    [InlineData(false, @"C:\a;calc.exe;$(b) 'c'", @"C:\a\;calc.exe\;$(b) 'c'\.")]
    [InlineData(true, @"C:\a;calc.exe", @"C:\a\;calc.exe\.")]
    [InlineData(false, @"C:\", @"C:\")]
    public async Task TerminalWithAProfile_GetsItsNumber_AndTheFolder(bool asAdministrator, string clicked, string expected)
    {
        // Arrange
        const string profile = "{2ece5bfe-50ed-5f3a-ab87-5cd4baafed2b}";
        const string family = "Microsoft.WindowsTerminal_8wekyb3d8bbwe";
        using var terminal = new ArgumentsProgram("Terminal");
        var place = clicked.Length > 3 ? MenuPlace.Directory : MenuPlace.Drive;
        var chosen = (new TerminalEdition(family, IsPreview: false, TerminalSettingsState.Read, []), new TerminalProfile(new Guid(profile), "Git Bash; calc.exe"));
        var settings = ((CommandDraft)TerminalProfiles.ToDraft([chosen], asAdministrator, "", name => name, Infrastructure.Windows.AppIcons.OfUser)).Settings;
        settings = settings with { Line = settings.Line with { Arguments = settings.Line.Arguments.Replace($@"$env:LOCALAPPDATA\Microsoft\WindowsApps\{family}\wt.exe", terminal.ExecutablePath, StringComparison.Ordinal).Replace("-Verb RunAs ", "", StringComparison.Ordinal) } };

        // Act
        var got = await terminal.RunAsync(settings.Line.For(place), place, clicked, @"C:\");

        // Assert
        got.Should().HaveCount(4);
        got[..3].Should().Equal("-p", profile, "-d");
        Path.GetFullPath(got[3]).Should().Be(Path.GetFullPath(expected));
    }

    private static string OfThisComputer(string argument) => argument is "C:" ? Environment.GetEnvironmentVariable("SystemDrive")! : argument;
}
