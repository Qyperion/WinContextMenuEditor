using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Commands;

/// <summary>Commands of other apps that become commands of the user for the modern menu.</summary>
public class ClassicCommandsTests
{
    private const string Classes = @"HKLM\Software\Classes\";
    private const string Tool = @"C:\Program Files\Tool\tool.exe";
    private const string Quoted = $"\"{Tool}\"";

    private readonly FakeSystem _system = new FakeSystem().WithFile(Tool).WithFile(@"C:\Windows\System32\cmd.exe");

    public ClassicCommandsTests() => _system.Registry.Add(@"HKCU\Software\Classes").Add(@"HKLM\Software\Classes");

    private ClassicCommands Commands => new(_system.Registry, _system, _system, _system);

    [Fact]
    public void Command_KeepsWhatTheModernMenuKnows()
    {
        // Arrange
        _system.WithText("@tool.dll,-1", "Open with &Tool && friends").WithFile(@"C:\tool.ico");
        Add(@"*\shell\Tool", $"{Quoted} --open \"%1\"", ("MUIVerb", "@tool.dll,-1"), ("Icon", @"C:\tool.ico,2"), ("MultiSelectModel", "Player"), ("NoWorkingDirectory", ""));

        // Act
        var taken = Take("*");

        // Assert
        taken.Should().BeEquivalentTo(new TakenCommand(
            new CommandSettings
            {
                Name = "Open with &Tool && friends",
                Line = new CommandLine(Tool, "--open \"%V\""),
                Icon = @"C:\tool.ico,2",
                SelectionLimit = SelectionLimit.None,
                KeepsWorkingFolder = true,
                IsNeverDefault = true,
                Modern = new ModernSettings { TakenFrom = @"*\shell\Tool" },
            },
            Entries: null, [MenuPlace.AllFiles], []));
        MenuText.ToStore(taken.Settings.Name).Should().Be(taken.Settings.Name, "the letter with the line under it stays the same");
    }

    [Theory]
    [InlineData("*", "*")]
    [InlineData("AllFilesystemObjects", "*|Directory")]
    [InlineData("Directory", "Directory")]
    [InlineData("Folder", "Directory|Drive")]
    [InlineData(@"Directory\Background", @"Directory\Background")]
    [InlineData("DesktopBackground", "DesktopBackground")]
    [InlineData("Drive", "Drive")]
    [InlineData(@"SystemFileAssociations\Directory.Image", "Directory")]
    public void Place_IsOneOfTheModernMenu(string place, string expected)
    {
        // Arrange
        Add($@"{place}\shell\Tool", Quoted);

        // Act
        var taken = Take(place);

        // Assert
        taken.Places.Select(found => found.ClassKey).Should().Equal(expected.Split('|'));
        taken.Settings.Files.Should().Be(FileFilter.None);
        taken.Notes.Select(note => note.Kind).Should().Equal(place.EndsWith("Image", StringComparison.Ordinal) ? [TakenNoteKind.KindOfFolder] : []);
    }

    [Theory]
    [InlineData(@"CLSID\{20D04FE0-3AEA-1069-A2D8-08002B30309D}")]
    [InlineData(@"CLSID\{645FF040-5081-101B-9F08-00AA002F954E}")]
    [InlineData("LibraryFolder")]
    [InlineData(@"LibraryFolder\Background")]
    [InlineData("UserLibraryFolder")]
    [InlineData("Launcher.ImmersiveApplication")]
    [InlineData("Launcher.DesktopPackagedApplication")]
    public void PlaceTheModernMenuDoesNotHave_LeavesNothingToTake(string place)
    {
        // Arrange
        Add($@"{place}\shell\Tool", Quoted);

        // Act & Assert
        WhyNot(place).Should().Be(NotTaken.PlaceNotInModernMenu);
    }

