using AwesomeAssertions;

using Microsoft.Win32;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>A command another app has in the classic menu, and what was made of it for the modern one: both are chosen in a real menu.</summary>
public sealed class ClassicCommandsTests : IDisposable
{
    private readonly TemporaryRegistry _registry = new();
    private readonly ArgumentsProgram _program = new("Program of somebody");
    private readonly string _file;

    public ClassicCommandsTests()
    {
        _registry.Write(new RegistryLocation(Hive.CurrentUser, RegistryLocation.Classes));
        _file = Path.Combine(Path.GetDirectoryName(_program.ExecutablePath)!, "Мій файл 100% & it's.txt");
        File.WriteAllText(_file, "");
    }

    private ClassicCommands Commands => new(_registry, new TextResources(), new WindowsFiles(), new FileTypes());

    public void Dispose()
    {
        _registry.Dispose();
        _program.Dispose();
    }

    [Theory]
    [InlineData("\"%1\"")]
    [InlineData("\"%1\" %* end")]
    [InlineData("%L")]
    [InlineData("--in \"%W\\x\" \"--file=%V\" \"%2\" %D %0")]
    [InlineData("s=%S h=%H u=%U star=[%*] nine=[%9]")]
    [InlineData("%20 50% x %q 7%% \"%1\" end%")]
    [InlineData("%FileName% /x")]
    [InlineData("\"%SystemRoot%\\x\" \"%1\"", true)]
    [InlineData("--title=\"a \\\"b\\\" c\" \"\" \"%V\"")]
    [InlineData("\"%1_%USERNAME%.bak\"", true)]
    [InlineData("\"%1_%%random%%.bak\"")]
    [InlineData("\"%V_%USERNAME%.bak\"", true)]
    [InlineData("\"%l_%%random%%.bak\"")]
    [InlineData("\"%W_%USERNAME%\"", true)]
    [InlineData("\"%FOO_%USERNAME%\" %W_x", true)]
    [InlineData("")]
    public async Task ProgramGetsFromTheCopy_WhatItGetsFromTheOriginal(string arguments, bool isExpandable = false)
    {
        // Arrange
        Write("Tool", $"\"{_program.ExecutablePath}\" {arguments}", isExpandable);

        // Act
        var original = await _program.StartsOfAsync(1, () => Task.Run(() => ClassicMenu.Start(_registry, _file, "Tool", MenuPlace.AllFiles)));
        Save(Take("Tool"));
        var both = await _program.StartsOfAsync(2, () => OpenedMenu.ForAsync(_registry, "Tool", isClassic: false, isInTree: false, ("file", _file)));

        // Assert
        both[1].Arguments.Should().Equal(original.Single().Arguments);
    }

    [Fact]
    public async Task ProgramWithoutQuotationMarks_IsTheOneWindowsStarts()
    {
        // Arrange
        Write("Tool", $"{_program.ExecutablePath} \"%1\" /x");

        // Act
        var original = await _program.StartsOfAsync(1, () => Task.Run(() => ClassicMenu.Start(_registry, _file, "Tool", MenuPlace.AllFiles)));

        // Assert
        original.Single().Arguments.Should().Equal(_file, "/x");
        Take("Tool").Settings.Line.Should().Be(new CommandLine(_program.ExecutablePath, "\"%V\" /x"));
    }

    /// <summary>What a condition is taken for shows the command for the same files.</summary>
    [Fact]
    public void Condition_IsUnderstoodAsWindowsUnderstandsIt()
    {
        // Arrange
        string[] conditions =
        [
            "System.FileExtension:=\".txt\"", "System.FileExtension:=.TXT", "System.FileExtension:=\".jpg\" OR System.FileExtension:=\".txt\"", "System.FileExtension:=\".jpg\"", "System.FileExtension:=\".tx\"",
            "(System.FileExtension:=\".jpg\") OR (System.FileExtension:=\".txt\")", "System.ItemType:=\".txt\"", "System.FileName:\"*.txt\"", "System.FileName:*.txt", "System.FileName:~\"*.txt\"", "System.FileName:\"*.tx\"",
            "System.FileName:\"*.jpg\" OR System.FileName:\"*.txt\"",
        ];
        Write("Tool", $"\"{_program.ExecutablePath}\"");

        foreach (var condition in conditions)
        {
            // Act
            _registry.Write(KeyOf("Tool"), ("AppliesTo", condition, RegistryValueKind.String));
            var taken = Take("Tool");

            // Assert
            taken.Notes.Should().BeEmpty("of {0}", condition);
            taken.Settings.Files.ToTest()(_file).Should().Be(ClassicMenu.Of(_registry, _file, MenuPlace.AllFiles) is "Tool", "of {0}", condition);
        }
    }

