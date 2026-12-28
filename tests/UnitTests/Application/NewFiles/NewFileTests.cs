using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.NewFiles;

public class NewFileTests
{
    private readonly FakeSystem _system = new();

    /// <summary>The submenu as it is shown: those above the line, a line, those below it; the ones that are turned off in parentheses.</summary>
    private string Menu => string.Join(" - ", CatalogPage.OfNewFiles(_system.ReadCatalog(), hidesTurnedOff: false).Groups.Select(part =>
        string.Join(", ", part.Items.Select(item => item.State is MenuItemState.Disabled ? $"({item.Name})" : item.Name))));

    [Fact]
    public void Items_AreReadWithTheirNamesAndContents_InTheOrderOfWindows()
    {
        // Arrange
        SpecialMenuActions.NewFiles(_system);

        // Act
        var items = _system.ReadCatalog().Items.Cast<NewFileItem>().ToList();

        // Assert
        Menu.Should().Be("Folder, Archive - (Off file), RAR archive, Text");
        items.Select(item => (item.Extension, item.Template)).Should().BeEquivalentTo(new[]
        {
            ("Folder", new NewFileTemplate(NewFileContent.Folder, "")), (".zip", new NewFileTemplate(NewFileContent.Bytes, "")), (".off", new NewFileTemplate(NewFileContent.Empty, "")),
            (".rar", new NewFileTemplate(NewFileContent.Copy, @"C:\rarnew.dat")), (".txt", new NewFileTemplate(NewFileContent.Empty, "")),
        });
        items.Should().AllSatisfy(item => item.NeedsAdministrator.Should().BeTrue());
        items.Where(item => item.Lock is not null).Select(item => item.Extension).Should().Equal("Folder");
        items.Single(item => item.Extension == ".zip").Keys.Should().HaveCount(2);
    }

    [Theory]
    [InlineData("a class without a name", ".aaa", "None", null)]
    [InlineData("a class that is not there", ".aaa", "Gone", null)]
    [InlineData("no class", ".aaa", null, null)]
    [InlineData("a text that is found", ".aaa", "None", "@a.dll,-1")]
    public void KeyWindowsMakesNoItemOf_IsNoItem(string what, string extension, string? itsClass, string? text)
    {
        // Arrange
        _system.WithText("@a.dll,-1", "From a &library");
        _system.Registry.Add(@"HKLM\Software\Classes\None").Add($@"HKLM\Software\Classes\{extension}\ShellNew", ("NullFile", ""));
        if (itsClass is not null)
            _system.Registry.Add($@"HKLM\Software\Classes\{extension}", ("", itsClass));
        if (text is not null)
            _system.Registry.Add($@"HKLM\Software\Classes\{extension}\ShellNew", ("MenuText", text));

        // Act
        var items = _system.ReadCatalog().Items;

        // Assert
        items.Select(item => item.Name).Should().Equal(text is null ? [] : ["From a library"], what);
    }

    [Fact]
    public void ItemWhoseTextIsNotThere_SaysThatWindowsDoesNotShowIt()
    {
        // Arrange
        _system.Registry.Add(@"HKLM\Software\Classes\.aaa", ("", "A")).Add(@"HKLM\Software\Classes\.aaa\ShellNew", ("NullFile", ""), ("MenuText", "@gone.dll,-1")).Add(@"HKLM\Software\Classes\A", ("", "A type"));

        // Act
        var item = _system.ReadCatalog().Items.Single();

        // Assert
        item.Name.Should().Be("A type");
        item.Problems.Should().Equal(new ReadProblem(ReadProblemKind.TextMissing, "@gone.dll,-1"));
    }