    /// <summary>A command for all files, whatever extension it is limited to, is not in their menu.</summary>
    [Fact]
    public void CommandOfShortcuts_CannotBeTaken_AndAddsNoExtensionToAnother()
    {
        // Arrange
        foreach (var (extension, program) in new[] { (".url", "Web"), (".png", "Pictures") })
            _system.WithFileType(extension, program, "image").Registry.Add(Classes + extension);
        _system.Registry.Add($"{Classes}Web", ("IsShortcut", ""));
        Add(@"Web\shell\Tool", $"{Quoted} --web");
        Add(@"SystemFileAssociations\.url\shell\Tool", $"{Quoted} --url");
        Add(@"SystemFileAssociations\image\shell\Tool", $"{Quoted} --image");
        Add(@"Web\shell\Both", Quoted);
        Add(@"*\shell\Both", Quoted);

        // Act
        var ofBoth = Take("Web", "Both");

        // Assert
        WhyNot("Web").Should().Be(NotTaken.PlaceNotInModernMenu);
        foreach (var place in new[] { "Web", @"SystemFileAssociations\.url" })
            Commands.Take(_system.ReadCatalog(), Verb(place)).Should().Be((null, NotTaken.PlaceNotInModernMenu), "of {0}", place);
        Take(@"SystemFileAssociations\image").Settings.Files.Extensions.Should().Equal(".png");
        ofBoth.Places.Should().Equal([MenuPlace.AllFiles], "all other files have the same command");
        Take("*", "Both").Settings.Modern.TakenFrom.Split('\n').Should().Contain(@"Web\shell\Both", "it is not to be offered again");
    }

    [Fact]
    public void CommandWithAKeyForEachPlace_IsTakenAsOne()
    {
        // Arrange
        Add(@"Directory\shell\Tool", $"{Quoted} \"--cd=%1\"", ("", "Open &here"));
        Add(@"Directory\Background\shell\Tool", $"{Quoted} \"--cd=%v.\"", ("", "Open &here"));
        Add(@"LibraryFolder\Background\shell\Tool", $"{Quoted} \"--cd=%v.\"", ("", "Open &here"));
        Add(@"Drive\shell\Tool", $"{Quoted} \"--cd=%1\" --drive", ("", "Open &here"));
        Add(@"*\shell\Tool", $"{Quoted} \"--cd=%1\"", ("", "Open the file"));

        // Act
        var (ofFolder, ofLibrary) = (Take("Directory"), Take(@"LibraryFolder\Background"));

        // Assert
        ofFolder.Places.Should().Equal(MenuPlace.Directory, MenuPlace.DirectoryBackground);
        ofFolder.Settings.Line.Should().Be(new CommandLine(Tool, "\"--cd=%V\""));
        ofFolder.Settings.Modern.TakenFrom.Split('\n').Should().BeEquivalentTo(@"Directory\shell\Tool", @"Directory\Background\shell\Tool", @"LibraryFolder\Background\shell\Tool");
        ofLibrary.Places.Should().Equal(ofFolder.Places, "elsewhere the same command has a place the modern menu knows");
        Commands.All(_system.ReadCatalog()).Select(found => string.Join('|', found.Taken.Places.Select(place => place.ClassKey))).Should().Equal("*", @"Directory|Directory\Background", "Drive");
    }

    [Theory]
    [InlineData("ProgrammaticAccessOnly", null, "Directory")]
    [InlineData(null, "ProgrammaticAccessOnly", @"Directory|Directory\Background")]
    [InlineData("LegacyDisable", "LegacyDisable", @"Directory|Directory\Background")]
    public void PlaceWhereTheCommandIsOff_IsLeftOut_UnlessItIsOffHere(string? markInSpace, string? markHere, string expected)
    {
        // Arrange
        Add(@"Directory\shell\Tool", Quoted, markHere is null ? [] : [(markHere, "")]);
        Add(@"Directory\Background\shell\Tool", Quoted, markInSpace is null ? [] : [(markInSpace, "")]);

        // Act
        var taken = Take("Directory");

        // Assert
        taken.Places.Select(place => place.ClassKey).Should().Equal(expected.Split('|'));
    }

    [Theory]
    [InlineData("Directory", "Drive")]
    [InlineData("Drive", "Directory")]
    public void CommandThatIsOffInOneOfItsPlaces_IsListedOnce_AndIsTakenInAllOfThem(string on, string off)
    {
        // Arrange
        Add($@"{on}\shell\Tool", Quoted);
        Add($@"{off}\shell\Tool", Quoted, ("LegacyDisable", ""));

        // Act
        var listed = Commands.All(_system.ReadCatalog());
        Save(listed.Single().Taken);
        var catalog = _system.ReadCatalog();

        // Assert
        listed.Single().Taken.Places.Select(place => place.ClassKey).Should().Equal([on], "the user does not want it elsewhere");
        catalog.TakenFrom(Verb(off)).Should().NotBeNull().And.Be(catalog.TakenFrom(Verb(on)));
        Commands.All(catalog).Should().BeEmpty();
    }