    /// <summary>The modern menu shows every entry, so the user is told what Windows would hide.</summary>
    [Fact]
    public void ConditionOfAnEntry_HidesIt_AndIsTold()
    {
        // Arrange
        const string ofText = "System.FileExtension:=\".txt\"", ofPicture = "System.FileExtension:=\".jpg\"";
        const string neverThere = "{67A66362-050E-42ff-B241-82C1F51EA9B9}"; // tells of "Restore all items" that there is nothing to restore
        Write("Whole", "tool.exe");
        _registry.Write(KeyOf("Whole"), ("CommandStateHandler", neverThere, RegistryValueKind.String), ("CommandStateSync", "", RegistryValueKind.String));
        foreach (var submenu in new[] { "Tool", @"Tool\shell\more", @"Tool\shell\pictures" })
            _registry.Write(KeyOf(submenu), ("MUIVerb", submenu.Split('\\')[^1], RegistryValueKind.String), ("SubCommands", "", RegistryValueKind.String));
        foreach (var entry in new[] { "any", "code", "picture", "text", @"more\shell\deep picture", @"more\shell\deep text", @"pictures\shell\one" })
        {
            Write($@"Tool\shell\{entry}", $"\"{_program.ExecutablePath}\"");
            _registry.Write(KeyOf($@"Tool\shell\{entry}"), ("MUIVerb", entry.Split('\\')[^1], RegistryValueKind.String));
        }

        foreach (var (entry, condition) in new[] { ("picture", ofPicture), ("text", ofText), (@"more\shell\deep picture", ofPicture), (@"more\shell\deep text", ofText), ("pictures", ofPicture) })
            _registry.Write(KeyOf($@"Tool\shell\{entry}"), ("AppliesTo", condition, RegistryValueKind.String));
        _registry.Write(KeyOf(@"Tool\shell\code"), ("CommandStateHandler", neverThere, RegistryValueKind.String), ("CommandStateSync", "", RegistryValueKind.String));

        // Act
        var (menu, notes) = (ClassicMenu.Of(_registry, _file, MenuPlace.AllFiles), Take("Tool").Notes);

        // Assert
        menu.Should().Be("Tool(any code more(deep text) text)", "no code is asked about an entry");
        notes.Should().Equal(new TakenNote(TakenNoteKind.EntriesWithCondition,
            $"deep picture ({ofPicture}), deep text ({ofText}), picture ({ofPicture}), pictures ({ofPicture}), text ({ofText})"));
    }

    /// <summary>What is offered can be saved as it is, unless the user was told that something has to be said first.</summary>
    [Fact]
    public void CommandsOfThisComputer_AreReadyToBeSaved()
    {
        // Arrange
        var (registry, files) = (new WindowsRegistry(), new WindowsFiles());
        var catalog = Menus.ReaderOf(registry).Read(new CatalogScope(HasAllTypes: true));

        // Act
        var found = new ClassicCommands(registry, new TextResources(), files, new FileTypes()).All(catalog);

        // Assert
        found.SelectMany(command => command.Taken.Settings.Modern.TakenFrom.Split('\n')).Should().OnlyHaveUniqueItems();
        found.Should().AllSatisfy(command =>
        {
            var taken = command.Taken;
            taken.Places.Should().NotBeEmpty().And.BeSubsetOf(OwnPackage.Places);
            var problems = new CommandRules(files).Check(taken.Settings, before: null, hasProgram: !taken.IsSubmenu, taken.Places, choosesPlaces: true, CommandMenus.Modern).Where(problem => problem.IsFatal).Select(problem => problem.Kind);
            problems.Should().Equal(taken.Notes.Any(note => note.Kind is TakenNoteKind.ExtensionsUntold) ? [CommandProblemKind.ExtensionMissing] : Array.Empty<CommandProblemKind>(), "of {0}", command.Command.Id);
        });
    }

    private static RegistryLocation KeyOf(string name) => new(Hive.CurrentUser, $@"{RegistryLocation.Classes}\*\shell\{name}");

    private void Write(string name, string command, bool isExpandable = false)
    {
        _registry.Write(KeyOf(name), ("", name, RegistryValueKind.String));
        _registry.Write(KeyOf(name).Child("command"), ("", command, isExpandable ? RegistryValueKind.ExpandString : RegistryValueKind.String));
    }

    private TakenCommand Take(string name)
    {
        var catalog = Menus.ReaderOf(_registry).Read();
        var (taken, reason) = Commands.Take(catalog, catalog.Items.OfType<ShellVerb>().Single(verb => verb.Key.Name == name));
        return taken ?? throw new InvalidOperationException($"{reason}");
    }

    private void Save(TakenCommand taken)
    {
        var draft = new CommandDraft(taken.Settings);
        new ChangeWriter(_registry).Write(new CommandPlanner(_registry).Add(draft, taken.Places, Hive.CurrentUser, CommandPlanner.NewKeyName(draft), CommandMenus.Modern).Writes);
    }
}