    [Fact]
    public void KeyThatMayNotBeRead_KeepsNoOtherItemFromBeingListed()
    {
        // Arrange
        SpecialMenuActions.NewFiles(_system);
        _system.Registry.Add(@"HKCU\Software\Classes\.txt\ShellNew", ("NullFile", "")).Deny(@"HKLM\Software\Classes\.txt\ShellNew").Deny(NewFileOrder.Key.ToString());

        // Act
        var catalog = _system.ReadCatalog();

        // Assert
        Menu.Should().Be("Folder, Archive - (Off file), RAR archive, Text");
        catalog.Gaps.Should().Equal(new ReadProblem(ReadProblemKind.KeyUnreadable, NewFileOrder.Key.ToString()));
        catalog.Items.Single(item => item.Name == "Text").Problems.Should().ContainSingle().Which.Kind.Should().Be(ReadProblemKind.KeyUnreadable);
        var turnOff = () => _system.PlannerOf(catalog).TurnOff([SpecialMenuActions.New(_system, ".txt")], "Text");
        turnOff.Should().Throw<UnauthorizedAccessException>("the half that is left would still be shown");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void KeyThatIsDeletedMeanwhile_KeepsNoOtherItemFromBeingListed(int reads)
    {
        // Arrange
        SpecialMenuActions.NewFiles(_system);
        _system.Registry.LoseAfter(reads, @"HKLM\Software\Classes\.txt\ShellNew");

        // Act
        var items = _system.ReadCatalog().Items;

        // Assert
        items.Select(item => item.Name).Should().Contain("RAR archive");
    }

    [Fact]
    public void KeyWithNothingInIt_KeepsNoItemOff()
    {
        // Arrange
        SpecialMenuActions.NewFiles(_system);
        _system.Registry.Add(@"HKLM\Software\Classes\.off\ShellNew");

        // Act
        Run(_system.PlannerOf(_system.ReadCatalog()).TurnOn([SpecialMenuActions.New(_system, ".off")], "Off file"));

        // Assert
        SpecialMenuActions.New(_system, ".off").State.Should().Be(MenuItemState.Enabled);
    }

    [Theory]
    [InlineData("new: turn off", "Folder, Archive - (Off file), RAR archive, (Text)")]
    [InlineData("new: turn off one of two keys", "Folder, (Archive) - (Off file), RAR archive, Text")]
    [InlineData("new: turn on", "Folder, Archive - Off file, RAR archive, Text")]
    [InlineData("new: turn on while the order is kept", "Folder, Archive - Text, RAR archive, Off file")]
    [InlineData("new: delete", "Folder, Archive - (Off file), RAR archive")]
    [InlineData("new: delete one of the user", "Folder, Archive - Text, RAR archive, (Off file)")]
    [InlineData("new: add to a known type", "Folder, Log, Archive - (Off file), RAR archive, Text")]
    [InlineData("new: add to an unknown type", "Folder, Archive, Мій файл - Text, RAR archive, (Off file)")]
    [InlineData("new: add to a type of a program", "Folder, Program file, Archive - (Off file), RAR archive, Text")]
    [InlineData("new: edit", "Folder, Renamed, Archive - (Off file), RAR archive")]
    [InlineData("new: put below the line", "Folder - (Off file), RAR archive, Text, Archive")]
    [InlineData("new: move", "Folder, Archive - Text, RAR archive, (Off file)")]
    [InlineData("new: move in a kept order", "Folder, Archive - RAR archive, Text, (Off file)")]
    [InlineData("new: let go of the order", "Folder, Archive - (Off file), RAR archive, Text")]
    public void Submenu_IsAsTheUserLeftIt(string action, string expected)
    {
        // Act
        Make(action);

        // Assert
        Menu.Should().Be(expected);
        _system.ReadCatalog().Items.Should().AllSatisfy(item => item.Problems.Should().BeEmpty("a kept order knows of every change made here"));
    }

    [Theory]
    [InlineData("new: edit", ".txt", NewFileContent.Text, "привіт")]
    [InlineData("new: edit a copy of all users", ".rar", NewFileContent.Text, "text")]
    [InlineData("new: empty a copy of all users", ".rar", NewFileContent.Empty, "")]
    [InlineData("new: add to a type of a program", ".prog", NewFileContent.Copy, @"C:\template.prog")]
    public void Content_IsTakenFromTheKeyOfTheUserFirst(string action, string extension, NewFileContent content, string detail)
    {
        // Act
        var plan = Make(action);

        // Assert
        SpecialMenuActions.New(_system, extension).Template.Should().Be(new NewFileTemplate(content, detail));
        plan.NeedsAdministrator.Should().BeFalse("what the user makes of it is their own");
    }

    [Fact]
    public void NameFromALibrary_IsReplacedByThatOfTheUser()
    {
        // Arrange
        _system.WithText("@a.dll,-1", "From a &library");
        _system.Registry.Add(@"HKCU\Software\Classes").Add(@"HKLM\Software\Classes\.aaa", ("", "A")).Add(@"HKLM\Software\Classes\A", ("", "A type"))
            .Add(@"HKLM\Software\Classes\.aaa\ShellNew", ("NullFile", ""), ("MenuText", "@a.dll,-1"));
        var item = SpecialMenuActions.New(_system, ".aaa");

        // Act
        var plan = _system.PlannerOf(_system.ReadCatalog()).NewFiles.Edit(item, NewFileSettings.Of(item) with { Name = "Мій тип" });
        Run(plan);

        // Assert
        item.Name.Should().Be("From a library");
        SpecialMenuActions.New(_system, ".aaa").Name.Should().Be("Мій тип", "a reference would come before the name of the type");
        plan.NeedsAdministrator.Should().BeFalse();
    }

    [Theory]
    [InlineData(@"C:\own.dll,-7", @"C:\type.ico", @"C:\own.dll", -7)]
    [InlineData(null, @"C:\type.ico,3", @"C:\type.ico", 3)]
    [InlineData(@"C:\gone.dll,1", @"C:\type.ico", @"C:\type.ico", 0)]
    [InlineData(null, null, @"C:\program.exe", 0)]
    public void Icon_IsThatOfTheItem_ThenOfItsType_ThenOfItsProgram(string? own, string? ofType, string file, int index)
    {
        // Arrange
        AddTypeWithIcons(own, ofType);

        // Act
        var item = SpecialMenuActions.New(_system, ".aaa");

        // Assert
        item.Icon.Should().Be(new ModuleIcon(file, index));
        item.StoredIcon.Should().Be(own ?? "");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(@"C:\own.dll,-7")]
    public void IconOfTheUser_ComesFirst_AndThatOfTheTypeIsBackWithoutIt(string? own)
    {
        // Arrange
        AddTypeWithIcons(own, @"C:\type.ico");
        _system.WithFile(@"C:\mine.ico");

        // Act
        var changed = Edit(@"C:\mine.ico,1");
        var cleared = Edit("");

        // Assert
        (changed.StoredIcon, changed.Icon).Should().Be((@"C:\mine.ico,1", new ModuleIcon(@"C:\mine.ico", 1)));
        (cleared.StoredIcon, cleared.Icon).Should().Be(("", new ModuleIcon(@"C:\type.ico", 0)));

        NewFileItem Edit(string icon)
        {
            var item = SpecialMenuActions.New(_system, ".aaa");
            var plan = _system.PlannerOf(_system.ReadCatalog()).NewFiles.Edit(item, NewFileSettings.Of(item) with { Icon = icon });
            plan.NeedsAdministrator.Should().BeFalse();
            Run(plan);
            return SpecialMenuActions.New(_system, ".aaa");
        }
    }

    [Fact]
    public void TextInPlaceOfAFileThatAllUsersCopy_KeepsTheIconTheNameAndThePlace()
    {
        // Arrange
        var icon = RegistryValue.OfText(@"%ProgramFiles%\own.dll,-7", RegistryValueType.ExpandableText);
        _system.WithText("@a.dll,-1", "From a library").WithFile(@"%ProgramFiles%\own.dll");
        _system.Registry.Add(@"HKCU\Software\Classes").Add(@"HKLM\Software\Classes\.aaa", ("", "A")).Add(@"HKLM\Software\Classes\A", ("", "A type"))
            .Add(@"HKLM\Software\Classes\.aaa\ShellNew", ("FileName", @"C:\template.dat"), ("IconPath", icon), ("MenuText", "@a.dll,-1")).Add(@"HKLM\Software\Classes\.aaa\ShellNew\Config", ("BeforeSeparator", ""));
        var before = SpecialMenuActions.New(_system, ".aaa");

        // Act
        var plan = _system.PlannerOf(_system.ReadCatalog()).NewFiles.Edit(before, NewFileSettings.Of(before) with { Template = new NewFileTemplate(NewFileContent.Text, "text") });
        Run(plan);

        // Assert
        var after = SpecialMenuActions.New(_system, ".aaa");
        after.Template.Should().Be(new NewFileTemplate(NewFileContent.Text, "text"));
        (after.Name, after.Icon, after.StoredIcon, after.IsAboveLine).Should().Be((before.Name, before.Icon, before.StoredIcon, before.IsAboveLine));
        (before.Name, before.Icon, before.IsAboveLine).Should().Be(("From a library", new ModuleIcon(@"%ProgramFiles%\own.dll", -7), true));
        after.Key.Should().Be(new RegistryLocation(Hive.CurrentUser, @"Software\Classes\.aaa\A\ShellNew"));
        _system.Registry.Read(after.Key)!.Values["IconPath"].Should().Be(icon, "as another type of text its variable would mean nothing");
        plan.NeedsAdministrator.Should().BeFalse();
    }

    [Fact]
    public void FileThatAllUsersCopy_InTheFirstOfTheKeys_LeavesNoWayForAText_ButForAnotherFile()
    {
        // Arrange
        _system.Registry.Add(@"HKCU\Software\Classes").Add(@"HKLM\Software\Classes\.aaa", ("", "A")).Add(@"HKLM\Software\Classes\A", ("", "A type"))
            .Add(@"HKLM\Software\Classes\.aaa\A\ShellNew", ("FileName", @"C:\template.dat"));
        var item = SpecialMenuActions.New(_system, ".aaa");
        var ownFile = new NewFileTemplate(NewFileContent.Copy, @"C:\own.dat");

        // Act
        var text = () => Plan(new NewFileTemplate(NewFileContent.Text, "text"));
        Run(Plan(ownFile));

        // Assert
        text.Should().Throw<SharedTemplateException>("the user is told what to do instead");
        SpecialMenuActions.New(_system, ".aaa").Template.Should().Be(ownFile);

        ChangePlan Plan(NewFileTemplate template) => _system.PlannerOf(_system.ReadCatalog()).NewFiles.Edit(item, NewFileSettings.Of(item) with { Template = template });
    }

    [Fact]
    public void OrderThatIsKept_ShowsWhatCameAfterIt_WithAReason()
    {
        // Arrange
        SpecialMenuActions.KeptOrder(_system);
        _system.Registry.Add(@"HKLM\Software\Classes\.log\ShellNew", ("NullFile", "")).Add(@"HKLM\Software\Classes\Log.1", ("", "Log"));

        // Act
        var catalog = _system.ReadCatalog();

        // Assert
        catalog.NewFiles.IsKept.Should().BeTrue();
        catalog.Items.Single(item => item.Problems.Count > 0).Should().BeOfType<NewFileItem>().Which.Problems.Should().Equal(new ReadProblem(ReadProblemKind.NotInKeptOrder, ".log"));

        Run(_system.PlannerOf(catalog).NewFiles.KeepOrder(isKept: false));
        _system.ReadCatalog().Items.Should().AllSatisfy(item => item.Problems.Should().BeEmpty());
    }

    [Fact]
    public void Items_ChangePlacesOnlyOnTheirSideOfTheLine()
    {
        // Arrange
        SpecialMenuActions.NewFiles(_system);
        var planner = _system.PlannerOf(_system.ReadCatalog()).NewFiles;

        // Act & Assert
        planner.CanMove(SpecialMenuActions.New(_system, ".rar"), 1).Should().BeTrue();
        planner.CanMove(SpecialMenuActions.New(_system, ".rar"), -1).Should().BeFalse("above it is the line");
        planner.CanMove(SpecialMenuActions.New(_system, ".txt"), 1).Should().BeFalse();
        planner.CanMove(SpecialMenuActions.New(_system, ".zip"), -1).Should().BeFalse("folders are always first");
        planner.CanMove(SpecialMenuActions.New(_system, "Folder"), 1).Should().BeFalse();
        planner.CanMove(SpecialMenuActions.New(_system, ".off"), 1).Should().BeFalse("it is in no order");
    }

    private void AddTypeWithIcons(string? own, string? ofType)
    {
        _system.WithFile(@"C:\own.dll").WithFile(@"C:\type.ico").WithFile(@"C:\program.exe");
        _system.Registry.Add(@"HKCU\Software\Classes").Add(@"HKLM\Software\Classes\.aaa", ("", "A")).Add(@"HKLM\Software\Classes\A", ("", "A type"))
            .Add(@"HKLM\Software\Classes\.aaa\ShellNew", [("NullFile", ""), .. own is null ? [] : new (string, object)[] { ("IconPath", own) }])
            .Add(@"HKLM\Software\Classes\A\shell\open\command", ("", @"C:\program.exe %1"));
        if (ofType is not null)
            _system.Registry.Add(@"HKLM\Software\Classes\A\DefaultIcon", ("", ofType));
    }

    private ChangePlan Make(string action)
    {
        var (prepare, plan) = SpecialMenuActions.All[action];
        prepare(_system);
        var made = plan(_system.PlannerOf(_system.ReadCatalog()), _system);
        Run(made);
        return made;
    }

    private void Run(ChangePlan plan) => new ChangeWriter(_system.Registry, _system.Files).Write(plan.Writes);
}