    [Theory]
    [InlineData(".one", ".one", false)]
    [InlineData(@"SystemFileAssociations\.two", ".two", false)]
    [InlineData(@"SystemFileAssociations\.nobody", ".nobody", false)]
    [InlineData("Tool.Document", ".three, .two", true)]
    [InlineData(@"SystemFileAssociations\image", ".four, .three", true)]
    [InlineData("exefile", ".exe", false)]
    [InlineData("Unknown", "", null)]
    [InlineData(@"SystemFileAssociations\video", "", null)]
    public void TypeOfFiles_BecomesTheFilterOfExtensions(string place, string extensions, bool? isOfNow)
    {
        // Arrange
        foreach (var extension in new[] { ".one", ".two", ".three", ".four", ".exe" })
            _system.Registry.Add(Classes + extension);
        _system.WithFileType(".two", "Tool.Document").WithFileType(".three", "Tool.Document", "image").WithFileType(".four", "Other", "image").WithFileType(".exe", "exefile");
        Add($@"{place}\shell\Tool", $"{Quoted} \"%1\"");

        // Act
        var taken = Take(place);

        // Assert
        taken.Places.Should().Equal(MenuPlace.AllFiles);
        taken.Settings.Files.Should().Be(new FileFilter(FileFilterKind.Extensions, extensions));
        taken.Notes.Select(note => note.Kind).Should().Equal(isOfNow is null ? [TakenNoteKind.ExtensionsUntold] : isOfNow.Value ? [TakenNoteKind.ExtensionsOfNow] : []);
    }

    [Fact]
    public void CommandOfManyTypes_IsTakenForAllOfThem_AndForTheFolders()
    {
        // Arrange
        foreach (var name in new[] { "a", "b", "c", "d" })
        {
            _system.WithFileType($".{name}", $"Tool.{name}").Registry.Add($"{Classes}.{name}");
            Add($@"Tool.{name}\shell\play", $"{Quoted} \"{(name is "d" ? "--other " : "")}%1\"", ("", "Play"));
        }

        Add(@"Directory\shell\play", $"{Quoted} \"%1\"", ("", "Play"));

        // Act
        var (ofType, ofFolder) = (Take("Tool.b", "play"), Take("Directory", "play"));

        // Assert
        ofType.Settings.Files.Extensions.Should().BeEquivalentTo(".a", ".b", ".c");
        ofType.Places.Should().Equal(MenuPlace.AllFiles, MenuPlace.Directory);
        ofFolder.Should().BeEquivalentTo(ofType, options => options.Excluding(taken => taken.Settings));
        ofFolder.Settings.Files.Extensions.Should().BeEquivalentTo(ofType.Settings.Files.Extensions);
    }

    [Fact]
    public void CommandOfAllFiles_IsForAll_WhateverTypesHaveItToo()
    {
        // Arrange
        _system.WithFileType(".a", "Tool.a").Registry.Add($"{Classes}.a");
        Add(@"Tool.a\shell\Tool", Quoted);
        Add(@"*\shell\Tool", Quoted);

        // Act & Assert
        Take("Tool.a").Settings.Files.Should().Be(FileFilter.None);
    }

    [Theory]
    [InlineData("System.FileExtension:=\".jpg\" OR System.FileExtension:=\".PNG\"", ".jpg, .PNG")]
    [InlineData("System.FileExtension:=.jpg", ".jpg")]
    [InlineData("(System.ItemType:=\".jpg\") OR (System.FileName:\"*.png\")", ".jpg, .png")]
    [InlineData("System.FileName:~\"*.jpg\"", ".jpg")]
    [InlineData("System.FileExtension:=\".jpg\" or System.FileExtension:=\".png\"", null)]
    [InlineData("NOT System.FileExtension:=\".jpg\"", null)]
    [InlineData("System.FileExtension:=\".jpg\" OR System.Size:>0", null)]
    [InlineData("System.FileName:\"*.tar.gz\"", null)]
    [InlineData("System.FileExtension:=\"jpg\"", null)]
    public void Condition_BecomesAFilter_OrIsTold(string condition, string? extensions)
    {
        // Arrange
        Add(@"AllFilesystemObjects\shell\Tool", Quoted, ("AppliesTo", condition));

        // Act
        var taken = Take("AllFilesystemObjects");

        // Assert
        taken.Settings.Files.Should().Be(extensions is null ? FileFilter.None : new FileFilter(FileFilterKind.Extensions, extensions));
        taken.Places.Should().Equal(extensions is null ? [MenuPlace.AllFiles, MenuPlace.Directory] : [MenuPlace.AllFiles], "no folder has an extension");
        taken.Notes.Should().Equal(extensions is null ? [new TakenNote(TakenNoteKind.ConditionUntold, condition)] : []);
    }

