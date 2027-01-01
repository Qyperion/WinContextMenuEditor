using AwesomeAssertions;

using Microsoft.Win32;

using System.IO.Compression;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>Commands as the app writes them, through the library Explorer gets: from the key to the program that starts.</summary>
public sealed class ModernMenuTests : IDisposable
{
    private const string OddName = @"D:\Мої файли\it's $(calc) `x` & 100% %TEMP% [1] #a;^ 'є'.txt";

    private readonly TemporaryRegistry _registry = new();
    private readonly ArgumentsProgram _program = new("Програма 100% 'наша' [1]");

    public ModernMenuTests() => _registry.Write(new RegistryLocation(Hive.CurrentUser, @"Software\Classes"));

    public void Dispose()
    {
        _registry.Dispose();
        _program.Dispose();
    }

    [Theory]
    [InlineData("\"%V\"", OddName)]
    [InlineData("\"%1\" end", OddName, "end")]
    [InlineData("--in \"%W\\x\" \"--file=%V\"", "--in", @"D:\Мої файли\x", "--file=" + OddName)]
    [InlineData("50% 7%% \"100%\" \"%V\"", "50%", "7%", "100%", OddName)]
    [InlineData("\"%SystemDrive%\" 5% \"%V\"", "C:", "5%", OddName)]
    [InlineData("--title=\"a \\\"b\\\" c\" \"\" \"%V\"", "--title=a \"b\" c", "", OddName)]
    [InlineData("\"C:\\Temp\\\\\" \"%V\"", @"C:\Temp\", OddName)]
    [InlineData("\"%V\" %*", OddName)]
    [InlineData("")]
    public async Task ArgumentsForAFile_ComeThrough(string arguments, params string[] expected)
    {
        // Act
        var starts = await StartAsync(arguments, SelectionLimit.Fifteen, count: 1, ("file", OddName));

        // Assert
        starts.Should().ContainSingle().Which.Arguments.Should().Equal(expected.Select(argument => argument is "C:" ? Environment.GetEnvironmentVariable("SystemDrive")! : argument));
    }

    [Theory]
    [InlineData("folder", @"C:\", @"C:\")]
    [InlineData("folder", @"C:\Мої файли", @"C:\")]
    [InlineData("folder", @"\\server\share\Мої файли", @"\\server\share")]
    [InlineData("space", @"C:\", @"C:\")]
    [InlineData("space", @"C:\Мої файли", @"C:\Мої файли")]
    [InlineData("space", @"\\server\share\Мої файли", @"\\server\share\Мої файли")]
    [InlineData("desktop", @"C:\Стіл", @"C:\Стіл")]
    public async Task PathOfAFolder_StaysAPathOfItsOwn(string kind, string clicked, string folder)
    {
        // Act
        var starts = await StartAsync("\"%V\" \"--in=%W\" \"%1\" end", SelectionLimit.Fifteen, count: 1, (kind, clicked));

        // Assert
        starts.Single().Arguments.Should().Equal(clicked, "--in=" + folder, clicked, "end");
    }

    /// <summary>Some file managers do so, both while the menu opens and once a command is chosen.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ArrayWithNothingInIt_IsTheEmptySpaceOfTheFolder(bool hasSeveral)
    {
        // Arrange
        if (hasSeveral)
            Add("Other", OwnPackage.Places);
        Add("Tool", OwnPackage.Places, arguments: "\"%V\"");

        // Act
        var starts = await _program.StartsOfAsync(1, () => OpenedMenu.ForAsync(_registry, "Tool", ["--empty"], ("space", @"C:\Мої файли")));

        // Assert
        starts.Single().Arguments.Should().Equal(@"C:\Мої файли");
    }

    [Theory]
    [InlineData("file", false)]
    [InlineData("file", true)]
    [InlineData("folder", false)]
    [InlineData("folder", true)]
    [InlineData("space", false)]
    [InlineData("space", true)]
    public async Task FileManagerThatDoesNotTellItsWindow_ShowsTheCommands_AndStartsThem(string kind, bool hasSeveral)
    {
        // Arrange
        if (hasSeveral)
            Add("Other", OwnPackage.Places);
        Add("Tool", OwnPackage.Places, arguments: "\"%V\"");

        // Act
        var starts = await _program.StartsOfAsync(1, () => OpenedMenu.ForAsync(_registry, "Tool", ["--file-manager"], (kind, @"C:\Мої файли")));

        // Assert
        starts.Single().Arguments.Should().Equal(@"C:\Мої файли");
    }

    /// <summary>So it is in newer versions of Windows. Taken for that of a file manager, it would have the command twice: it has one by a key of its own.</summary>
    [Fact]
    public async Task ClassicMenuThatDoesNotTellItsWindow_IsKnownByItsQuestions()
    {
        // Arrange
        Add("Tool", OwnPackage.Places);

        // Act
        var lines = await OpenedMenu.ForAsync(_registry, start: null, ["--classic", "--file-manager"], ("file", @"C:\x"));

        // Assert
        lines.Should().BeEmpty();
    }

    /// <summary>Explorer opens an archive like a folder, but it is a file: no program could start in it.</summary>
    [Fact]
    public async Task OpenArchive_IsNoFolder()
    {
        // Arrange
        using var folder = new TemporaryFolder();
        var archive = folder.PathOf("a.zip");
        ZipFile.CreateFromDirectory(Directory.CreateDirectory(folder.PathOf("in")).FullName, archive);
        Add("Tool", OwnPackage.Places);

        // Act & Assert
        (await OpenAsync(isClassic: false, ("archive", archive))).Should().BeEmpty();
        (await OpenAsync(isClassic: false, ("file", archive))).Should().Equal("Tool | ");
        (await OpenAsync(isClassic: false, ("space", folder.PathOf("in")))).Should().Equal("Tool | ");
        (await OpenAsync(isClassic: false, ("folder", folder.PathOf("a folder.zip")))).Should().Equal(["Tool | "], "a folder may be called so");
    }

    [Theory]
    [InlineData("desktop", false, false)]
    [InlineData("file", true, false)]
    [InlineData("folder", true, false)]
    [InlineData("space", false, true)]
    [InlineData("file", false, true)]
    public async Task CommandForExplorerWindowsOnly_IsNotOnTheDesktop(string kind, bool isOnDesktop, bool isShown)
    {
        // Arrange
        Add("Tool", OwnPackage.Places, isOnlyInExplorer: true);

        // Act
        var lines = await OpenedMenu.ForAsync(_registry, start: null, isOnDesktop ? ["--on-desktop"] : [], (kind, @"C:\x"));

        // Assert
        lines.Should().Equal(isShown ? ["Tool | "] : []);
    }

    /// <summary>Without a window of its own the question of Windows for the rights of an administrator may stay behind that of the menu, too.</summary>
    [Theory]
    [InlineData(".exe")]
    [InlineData(".bat")]
    public async Task WhatWindowsSays_BelongsToTheWindowOfTheMenu(string extension)
    {
        // Arrange
        Add("Gone", OwnPackage.Places, program: @"C:\No such folder\gone" + extension);

        // Act
        var lines = await OpenedMenu.ForAsync(_registry, "Gone", ["--message"], ("file", OddName));

        // Assert
        lines.Should().Equal("Gone | ", "message of The menu");
    }

    [Fact]
    public async Task EntryOfTheSubmenu_KnowsTheEmptySpaceToo()
    {
        // Arrange
        Add("Other", OwnPackage.Places);

        // Act
        var starts = await StartAsync("\"%V\" \"%W\"", SelectionLimit.Fifteen, count: 1, ("space", @"C:\Мої файли"));

        // Assert
        starts.Single().Arguments.Should().Equal(@"C:\Мої файли", @"C:\Мої файли");
    }

    [Fact]
    public async Task SeveralFiles_AreGivenEachToAProgram_OrAllToOne()
    {
        // Arrange
        string[] files = [OddName, @"C:\a b.txt", @"\\server\share\Перший.txt"];
        var clicked = files.Select(file => ("file", file)).ToArray();

        // Act
        var forEach = await StartAsync("\"%V\"", SelectionLimit.Fifteen, files.Length, clicked);
        using var other = new ModernMenuTests();
        var together = await other.StartAsync("-x \"%V\"", SelectionLimit.Together, count: 1, clicked);

        // Assert
        forEach.Select(start => start.Arguments).Should().BeEquivalentTo(files.Select(file => new[] { file }));
        together.Single().Arguments.Should().Equal(["-x", .. files]);
    }

    [Fact]
    public async Task Program_StartsInTheFolderTheUserChose()
    {
        // Act
        var starts = await StartAsync("", SelectionLimit.Fifteen, count: 1, ("file", OddName));

        // Assert
        starts.Single().Folder.TrimEnd('\\').Should().Be(Environment.ExpandEnvironmentVariables(@"%SystemRoot%\System32"));
    }

    [Fact]
    public async Task Menu_ShowsWhatFits_WithTheIconOfTheTheme()
    {
        // Arrange
        Add("Перша & єдина", [MenuPlace.AllFiles], icon: @"C:\light.ico", iconOnDark: @"%SystemRoot%\dark.ico,-3");
        Add("Other", [MenuPlace.Directory, MenuPlace.DirectoryBackground]);
        Add("Third", [MenuPlace.Directory]);

        // Act & Assert
        (await OpenAsync(isClassic: false, ("file", OddName))).Should().Equal(@"Перша && єдина | C:\light.ico");
        (await OpenAsync(isClassic: false, ("space", @"C:\x"))).Should().Equal("Other | ");
        (await OpenAsync(isClassic: false, ("folder", @"C:\x"))).Should().Equal(
            $"WinContextMenuEditor | {Environment.ExpandEnvironmentVariables(@"%SystemRoot%\System32\imageres.dll")},-114", "\tOther | ", "\tThird | ");
        (await OpenAsync(isClassic: false, ("folder", @"C:\"))).Should().BeEmpty("a drive is no folder here");
        (await OpenAsync(isClassic: true, ("file", OddName))).Should().BeEmpty("the classic menu has commands of its own");

        _registry.Write(new RegistryLocation(Hive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"), ("AppsUseLightTheme", 0, RegistryValueKind.DWord));
        (await OpenAsync(isClassic: false, ("file", OddName))).Should().Equal($@"Перша && єдина | {Environment.GetEnvironmentVariable("SystemRoot")}\dark.ico,-3");
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task TreeBesideAFolder_HasTheCommands_InTheModernMenuOnly(bool isClassic, bool isShown)
    {
        // Arrange
        Add("Tool", [MenuPlace.Directory]);

        // Act
        var lines = await OpenedMenu.ForAsync(_registry, start: null, isClassic, isInTree: true, ("folder", @"C:\x"));

        // Assert
        lines.Should().Equal(isShown ? ["Tool | "] : Array.Empty<string>(), "both menus tell the window of the tree");
    }

    [Fact]
    public async Task WhatIsWrongInTheRegistry_IsLeftOut_AndKeepsNothingElseFromBeingShown()
    {
        // Arrange
        Add("Good", [MenuPlace.AllFiles]);
        Write("Empty");
        Write("Number", ("MUIVerb", 7, RegistryValueKind.DWord), ("Places", 7, RegistryValueKind.DWord), ("Order", "x", RegistryValueKind.String));
        Write("Expression", ("MUIVerb", "x", RegistryValueKind.String), ("Places", "*", RegistryValueKind.String), ("NamePattern", "((", RegistryValueKind.String));
        Write("Loop", ("MUIVerb", "x", RegistryValueKind.String), ("Places", "*", RegistryValueKind.String), ("ExtendedSubCommandsKey", "Loop", RegistryValueKind.String));
        _registry.Write(new RegistryLocation(Hive.CurrentUser, @"Software\Classes\Loop\shell\x"), ("ExtendedSubCommandsKey", "Loop", RegistryValueKind.String));

        // Act
        var lines = await OpenAsync(isClassic: false, ("file", OddName));

        // Assert
        lines.Should().Equal("Good | ");

        void Write(string name, params (string, object, RegistryValueKind)[] values) => _registry.Write(RegistryLocation.ModernCommands.Child(name), values);
    }

    private Task<string[]> OpenAsync(bool isClassic, params (string Kind, string Path)[] clicked) => OpenedMenu.ForAsync(_registry, start: null, isClassic, isInTree: false, clicked);

    private async Task<List<(string Folder, string[] Arguments)>> StartAsync(string arguments, SelectionLimit limit, int count, params (string Kind, string Path)[] clicked)
    {
        Add("Tool", OwnPackage.Places, arguments: arguments, limit: limit);
        return await _program.StartsOfAsync(count, () => OpenedMenu.ForAsync(_registry, "Tool", isClassic: false, isInTree: false, clicked));
    }

    private void Add(
        string name, IReadOnlyList<MenuPlace> places, string arguments = "", SelectionLimit limit = SelectionLimit.Fifteen, string icon = "", string iconOnDark = "", string? program = null,
        bool isOnlyInExplorer = false)
    {
        var draft = new CommandDraft(new CommandSettings
        {
            Name = name,
            Line = new CommandLine(program ?? _program.ExecutablePath, arguments),
            IsOnlyInExplorer = isOnlyInExplorer,
            Icon = icon,
            SelectionLimit = limit,
            // The clicked paths are not on this computer, and no program starts in a folder that is not there.
            Modern = new ModernSettings { IconOnDark = iconOnDark, WorkingFolder = @"%SystemRoot%\System32" },
        });
        new ChangeWriter(_registry).Write(new CommandPlanner(_registry).Add(draft, places, Hive.CurrentUser, CommandPlanner.NewKeyName(draft), CommandMenus.Modern).Writes);
    }
}
