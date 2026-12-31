using AwesomeAssertions;

using Microsoft.Win32;

using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.Infrastructure.Windows.Copies;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Copies;

/// <summary>The sets of commands that anybody can take from the repository, and add to it. Whoever opens one is told what it starts, but nobody reads each line.</summary>
public sealed class CommandSetTests : IDisposable
{
    /// <summary>By a name alone, or a path without a drive, Windows could start what lies in the folder that was clicked, and a folder of somebody is on no other computer.</summary>
    private static readonly string[] ProgramFolders = [@"%ProgramFiles%\", @"%ProgramFiles(x86)%\", @"%LOCALAPPDATA%\Programs\", @"%SystemRoot%\"];

    private static readonly string Folder = Path.Combine(Root(), "commands");

    private readonly TemporaryRegistry _registry = new();

    public CommandSetTests()
    {
        _registry.Write(new RegistryLocation(Hive.CurrentUser, RegistryLocation.Classes));

        // As Windows has it: folders and drives are opened by the command of all folders.
        var classes = new RegistryLocation(Hive.LocalMachine, RegistryLocation.Classes);
        foreach (var place in new[] { "Directory", "Drive" })
            _registry.Write(classes.Child($@"{place}\shell"), ("", "none", RegistryValueKind.String));
        _registry.Write(classes.Child(@"Folder\shell\open\command"), ("", @"%SystemRoot%\Explorer.exe", RegistryValueKind.ExpandString));
    }

    public static TheoryData<string> Sets => [.. Directory.GetFiles(Folder, $"*{MenuCopyFile.Extension}").Select(file => Path.GetFileName(file))];

    public void Dispose() => _registry.Dispose();

    [Theory]
    [MemberData(nameof(Sets))]
    public void Set_HoldsOnlyCommandsOfTheUser_AndNothingOfWhoMadeIt(string name)
    {
        // Act
        var opened = MenuCopyFile.Read(Path.Combine(Folder, name));

        // Assert
        (opened.Copy.IsPartial, opened.Copy.Origin.Computer).Should().Be((true, ""));
        File.ReadAllText(Path.Combine(Folder, name)).Should().NotContain("\"seal\"", "it says which user has made the file");
        opened.Copy.Items.Should().NotBeEmpty().And.AllSatisfy(item => (item switch
        {
            CopiedClassic classic => classic.Name.StartsWith(OwnCommand.KeyPrefix, StringComparison.Ordinal) && classic.Blocked.Count == 0 && classic.Parts.All(part => part is { IsForAll: false, IsAside: false }),
            CopiedModern => true,
            _ => false,
        }).Should().BeTrue());
    }

    [Theory]
    [MemberData(nameof(Sets))]
    public void Set_IsRestored_AndEachCommandStartsAProgramFromItsUsualFolder(string name)
    {
        // Arrange
        var copy = MenuCopyFile.Read(Path.Combine(Folder, name)).Copy;
        var comparer = new CopyComparer(_registry, Menus.NoFiles, new Shortcuts(), new FileTypes(), Menus.ReaderOf(_registry), new AppMenuSettings(_registry, new WindowsFiles()), @"C:\Users\Somebody");

        // Act
        var comparison = comparer.Compare(copy, isOwn: false);
        new ChangeWriter(_registry).Write(comparer.Plan(comparison, comparison.Differences, name).Writes);
        var commands = Menus.ReaderOf(_registry).Read(new CatalogScope()).OwnCommands;
        var reader = new CommandReader(_registry, new TextResources(), new WindowsFiles());
        var settings = commands.SelectMany(command => LinesOf(reader, CommandKey.Of(command.Parts))).ToList();

        // Assert
        comparison.Differences.Should().OnlyContain(difference => difference.CanBeRestored);
        commands.Should().NotBeEmpty().And.OnlyContain(command => command.State == MenuItemState.Enabled);
        settings.Should().NotBeEmpty().And.AllSatisfy(command => ProgramFolders.Any(folder => command.Line.Program.StartsWith(folder, StringComparison.OrdinalIgnoreCase) && !command.Line.Program.Contains("..", StringComparison.Ordinal))
            .Should().BeTrue($"{command.Name} starts {command.Line.Program}"));
    }

    [Theory]
    [MemberData(nameof(Sets))]
    public void Set_GoesToTheClassicMenuAlone_AndToTheOtherOneLater(string name)
    {
        // Arrange
        var copy = MenuCopyFile.Read(Path.Combine(Folder, name)).Copy;
        var comparer = new CopyComparer(_registry, Menus.NoFiles, new Shortcuts(), new FileTypes(), Menus.ReaderOf(_registry), new AppMenuSettings(_registry, new WindowsFiles()), @"C:\Users\Somebody");
        var commands = copy.Items.OfType<CopiedModern>().Count();

        // Act
        var classic = comparer.Compare(copy, isOwn: false).For(CommandMenus.Classic);
        new ChangeWriter(_registry).Write(comparer.Plan(classic, classic.Differences, name).Writes);
        var alone = Menus.ReaderOf(_registry).Read(new CatalogScope()).OwnCommands;
        var afterwards = comparer.Compare(copy, isOwn: false);
        var both = afterwards.For(CommandMenus.Both);
        new ChangeWriter(_registry).Write(comparer.Plan(both, both.Differences, name).Writes);
        var together = Menus.ReaderOf(_registry).Read(new CatalogScope()).OwnCommands;

        // Assert
        classic.Things.Should().HaveCount(commands, "a command is one line, wherever it is shown").And.OnlyContain(thing => thing[0].CanBeRestored);
        alone.Should().HaveCount(commands).And.OnlyContain(command => command.Parts.All(part => part is ShellVerb));
        afterwards.For(CommandMenus.Classic).Differences.Should().BeEmpty();
        both.Differences.Should().HaveCount(commands).And.OnlyContain(difference => difference.Copied is CopiedModern);
        together.Should().HaveCount(commands).And.OnlyContain(command => command.Parts.Any(part => part is ModernVerb) && command.Parts.Any(part => part is ShellVerb));
    }

    [Fact]
    public void EachSet_IsInTheListOfTheFolder()
    {
        // Act
        var list = File.ReadAllText(Path.Combine(Folder, "README.md"));

        // Assert
        Sets.Should().NotBeEmpty().And.AllSatisfy(set => list.Should().Contain($"({set.Data})"));
    }

    private static IEnumerable<CommandSettings> LinesOf(CommandReader reader, IReadOnlyList<CommandKey> keys)
    {
        var details = reader.Read(keys)!;
        if (!details.IsSubmenu)
            return [details.Settings];

        return keys.SelectMany(key => reader.ReadSubmenu(key)!.Entries.SelectMany(entry => LinesOf(reader, reader.KeysOf([key], entry))));
    }

    private static string Root()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "WinContextMenuEditor.slnx")))
            folder = Path.GetDirectoryName(folder) ?? throw new InvalidOperationException("The tests run outside of the repository.");
        return folder;
    }
}