    [Fact]
    public void ConditionOfAType_LeavesOnlyTheExtensionsBothAreFor()
    {
        // Arrange
        foreach (var extension in new[] { ".two", ".three" })
            _system.WithFileType(extension, "Tool.Document").Registry.Add(Classes + extension);
        Add(@"Tool.Document\shell\Tool", Quoted, ("AppliesTo", "System.FileExtension:=\".TWO\" OR System.FileExtension:=\".four\""));

        // Act & Assert
        Take("Tool.Document").Settings.Files.Extensions.Should().Equal(".two");
    }

    [Fact]
    public void ConditionOfFolders_IsTold_EvenWhenItIsAboutExtensions()
    {
        // Arrange
        const string condition = "System.FileExtension:=\".jpg\"";
        Add(@"Drive\shell\Tool", Quoted, ("AppliesTo", condition), ("Extended", ""), ("CommandStateHandler", "{…}"));

        // Act & Assert
        Take("Drive").Notes.Should().BeEquivalentTo([new TakenNote(TakenNoteKind.ConditionUntold, condition), new TakenNote(TakenNoteKind.NeedsShift), new TakenNote(TakenNoteKind.ConditionOfCode)]);
    }

    [Theory]
    [InlineData("*", "\"%1\" %*", "\"%V\"")]
    [InlineData("*", "\"%L\" %d \"%0\"", "\"%V\" %V \"%V\"")]
    [InlineData("*", "/x \"%W\\out\" \"%2\" %U", "/x \"%W\\out\" \"\"")]
    [InlineData("*", "%S %h 50% 7%% %q %20", "1 0 50 7%% q 0")]
    [InlineData("*", "%FileName% %SystemRoot%", "FileName %SystemRoot%")]
    [InlineData("Drive", "\"--cd=%V.\" \"%V\\.\" \"%1.bak\"", "\"--cd=%V\" \"%V\" \"%V.bak\"")]
    [InlineData(@"Directory\Background", "\"%W\" \"%1\"", "\"%V\" \"%V\"")]
    public void Arguments_AreThoseTheProgramGetsFromWindows(string place, string stored, string expected)
    {
        // Arrange
        Add($@"{place}\shell\Tool", $"{Quoted} {stored}");

        // Act & Assert
        Take(place).Settings.Line.Arguments.Should().Be(expected);
    }

    [Theory]
    [InlineData(Tool + " \"%1\"", Tool)]
    [InlineData("cmd.exe /c dir \"%1\"", @"C:\Windows\System32\cmd.exe")]
    [InlineData("\"cmd.exe\" /s /k pushd \"%1\"", @"C:\Windows\System32\cmd.exe")]
    public void Program_IsNamedWithItsFolder_ThoughTheAppDidNot(string stored, string program)
    {
        // Arrange
        Add(@"*\shell\Tool", stored);

        // Act
        var taken = Take("*");

        // Assert
        taken.Settings.Line.Program.Should().Be(program, "among the files that were clicked there may be one of the same name");
        taken.Settings.Icon.Should().Be(program, "the classic menu shows none, and a line without a picture looks lost");
    }

    [Theory]
    [InlineData("\"C:\\tool.ico\",3", @"C:\tool.ico,3")]
    [InlineData("shell32.dll,-4", @"C:\Windows\System32\shell32.dll,-4")]
    [InlineData("shell32.dll", @"C:\Windows\System32\shell32.dll")]
    [InlineData(@"C:\gone.ico", Tool)]
    public void Icon_IsOneTheModernMenuCanFind(string stored, string expected)
    {
        // Arrange
        _system.WithFile(@"C:\tool.ico").WithFile(@"C:\Windows\System32\shell32.dll");
        Add(@"*\shell\Tool", Quoted, ("Icon", stored));

        // Act & Assert
        Take("*").Settings.Icon.Should().Be(expected);
    }

    [Fact]
    public void CommandWindowsRunsAsAnAdministrator_ByItsName_AsksForTheRights()
    {
        // Arrange
        Add(@"*\shell\RunAs", Quoted);

        // Act & Assert
        Take("*", "RunAs").Settings.Line.AsAdministrator.Should().BeTrue();
    }

    [Fact]
    public void CommandThatAsksForTheRightsInOnePlaceOnly_IsAnotherOneThere()
    {
        // Arrange
        Add(@"Directory\shell\Tool", Quoted);
        Add(@"Drive\shell\Tool", new CommandLine(Tool, "", AsAdministrator: true).For(MenuPlace.Drive).Text!);

        // Act
        var (ofFolder, ofDrive) = (Take("Directory"), Take("Drive"));

        // Assert
        (ofFolder.Places.Single(), ofFolder.Settings.Line.AsAdministrator).Should().Be((MenuPlace.Directory, false));
        (ofDrive.Places.Single(), ofDrive.Settings.Line.AsAdministrator).Should().Be((MenuPlace.Drive, true));
    }

    [Theory]
    [InlineData("ExplorerCommandHandler", null, Quoted, NotTaken.RunByCode)]
    [InlineData(null, "DelegateExecute", Quoted, NotTaken.RunByCode)]
    [InlineData(@"\DropTarget", null, Quoted, NotTaken.RunByCode)]
    [InlineData(@"\ddeexec", null, Quoted, NotTaken.SentToApp)]
    [InlineData(null, null, "", NotTaken.NoProgram)]
    [InlineData(null, null, "\"%1\" %*", NotTaken.NoProgram)]
    [InlineData(null, null, "\"C:\\gone.exe\" \"%1\"", NotTaken.ProgramMissing)]
    [InlineData(null, null, Quoted + " /idlist,%I,%L", NotTaken.NeedsItem)]
    public void CommandWithoutAProgramToName_CannotBeTaken(string? value, string? ofCommand, string stored, NotTaken expected)
    {
        // Arrange
        Add(@"*\shell\Tool", stored, value is null or ['\\', ..] ? [] : [(value, "{…}")]);
        if (value is ['\\', ..])
            _system.Registry.Add($@"{Classes}*\shell\Tool{value}", ("", "[open(\"%1\")]"));
        if (ofCommand is not null)
            _system.Registry.Add($@"{Classes}*\shell\Tool\command", (ofCommand, "{…}"));

        // Act & Assert
        WhyNot("*").Should().Be(expected);
        Commands.Take(_system.ReadCatalog(), Verb("*")).Should().Be((null, expected));
        Commands.All(_system.ReadCatalog()).Should().BeEmpty();
    }

    [Fact]
    public void CommandForAPrinter_IsInNoMenu_AndIsNotOffered()
    {
        // Arrange
        Add(@"*\shell\PrintTo", $"{Quoted} /pt \"%1\" \"%2\"");

        // Act
        var catalog = _system.ReadCatalog();

        // Assert
        catalog.AllItems.Should().BeEmpty();
        Commands.All(catalog).Should().BeEmpty();
    }

    [Fact]
    public void CommandOfADoubleClick_CanBeTaken_ButIsNotListed()
    {
        // Arrange
        _system.WithFileType(".a", "Tool.a").Registry.Add($"{Classes}.a");
        Add(@"Tool.a\shell\open", Quoted);
        Add(@"Tool.a\shell\view", Quoted);

        // Act
        var listed = Commands.All(_system.ReadCatalog(new CatalogScope(HasAllTypes: true)));

        // Assert
        listed.Select(found => found.Command.Key.Name).Should().Equal(["view"], "Windows has the other one in the modern menu itself");
        Take("Tool.a", "open").Places.Should().Equal(MenuPlace.AllFiles);
    }

    [Theory]
    [InlineData(@"\\server\tool.exe", false)]
    [InlineData(@"\\server\tool.exe", true)]
    [InlineData(@"z:\tools\tool.exe", false)]
    [InlineData(@"z:\tools\tool.exe", true)]
    public void ProgramOnAnotherComputer_IsLookedForOnlyWhenItIsTaken(string program, bool isInSubmenu)
    {
        // Arrange
        _system.NetworkDrive = 'Z';
        _system.WithFile(program);
        if (isInSubmenu)
            _system.Registry.Add($@"{Classes}*\shell\Tool", ("SubCommands", ""));
        Add(isInSubmenu ? @"*\shell\Tool\shell\a" : @"*\shell\Tool", $"\"{program}\" \"%1\"", ("Icon", program));
        var verb = Verb("*");
        _system.Asked.Clear();

        // Act
        var reason = Commands.WhyNot(verb);

        // Assert
        reason.Should().BeNull("only a look can tell, and it was there when the menus were read");
        _system.Asked.Should().NotContain(asked => asked.Contains(program, StringComparison.OrdinalIgnoreCase), "a server that is gone would hold up the window");
        var taken = Take("*");
        (taken.Entries?.OfType<CommandDraft>().Single().Settings ?? taken.Settings).Line.Program.Should().Be(program);

        _system.WithoutFile(program);
        Commands.Take(_system.ReadCatalog(), verb).Taken.Should().BeNull();
        Commands.WhyNot(Verb("*")).Should().Be(isInSubmenu ? null : NotTaken.ProgramMissing, "of a submenu nobody has looked at the entries");
    }

    [Theory]
    [InlineData("in its own key")]
    [InlineData("elsewhere")]
    [InlineData("in the store of Windows")]
    public void Submenu_IsTakenWithTheEntriesThatNameAProgram(string where)
    {
        // Arrange
        const string own = @"*\shell\Tool";
        var folder = where switch
        {
            "elsewhere" => $@"{Classes}Tool.Menu\shell",
            "in the store of Windows" => $@"HKLM\{RegistryLocation.CommandStore}",
            _ => $@"{Classes}{own}\shell",
        };
        _system.Registry.Add(Classes + own, ("MUIVerb", "&Tools"), where is "elsewhere" ? ("ExtendedSubCommandsKey", "Tool.Menu") : ("SubCommands", where.StartsWith("in the", StringComparison.Ordinal) ? "|;a;|;|;b;c;d;|" : ""));
        _system.WithText("@tool.dll,-1", "First &one");
        _system.Registry.Add($@"{folder}\a", ("MUIVerb", "@tool.dll,-1")).Add($@"{folder}\a\command", ("", $"{Tool} \"%1\" %*"))
            .Add($@"{folder}\b", ("", "By code"), ("ExplorerCommandHandler", "{…}"))
            .Add($@"{folder}\c", ("", "Is off"), ("HideBasedOnVelocityId", 0x639bc8)).Add($@"{folder}\c\command", ("", Quoted))
            .Add($@"{folder}\d", ("", "More"), ("SubCommands", "")).Add($@"{folder}\d\shell\x", ("", "Deep")).Add($@"{folder}\d\shell\x\command", ("", "cmd.exe"));
        if (!where.StartsWith("in the", StringComparison.Ordinal))
            _system.Registry.Add($@"{folder}\0", ("CommandFlags", 8)).Add($@"{folder}\a1", ("CommandFlags", 8)).Add($@"{folder}\e", ("CommandFlags", 8));

        // Act
        var taken = Take("*");
        Save(taken);

        // Assert
        taken.Settings.Name.Should().Be("&Tools");
        taken.Notes.Should().Equal(new TakenNote(TakenNoteKind.EntriesLeftOut, "By code"));
        var made = _system.ReadCatalog().Items.OfType<ModernVerb>().Single();
        Describe(CommandKey.Of([made])[0]).Should().Be($"First one={Quoted} \"%V\", -, More(Deep=\"C:\\Windows\\System32\\cmd.exe\")");
    }

    [Fact]
    public void WhatIsNotTheSameOfTheEntries_IsTold_ForEveryPlace()
    {
        // Arrange
        const string condition = "System.FileExtension:=\".jpg\"";
        foreach (var (place, more) in new[] { ("*", "a"), ("Directory", "b") })
        {
            var menu = $@"{place}\shell\Tool";
            _system.Registry.Add(Classes + menu, ("SubCommands", ""))
                .Add($@"{Classes}{menu}\shell\more", ("MUIVerb", "&More"), ("SubCommands", ""), more is "a" ? ("AppliesTo", condition) : ("AppliesTo", " "))
                .Add($@"{Classes}{menu}\shell\own", ("MUIVerb", "By code"), ("SubCommands", ""), ("ExplorerCommandHandler", "{…}"))
                .Add($@"{Classes}{menu}\shell\some", ("MUIVerb", "Named by its entries"), ("SubCommands", ""))
                .Add($@"{Classes}{menu}\shell\some\shell\x", ("", $"By code {more}"), ("ExplorerCommandHandler", "{…}"))
                .Add($@"{Classes}{menu}\shell\zero", ("MUIVerb", "Empty"), ("SubCommands", ""));
            Add($@"{menu}\shell\more\shell\deep", Quoted, ("", "&Deep"), ("AppliesTo", "System.Size:>0"));
        }

        // Act
        var taken = Take("*");

        // Assert
        taken.Entries.Should().ContainSingle();
        taken.Places.Should().Equal(MenuPlace.AllFiles, MenuPlace.Directory);
        taken.Notes.Should().BeEquivalentTo(
        [
            new TakenNote(TakenNoteKind.EntriesWithCondition, $"Deep (System.Size:>0), More ({condition})"),
            new TakenNote(TakenNoteKind.EntriesLeftOut, "By code, By code a, Empty, By code b"),
        ]);
    }

    [Fact]
    public void EntryOfTheEmptySpace_GetsTheFolderThatIsOpen()
    {
        // Arrange
        _system.Registry.Add($@"{Classes}Directory\Background\shell\Tool", ("SubCommands", ""));
        Add(@"Directory\Background\shell\Tool\shell\a", $"{Quoted} \"%W\"");

        // Act & Assert
        Take(@"Directory\Background").Entries!.OfType<CommandDraft>().Single().Settings.Line.Arguments.Should().Be("\"%V\"", "%W would be the folder it is in");
    }

    [Fact]
    public void SubmenuOfAllUsers_KeepsItsEntries_WhenTheUserHasOnlyAMarkForIt()
    {
        // Arrange
        _system.Registry.Add($@"{Classes}*\shell\Tool", ("SubCommands", "")).Add(@"HKCU\Software\Classes\*\shell\Tool", ("LegacyDisable", ""));
        Add(@"*\shell\Tool\shell\a", Quoted, ("", "First"));

        // Act & Assert
        Take("*").Entries!.OfType<CommandDraft>().Select(entry => entry.Settings.Name).Should().Equal("First");
    }

    [Fact]
    public void SubmenuThatLeadsToItself_ComesToAnEnd()
    {
        // Arrange
        _system.Registry.Add($@"{Classes}*\shell\Tool", ("ExtendedSubCommandsKey", @"*\shell\Tool")).Add($@"{Classes}*\shell\Tool\shell\again", ("ExtendedSubCommandsKey", @"*\shell\Tool"));

        // Act & Assert
        WhyNot("*").Should().Be(NotTaken.NothingInside);
    }

    [Fact]
    public void SubmenuNobodyMayRead_CannotBeTaken()
    {
        // Arrange
        _system.Registry.Add($@"{Classes}*\shell\Tool", ("SubCommands", "")).Deny($@"{Classes}*\shell\Tool\shell");

        // Act & Assert
        WhyNot("*").Should().Be(NotTaken.NothingInside);
    }

    [Fact]
    public void SubmenuOfTwoPlaces_IsOne_AsLongAsItHasTheSameEntries()
    {
        // Arrange
        foreach (var place in new[] { "Directory", @"Directory\Background", "Drive" })
        {
            _system.Registry.Add($@"{Classes}{place}\shell\Tool", ("MUIVerb", "Tools"), ("SubCommands", ""));
            Add($@"{place}\shell\Tool\shell\a", $"{Quoted} {(place is "Directory" ? "%1" : "%V")}");
            if (place is "Drive")
                Add(@"Drive\shell\Tool\shell\b", Quoted);
        }

        // Act & Assert
        Take("Directory").Places.Should().Equal(MenuPlace.Directory, MenuPlace.DirectoryBackground);
    }

    [Fact]
    public void CommandThatWasTaken_IsFoundByEachOfItsPlaces_UntilItsCopyIsDeleted()
    {
        // Arrange
        Add(@"Directory\shell\Tool", Quoted);
        Add(@"Directory\Background\shell\Tool", Quoted);
        Add(@"*\shell\Other", Quoted);
        var before = _system.Registry.Snapshot;

        // Act
        Save(Take("Directory"));
        var catalog = _system.ReadCatalog();
        var (inFolder, inSpace, other) = (catalog.TakenFrom(Verb("Directory")), catalog.TakenFrom(Verb(@"Directory\Background")), catalog.TakenFrom(Verb("*", "Other")));

        // Assert
        inFolder.Should().NotBeNull().And.Be(inSpace);
        other.Should().BeNull();
        _system.Registry.Snapshot.Split('\n').Should().Contain(before.Split('\n'), "the originals stay as they are");
        catalog.Items.OfType<ShellVerb>().Should().HaveCount(3).And.OnlyContain(verb => !verb.IsOwn);
        Commands.All(catalog).Select(found => found.Command.Key.Name).Should().Equal("Other");

        new ChangeWriter(_system.Registry).Write(_system.PlannerOf(catalog).ForSeveral(ChangeKind.Delete, [inFolder!]).Writes);
        _system.ReadCatalog().TakenFrom(Verb("Directory")).Should().BeNull();
    }

    [Fact]
    public void CopyThatWasChanged_IsStillTheCopy()
    {
        // Arrange
        Add(@"Directory\shell\Tool", Quoted);
        Save(Take("Directory"));
        var keys = CommandKey.Of(_system.ReadCatalog().TakenFrom(Verb("Directory"))!.Parts);
        var settings = new CommandReader(_system.Registry, _system, _system).Read(keys)!.Settings;

        // Act
        new ChangeWriter(_system.Registry).Write(new CommandPlanner(_system.Registry).Edit(keys, settings, settings with { Name = "Mine" }, [MenuPlace.Directory, MenuPlace.ThisPC], CommandMenus.Both).Writes);

        // Assert
        var own = _system.ReadCatalog().TakenFrom(Verb("Directory"))!;
        (own.Name, own.Menu).Should().Be(("Mine", MenuKind.Both));
        _system.Registry.Snapshot.Split('\n').Where(line => line.Contains("TakenFrom", StringComparison.Ordinal)).Should().ContainSingle("Windows has no use for it in the classic menu");
    }

    [Fact]
    public void CopyWhoseProgramIsGone_IsMarkedLikeAnyOther()
    {
        // Arrange
        Add(@"Directory\shell\Tool", Quoted);
        Save(Take("Directory"));

        // Act
        _system.WithoutFile(Tool);
        var copy = _system.ReadCatalog().TakenFrom(Verb("Directory"))!;

        // Assert
        copy.Problems.Select(problem => problem.Kind).Should().Contain(ReadProblemKind.FileMissing);
    }

    private void Add(string key, string command, params (string Name, object Value)[] values) =>
        _system.Registry.Add(Classes + key, values).Add($@"{Classes}{key}\command", ("", command));

    private ShellVerb Verb(string place, string name = "Tool") =>
        _system.ReadCatalog(new CatalogScope(HasAllTypes: true)).AllItems.OfType<ShellVerb>().FirstOrDefault(verb => verb.Place.ClassKey == place && verb.Key.Name == name)
        // Nobody has such files, but the user may look at their menu all the same.
        ?? _system.ReadCatalog(new CatalogScope(new FileType(place.Split('\\')[^1]))).AllItems.OfType<ShellVerb>().First(verb => verb.Place.ClassKey == place && verb.Key.Name == name);

    private TakenCommand Take(string place, string name = "Tool") => Commands.Take(_system.ReadCatalog(), Verb(place, name)).Taken!;

    private NotTaken? WhyNot(string place) => Commands.WhyNot(Verb(place));

    private void Save(TakenCommand taken)
    {
        MenuDraft draft = taken.Entries is { } entries ? new SubmenuDraft(taken.Settings, entries) : new CommandDraft(taken.Settings);
        new ChangeWriter(_system.Registry).Write(new CommandPlanner(_system.Registry).Add(draft, taken.Places, Hive.CurrentUser, CommandPlanner.NewKeyName(draft), CommandMenus.Modern).Writes);
    }

    private string Describe(CommandKey submenu)
    {
        var reader = new CommandReader(_system.Registry, _system, _system);
        return string.Join(", ", reader.ReadSubmenu(submenu)!.Entries.Select(entry => entry.Kind switch
        {
            SubmenuEntryKind.Separator => "-",
            SubmenuEntryKind.Submenu => $"{entry.Name}({Describe(reader.KeysOf([submenu], entry)[0])})",
            _ => $"{entry.Name}={entry.Command}",
        }));
    }
}
