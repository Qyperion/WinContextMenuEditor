using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Browsing;

/// <summary>What counts as left behind by a removed app, and what only looks like it.</summary>
public class LeftoversTests
{
    private const string Classes = @"HKLM\Software\Classes";
    private const string ClassId = "{ABCDEF01-2222-3333-4444-555555555555}";
    private const string Archiver = @"C:\Archiver\ext.dll";
    private const string Program = @"C:\Program Files\Player\bin\player.exe";
    private const string Windows = "O:S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464G:SYD:AI";

    private readonly FakeSystem _system = new();

    [Fact]
    public void ItemsWhoseProgramIsGone_AreTogether_ByTheFolderItWasIn()
    {
        // Arrange
        _system.WithFile(@"C:\Tools\tool.exe");
        AddVerb("*", "Works", @"C:\Tools\tool.exe ""%1""");
        AddVerb("Directory", "Play", $"\"{Program}\" \"%1\"");
        AddVerb("*", "Enqueue", $"\"{Program}\" /add \"%1\"");
        AddExtension("*", "Lost");
        AddExtension("Directory", "Cover");
        _system.Registry.Add(@"HKLM\Software\Classes\CLSID\{ABCDEF01-0000-0000-0000-000000000001}\InprocServer32", ("", @"C:\Program Files\Player\bin\cover.dll"));
        _system.Registry.Add($@"{Classes}\Directory\shellex\ContextMenuHandlers\Cover", ("", "{ABCDEF01-0000-0000-0000-000000000001}"));

        // Act
        var groups = Read();

        // Assert
        groups.Select(group => $"{group.Name} ({group.Folder}): {string.Join(", ", group.Leftovers.Select(leftover => $"{leftover.Item.Name} {leftover.Reason.Detail}"))}").Should().Equal(
            $@"Player (C:\Program Files\Player\bin): Cover C:\Program Files\Player\bin\cover.dll, Enqueue {Program}, Play {Program}",
            $" (): Lost {ClassId}");
    }

    [Theory]
    [InlineData(MissingFile.Gone, true)]
    [InlineData(MissingFile.OutOfReach, false)] // on a drive that is not connected, or where this user may not look
    [InlineData(MissingFile.OfWindows, false)]
    public void ProgramThatIsNotFound_IsOnlyGone_WhenThatIsCertain(MissingFile why, bool isLeftover)
    {
        // Arrange
        _system.WithMissing(Program, why);
        AddVerb("*", "Play", $"\"{Program}\" \"%1\"");
        _system.Files.Add(@"SendTo\Player.lnk", FakeShortcuts.Text(Program));

        // Act
        var found = Read().SelectMany(group => group.Items);

        // Assert
        found.Select(item => item.Name).Should().Equal(isLeftover ? ["Play", "Player"] : []);
        var item = _system.ReadCatalog().Items.OfType<ShellVerb>().Single();
        item.Problems.Select(problem => problem.Kind).Should().Equal(why is MissingFile.OutOfReach ? ReadProblemKind.FileOutOfReach : ReadProblemKind.FileMissing);
        item.LacksItsProgram.Should().BeTrue("nothing starts now, whatever the reason");
        item.Owner.IsWindows.Should().Be(why is MissingFile.OfWindows);
    }

    [Theory]
    [InlineData(Windows, Program, false)]
    [InlineData("O:SYG:SYD:AI", Program, true)] // an app that came as an .msi
    [InlineData("O:BAG:SYD:AI", Program, true)]
    [InlineData("O:SYG:SYD:AI", "player.exe", false)] // a mere name tells nothing of whose it is
    [InlineData("O:BAG:SYD:AI", "player.exe", true)]
    [InlineData(Windows, null, false)]
    [InlineData("O:SYG:SYD:AI", null, false)]
    [InlineData("O:BAG:SYD:AI", null, true)]
    public void ItemOfWindowsItself_IsNoLeftover(string rights, string? program, bool isLeftover)
    {
        // Arrange
        const string verb = $@"{Classes}\*\shell\Tool";
        _system.Registry.WithRights(verb, rights).Add($@"{verb}\command", program is null ? ("DelegateExecute", ClassId) : ("", $"\"{program}\" \"%1\""));

        // Act
        var item = _system.ReadCatalog().Items.Single();

        // Assert
        (Leftovers.ReasonOf(item) is not null).Should().Be(isLeftover);
        item.Owner.IsWindows.Should().Be(!isLeftover);
        item.Problems.Should().ContainSingle("it says what is wrong all the same");
    }

    /// <summary>An uninstaller that deletes the merged key takes that of the user, which is there for a mark, and of the one of all users only what is in it.</summary>
    [Fact]
    public void CommandThatIsLeftWithItsTextAlone_IsALeftover_UnlessSomethingTellsWhoseItIs()
    {
        // Arrange
        _system.WithFile(Program).WithFile(@"C:\Office\texts.dll", new FileDetails("Office", "Maker", null)).WithText(@"@C:\Office\texts.dll,-1", "Edit");
        AddVerb("*", "Play", $"\"{Program}\" \"%1\"");
        _system.Registry.Add($@"{Classes}\*\shell\Play", ("", "Play")).Add(@"HKCU\Software\Classes");
        new ChangeWriter(_system.Registry).Write(_system.PlannerOf(_system.ReadCatalog()).ForSeveral(ChangeKind.TurnOff, _system.ReadCatalog().Items).Writes);

        // Act: as Windows was seen to do it
        _system.Registry.DeleteKey(new RegistryLocation(Hive.CurrentUser, @"Software\Classes\*\shell\Play"));
        _system.Registry.DeleteKey(new RegistryLocation(Hive.LocalMachine, @"Software\Classes\*\shell\Play\command"));
        _system.Registry.Add($@"{Classes}\*\shell\Edit", ("", @"@C:\Office\texts.dll,-1")).WithRights($@"{Classes}\*\shell\Windows", Windows);
        var groups = Read();

        // Assert
        var leftover = groups.Should().ContainSingle().Which.Leftovers.Should().ContainSingle().Subject;
        (leftover.Item.Name, leftover.Item.State, leftover.Reason.Kind, leftover.Item.CanBeDeleted).Should().Be(("Play", MenuItemState.Enabled, ReadProblemKind.NoAction, true));
        _system.PlannerOf(_system.ReadCatalog()).ForSeveral(ChangeKind.Delete, [leftover.Item]).Writes.Should().ContainSingle();
        _system.ReadCatalog().Items.Should().HaveCount(3, "the others start nothing either, but nothing says that their app is gone");
    }

    [Fact]
    public void ExtensionFor32BitPrograms_IsThatOfItsApp_AndNoLeftover()
    {
        // Arrange
        _system.WithFile(@"C:\Archiver\ext32.dll", new FileDetails("Archiver", null, null));
        AddExtension("*", "Archiver32");
        _system.Registry.Add($@"{Classes}\WOW6432Node\CLSID\{ClassId}", ("", "Archiver menu")).Add($@"{Classes}\WOW6432Node\CLSID\{ClassId}\InprocServer32", ("", @"C:\Archiver\ext32.dll"));

        // Act
        var item = _system.ReadCatalog().Items.Single();
        _system.WithoutFile(@"C:\Archiver\ext32.dll");
        var later = _system.ReadCatalog().Items.Single();

        // Assert
        (item.Name, item.Owner.Name).Should().Be(("Archiver menu", "Archiver"));
        item.Problems.Should().Equal(new ReadProblem(ReadProblemKind.ClassOnlyFor32Bit, ClassId));
        Leftovers.ReasonOf(item).Should().BeNull();
        Leftovers.ReasonOf(later)!.Detail.Should().Be(@"C:\Archiver\ext32.dll", "its library is gone as any other");
    }

    [Fact]
    public void ExtensionForAnotherProcessor_IsThatOfItsApp_AndNoLeftover()
    {
        // Arrange
        AddLibrary(LibraryFit.Foreign);
        AddExtension("*", "Archiver");

        // Act
        var item = _system.ReadCatalog().Items.Single();
        _system.WithoutFile(Archiver);
        var later = _system.ReadCatalog().Items.Single();

        // Assert
        (item.Name, item.Owner.Name, item.State, item.Icon).Should().Be(("Archiver menu", "Archiver", MenuItemState.Enabled, new ModuleIcon(Archiver, 0)));
        item.Problems.Should().Equal(new ReadProblem(ReadProblemKind.FileForOtherProcessor, Archiver));
        item.IsInNoMenu.Should().BeTrue();
        Leftovers.ReasonOf(item).Should().BeNull();
        LookQuestion.For(item).Should().BeNull("no menu waits for it");
        Leftovers.ReasonOf(later)!.Detail.Should().Be(Archiver, "once it is gone it is gone");
    }

    /// <summary>Windows for ARM64 shows what extensions for x64 add. Of those for 32-bit programs it was not seen, so nothing is said.</summary>
    [Theory]
    [InlineData(LibraryFit.EmulatedX64, true)]
    [InlineData(LibraryFit.EmulatedX86, false)]
    public void ExtensionThatIsEmulated_IsInTheMenu(LibraryFit fit, bool isAsked)
    {
        // Arrange
        AddLibrary(fit);
        AddExtension("*", "Archiver");

        // Act
        var item = _system.ReadCatalog().Items.Single();

        // Assert
        item.Problems.Should().BeEmpty();
        item.IsInNoMenu.Should().BeFalse();
        LookQuestion.For(item)?.IsEmulated.Should().BeTrue("only a program for x64 can load it");
        (LookQuestion.For(item) is not null).Should().Be(isAsked);
    }

    [Theory]
    [InlineData(LibraryFit.Foreign, 1)]
    [InlineData(LibraryFit.EmulatedX86, 0)]
    public void ExtensionRegisteredFor32BitProgramsAlone_IsOnlyKnownNotToShow_WhereNoneIsEmulated(LibraryFit fit, int problems)
    {
        // Arrange
        _system.WithFile(Archiver, new FileDetails("Archiver", null, null)).Fits[Archiver] = fit;
        AddExtension("*", "Archiver");
        _system.Registry.Add($@"{Classes}\WOW6432Node\CLSID\{ClassId}\InprocServer32", ("", Archiver));

        // Act
        var item = _system.ReadCatalog().Items.Single();

        // Assert
        item.Problems.Count(problem => problem.Kind is ReadProblemKind.ClassOnlyFor32Bit).Should().Be(problems);
        item.Problems.Should().HaveCount(problems);
    }

    /// <summary>What is emulated extends menus. The class of a command Explorer makes itself, and without one that works it runs the command line.</summary>
    [Fact]
    public void CommandWithAClassFor32BitProgramsAlone_IsToldOfOnWindowsForArm64Too()
    {
        // Arrange
        _system.WithFile(Archiver, new FileDetails("Archiver", null, null)).Fits[Archiver] = LibraryFit.EmulatedX86;
        _system.Registry.Add($@"{Classes}\WOW6432Node\CLSID\{ClassId}\InprocServer32", ("", Archiver));
        _system.Registry.Add($@"{Classes}\*\shell\Pack\command", ("DelegateExecute", ClassId));
        _system.Registry.Add($@"{Classes}\*\shell\Unpack\DropTarget", ("CLSID", ClassId)).Add($@"{Classes}\*\shell\Unpack\command", ("", @"C:\Gone\tool.exe"));

        // Act
        var items = _system.ReadCatalog().Items;

        // Assert
        items.Select(item => (((ClassicMenuItem)item).Key.Name, item.Problems.Single().Kind)).Should().BeEquivalentTo([("Pack", ReadProblemKind.ClassOnlyFor32Bit), ("Unpack", ReadProblemKind.FileMissing)]);
    }

    /// <summary>A library of .NET does not say that it is for 32-bit programs: where it is registered does.</summary>
    [Theory]
    [InlineData(LibraryFit.Foreign, 1)]
    [InlineData(LibraryFit.EmulatedX86, 0)]
    public void ExtensionOfNetFor32BitProgramsAlone_IsAsAnyOther(LibraryFit ofLoader, int problems)
    {
        // Arrange
        const string loader = @"C:\Windows\SysWOW64\mscoree.dll";
        _system.WithFile(Archiver, new FileDetails("Archiver", null, null)).WithFile(loader).Fits[loader] = ofLoader;
        AddExtension("*", "Archiver");
        _system.Registry.Add($@"{Classes}\WOW6432Node\CLSID\{ClassId}\InprocServer32", ("", "mscoree.dll"), ("CodeBase", "file:///C:/Archiver/ext.dll"));

        // Act
        var item = _system.ReadCatalog().Items.Single();

        // Assert
        item.Owner.Name.Should().Be("Archiver");
        item.Problems.Count(problem => problem.Kind is ReadProblemKind.ClassOnlyFor32Bit).Should().Be(problems);
    }

    /// <summary>Explorer makes the class of a command itself, unless a program can do that for it.</summary>
    [Theory]
    [InlineData(LibraryFit.Foreign, "", "", "", 1)]
    [InlineData(LibraryFit.EmulatedX64, "", "", "", 1)]
    [InlineData(LibraryFit.Fits, "", "", "", 0)]
    [InlineData(LibraryFit.Foreign, @"\LocalServer32", "", @"C:\Archiver\tool.exe", 0)]
    [InlineData(LibraryFit.EmulatedX64, "", "AppID", "{ABCDEF01-0000-0000-0000-000000000000}", 0)]
    public void ClassOfACommand_IsOfNoUseForAnotherProcessor_UnlessItRunsApart(LibraryFit fit, string key, string value, string data, int problems)
    {
        // Arrange
        AddLibrary(fit);
        _system.Registry.Add($@"{Classes}\*\shell\Unpack\command", ("DelegateExecute", ClassId)).Add($@"{Classes}\AppID\{{ABCDEF01-0000-0000-0000-000000000000}}", ("DllSurrogate", ""));
        if (data.Length > 0)
            _system.Registry.Add($@"{Classes}\CLSID\{ClassId}{key}", (value, data));

        // Act
        var item = _system.ReadCatalog().Items.Single();

        // Assert
        item.Problems.Count(problem => problem.Kind is ReadProblemKind.FileForOtherProcessor).Should().Be(problems);
        item.IsInNoMenu.Should().BeFalse("Windows shows a command whose class it cannot make");
    }

    /// <summary>.NET finds its own way to its libraries. Only one that is for x64 alone tells something, and its loader has the number of x64 on every Windows.</summary>
    [Theory]
    [InlineData(LibraryFit.Foreign, true, false)]
    [InlineData(LibraryFit.EmulatedX86, true, false)]
    [InlineData(LibraryFit.EmulatedX64, true, true)]
    [InlineData(LibraryFit.EmulatedX64, false, false)]
    public void ExtensionOfNet_IsEmulatedOnlyWhenItSaysSo(LibraryFit fit, bool hasCodeBase, bool isEmulated)
    {
        // Arrange
        const string loader = @"C:\Windows\System32\mscoree.dll";
        _system.WithFile(Archiver, new FileDetails("Archiver", null, null)).WithFile(loader).Fits[Archiver] = fit;
        _system.Fits[loader] = LibraryFit.EmulatedX64;
        AddExtension("*", "Archiver");
        _system.Registry.Add($@"{Classes}\CLSID\{ClassId}\InprocServer32", [("", loader), .. hasCodeBase ? [("CodeBase", "file:///C:/Archiver/ext.dll")] : Array.Empty<(string, string)>()]);

        // Act
        var item = _system.ReadCatalog().Items.Single();

        // Assert
        item.Problems.Should().BeEmpty();
        LookQuestion.For(item)!.IsEmulated.Should().Be(isEmulated);
    }

    [Theory]
    [InlineData(@"%CommonProgramFiles%\Designer\menu.dll", @"%CommonProgramFiles(x86)%\Designer\menu.dll")]
    [InlineData(@"%ProgramFiles%\Archiver\menu.dll", @"%ProgramFiles(x86)%\Archiver\menu.dll")]
    [InlineData(@"%SystemRoot%\System32\menu.dll", @"C:\Windows\SysWOW64\menu.dll")]
    [InlineData("menu.dll", @"C:\Windows\SysWOW64\menu.dll")]
    [InlineData(@"C:\Archiver\menu", @"C:\Archiver\menu.dll")]
    [InlineData(@"C:\Windows\System32\spool\menu.dll", @"C:\Windows\System32\spool\menu.dll")] // a folder for all programs
    public void LibraryFor32BitPrograms_IsLookedForWhereTheyFindIt(string stored, string there)
    {
        // Arrange
        AddExtension("*", "Archiver32");
        _system.Registry.Add($@"{Classes}\WOW6432Node\CLSID\{ClassId}\InprocServer32", ("", stored));

        // Act
        var gone = _system.ReadCatalog().Items.Single();
        _system.WithFile(there);
        var item = _system.ReadCatalog().Items.Single();

        // Assert
        gone.Problems.Single().Kind.Should().Be(ReadProblemKind.FileMissing);
        item.Problems.Single().Kind.Should().Be(ReadProblemKind.ClassOnlyFor32Bit);
        Leftovers.ReasonOf(item).Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData(@"\InprocServer32")]
    [InlineData(@"\LocalServer32")]
    public void ClassThatMayNotBeRead_IsNotGone(string part)
    {
        foreach (var node in new[] { "", @"WOW6432Node\" })
        {
            // Arrange
            var system = new FakeSystem();
            system.Registry.Add($@"{Classes}\*\shellex\ContextMenuHandlers\Tool", ("", ClassId)).Deny($@"{Classes}\{node}CLSID\{ClassId}{part}");

            // Act
            var item = system.ReadCatalog().Items.Single();

            // Assert
            item.Problems.Single().Kind.Should().Be(ReadProblemKind.KeyUnreadable, node);
            Leftovers.ReasonOf(item).Should().BeNull();
        }
    }

    [Theory]
    [InlineData("nothing", true)]
    [InlineData("a name", true)]
    [InlineData("a service", false)]
    [InlineData("another class", false)]
    [InlineData("a package of others", false)]
    [InlineData("no list of packages", false)]
    [InlineData("a package that cannot be read", false)]
    [InlineData("a package without its files", true)]
    public void ClassThatIsNotRegistered_IsOnlyGone_WhenNothingStandsInForIt(string there, bool isLeftover)
    {
        // Arrange
        AddExtension("*", "Tool");
        switch (there)
        {
            case "a name":
                _system.Registry.Add($@"{Classes}\CLSID\{ClassId}", ("", "Tool"));
                break;
            case "a service":
                _system.Registry.Add($@"{Classes}\CLSID\{ClassId}", ("AppID", "{ABCDEF01-0000-0000-0000-000000000001}"));
                break;
            case "another class":
                _system.Registry.Add($@"{Classes}\CLSID\{ClassId}\TreatAs");
                break;
            case "a package of others":
                _system.Registry.Add($@"{Classes}\PackagedCom\ClassIndex\{ClassId}");
                break;
            case "no list of packages":
                _system.HasNoPackageList = true;
                break;
            case "a package that cannot be read":
                _system.WithPackage(new InstalledPackage { FullName = "Broken_1", FamilyName = "Broken", DisplayName = "Broken" }, "<Package>");
                break;
            case "a package without its files":
                _system.WithPackage(new InstalledPackage { FullName = "Gone_1", FamilyName = "Gone", DisplayName = "Gone" }, manifest: null);
                break;
        }

        // Act
        var item = _system.ReadCatalog().Items.Single();

        // Assert
        (Leftovers.ReasonOf(item) is not null).Should().Be(isLeftover);
        item.Problems.Single().Kind.Should().Be(isLeftover ? ReadProblemKind.ClassNotRegistered : ReadProblemKind.ClassOutOfReach);
    }

    [Theory]
    [InlineData(@"\command", "DelegateExecute", true)]
    [InlineData("", "ExplorerCommandHandler", true)]
    [InlineData("", "CommandStateHandler", true)]
    [InlineData(@"\DropTarget", "CLSID", false)] // then Windows starts the program
    public void CommandWithoutItsClass_IsDead_UnlessWindowsRunsTheProgram(string key, string value, bool isLeftover)
    {
        // Arrange
        _system.WithFile(@"C:\Tools\tool.exe", new FileDetails("Tools", null, null));
        AddVerb("*", "Tool", @"C:\Tools\tool.exe ""%1""");
        _system.Registry.Add($@"{Classes}\*\shell\Tool{key}", (value, ClassId));

        // Act
        var item = _system.ReadCatalog().Items.Single();

        // Assert
        (Leftovers.ReasonOf(item) is not null).Should().Be(isLeftover);
        if (!isLeftover)
            item.Owner.Name.Should().Be("Tools");
    }

    [Fact]
    public void ItemOfAPackage_IsALeftover_OnceItsLibraryIsGone_ButGoesOnlyWithThePackage()
    {
        // Arrange
        const string second = "{ABCDEF01-0000-0000-0000-000000000002}";
        _system.WithPackage(new InstalledPackage { FullName = "Tool_1", FamilyName = "Tool", DisplayName = "Tool", ContentPath = @"C:\Tool" }, $"""
            <Package><FileExplorerContextMenus><ItemType Type="*"><Verb Id="A" Clsid="{ClassId}" /><Verb Id="B" Clsid="{second}" /></ItemType></FileExplorerContextMenus>
            <ComServer><SurrogateServer><Class Id="{ClassId}" Path="menu.dll" /></SurrogateServer></ComServer></Package>
            """);

        // Act
        var found = Read().Should().ContainSingle().Which;

        // Assert
        found.Name.Should().Be("Tool");
        var item = found.Items.Should().ContainSingle("a class the package does not bring is its own mistake").Subject;
        item.Should().BeOfType<PackagedCommand>().Which.ClassId.Should().Be(Guid.Parse(ClassId));
        item.CanBeDeleted.Should().BeFalse();
    }

    [Fact]
    public void ItemsOfSingleTypes_AreLookedAt_WhenAskedFor_AndTheOneThatOpensTheFilesStaysLocked()
    {
        // Arrange
        _system.WithFileType(".mp4", "Player.mp4");
        _system.Registry.Add($@"{Classes}\.mp4", ("", "Player.mp4"));
        foreach (var verb in new[] { "open", "Enqueue" })
            AddVerb("Player.mp4", verb, $"\"{Program}\" \"%1\"");

        // Act
        var catalog = _system.ReadCatalog(new CatalogScope(HasAllTypes: true));

        // Assert
        CatalogPage.OfLeftovers(catalog, hasTypes: false).Count.Should().Be(0);
        CatalogPage.OfLeftovers(catalog, hasTypes: true).Groups.Single().Items.Select(item => (item.Name, item.Lock)).Should().Equal(("Enqueue", null), ("open", ItemLock.OpensFiles));
    }

    [Fact]
    public void CommandOfTheUser_IsOneLeftover_ForAllOfItsPlaces_TurnedOffOrNot()
    {
        // Arrange
        foreach (var place in new[] { "*", "Directory" })
        {
            _system.Registry.Add($@"HKCU\Software\Classes\{place}\shell\{OwnCommand.KeyPrefix}Tool", ("MUIVerb", "My tool"), ("ProgrammaticAccessOnly", ""))
                .Add($@"HKCU\Software\Classes\{place}\shell\{OwnCommand.KeyPrefix}Tool\command", ("", $"\"{Program}\""));
        }

        // Act
        var item = Read().Single().Items.Single();

        // Assert
        item.Should().BeOfType<OwnCommand>().Which.State.Should().Be(MenuItemState.Disabled);
    }

    [Theory]
    [InlineData("Player.mp4", true)]
    [InlineData(null, true)]
    [InlineData("Other.mp4", false)]
    public void ItemOfNew_IsALeftover_UnlessAnotherProgramOpensItsFiles(string? openedBy, bool isLeftover)
    {
        // Arrange
        _system.WithFileType(".mp4", openedBy);
        _system.Registry.Add($@"{Classes}\.mp4", ("", "Player.mp4")).Add($@"{Classes}\.mp4\ShellNew", ("NullFile", "")).Add($@"{Classes}\Player.mp4", ("", "Film"))
            .Add($@"{Classes}\Player.mp4\shell\open\command", ("", $"\"{Program}\" \"%1\""));

        // Act
        var found = Read().SelectMany(group => group.Items).ToList();

        // Assert
        found.Select(item => item.Name).Should().Equal(isLeftover ? ["Film"] : []);
    }

    [Fact]
    public void ItemOfWindowsItself_IsNoLeftover_InOpenWithAndInNew()
    {
        // Arrange
        _system.Registry.WithRights($@"{Classes}\Applications\player.exe", Windows).Add($@"{Classes}\Applications\player.exe\shell\open\command", ("", $"\"{Program}\" \"%1\""));
        _system.Registry.Add($@"{Classes}\.mp4", ("", "Player.mp4")).WithRights($@"{Classes}\.mp4\ShellNew", Windows).Add($@"{Classes}\.mp4\ShellNew", ("NullFile", "")).Add($@"{Classes}\Player.mp4", ("", "Film"))
            .Add($@"{Classes}\Player.mp4\shell\open\command", ("", $"\"{Program}\" \"%1\""));

        // Act
        var items = _system.ReadCatalog().Items;

        // Assert
        items.Should().HaveCount(2).And.AllSatisfy(item =>
        {
            item.Owner.IsWindows.Should().BeTrue();
            item.LacksItsProgram.Should().BeTrue();
            Leftovers.ReasonOf(item).Should().BeNull();
        });
    }

    /// <summary>Windows takes what the user has first, and hides behind it what works for all the others.</summary>
    [Theory]
    [InlineData("command", "command", "HKCU")]
    [InlineData("command", "nothing", "HKCU HKLM")]
    [InlineData("nothing", "gone command", "HKCU HKLM")]
    [InlineData("command", "gone command", "HKCU HKLM")]
    [InlineData("class", "command", "HKCU")]
    [InlineData("class", "class", "HKCU")]
    [InlineData("class", "gone class", "HKCU HKLM")]
    [InlineData("", "command of a gone class of the user", "")]
    public void HalfOfAnItem_IsALeftover_ByWhatItsOwnKeyNames(string ofUser, string ofAll, string leftovers)
    {
        // Arrange
        const string good = "{ABCDEF01-0000-0000-0000-000000000001}";
        _system.WithFile(@"C:\Tools\tool.exe").WithFile(@"C:\Tools\tool.dll");
        _system.Registry.Add($@"HKLM\Software\Classes\CLSID\{good}\InprocServer32", ("", @"C:\Tools\tool.dll"));
        const string shared = @"Software\Classes\Directory\shell\Shared";
        if (ofUser.Length > 0)
            Add("HKCU", ofUser is "nothing" ? ofUser : $"gone {ofUser}");
        Add("HKLM", ofAll);

        // Act
        var found = Read().SelectMany(group => group.Items).Cast<ShellVerb>();

        // Assert
        string.Join(' ', found.Select(verb => verb.Key.Hive is Hive.CurrentUser ? "HKCU" : "HKLM").Order(StringComparer.Ordinal)).Should().Be(leftovers);
        _system.ReadCatalog().Items.Should().AllSatisfy(item => item.LacksItsProgram.Should().BeTrue("this user gets none of them to work"));

        void Add(string hive, string what)
        {
            _system.Registry.Add($@"{hive}\{shared}", ("", "Shared"));
            switch (what)
            {
                case "command":
                    _system.Registry.Add($@"{hive}\{shared}\command", ("", @"C:\Tools\tool.exe ""%1"""));
                    break;
                case "gone command":
                    _system.Registry.Add($@"{hive}\{shared}\command", ("", $"\"{Program}\" \"%1\""));
                    break;
                case "class":
                    _system.Registry.Add($@"{hive}\{shared}", ("ExplorerCommandHandler", good));
                    break;
                case "gone class":
                    _system.Registry.Add($@"{hive}\{shared}", ("ExplorerCommandHandler", ClassId));
                    break;
                case "command of a gone class of the user":
                    _system.Registry.Add($@"{hive}\{shared}\command", ("DelegateExecute", good)).Add($@"HKCU\Software\Classes\CLSID\{good}\InprocServer32", ("", @"C:\Program Files\Player\old.dll"));
                    break;
            }
        }
    }

    [Theory]
    [InlineData(ClassId, false)]
    [InlineData("{ABCDEF01-0000-0000-0000-000000000009}", true)]
    public void HalfOfAnExtension_IsALeftover_ByTheClassItNamesItself(string ofAll, bool isLeftover)
    {
        // Arrange
        _system.WithFile(@"C:\Tools\tool.dll").Registry.Add($@"{Classes}\CLSID\{ClassId}\InprocServer32", ("", @"C:\Tools\tool.dll"));
        _system.Registry.Add($@"{Classes}\*\shellex\ContextMenuHandlers\Menu", ("", ofAll)).Add(@"HKCU\Software\Classes\*\shellex\ContextMenuHandlers\Menu", ("", "{ABCDEF01-0000-0000-0000-000000000001}"));

        // Act
        var found = Read().SelectMany(group => group.Items).Cast<ShellExtension>();

        // Assert
        found.Select(item => item.Key.Hive).Should().BeEquivalentTo(isLeftover ? [Hive.CurrentUser, Hive.LocalMachine] : new[] { Hive.CurrentUser });
    }

    [Theory]
    [InlineData(@"C:\Tools\tool.exe", false)]
    [InlineData(@"C:\Program Files\Other\gone.exe", true)]
    public void ItemOfBothHivesThatIsOne_IsALeftover_WhenNeitherOfThemWorks(string ofAll, bool isLeftover)
    {
        // Arrange
        _system.WithFile(@"C:\Tools\tool.exe").WithFileType(".mp4", "Player.mp4");
        foreach (var (hive, program) in new[] { ("HKCU", Program), ("HKLM", ofAll) })
        {
            _system.Registry.Add($@"{hive}\Software\Classes\Applications\player.exe\shell\open\command", ("", $"\"{program}\" \"%1\""))
                .Add($@"{hive}\Software\Classes\.mp4", ("", "Player.mp4")).Add($@"{hive}\Software\Classes\.mp4\ShellNew", ("NullFile", ""))
                .Add($@"{hive}\Software\Classes\Player.mp4", ("", "Film")).Add($@"{hive}\Software\Classes\Player.mp4\shell\open\command", ("", $"\"{program}\" \"%1\""));
        }

        // Act
        var items = _system.ReadCatalog().Items;

        // Assert
        items.Should().HaveCount(2).And.AllSatisfy(item =>
        {
            item.LacksItsProgram.Should().BeTrue();
            (Leftovers.ReasonOf(item) is not null).Should().Be(isLeftover);
        });
    }

    [Fact]
    public void CommandOfTheUser_IsNoLeftover_WhileOneOfItsPlacesWorks()
    {
        // Arrange
        _system.WithFile(@"C:\Tools\tool.exe");
        foreach (var (place, program) in new[] { ("*", Program), ("Directory", @"C:\Tools\tool.exe") })
            _system.Registry.Add($@"HKCU\Software\Classes\{place}\shell\{OwnCommand.KeyPrefix}Tool", ("MUIVerb", "My tool")).Add($@"HKCU\Software\Classes\{place}\shell\{OwnCommand.KeyPrefix}Tool\command", ("", $"\"{program}\""));

        // Act
        var found = Read();

        // Assert
        found.Should().BeEmpty("the whole of it would go");
    }

    [Fact]
    public void ItemOfNew_IsALeftover_OnceTheProgramIsGoneThatMakesTheFile()
    {
        // Arrange
        _system.WithFile(@"C:\open.exe");
        _system.Registry.Add($@"{Classes}\.mp4", ("", "Film")).Add($@"{Classes}\.mp4\ShellNew", ("Command", $"\"{Program}\" /new \"%1\"")).Add($@"{Classes}\Film", ("", "Film"))
            .Add($@"{Classes}\Film\shell\open\command", ("", @"C:\open.exe %1"));

        // Act
        var item = Read().Single().Items.Single();

        // Assert
        item.Should().BeOfType<NewFileItem>().Which.Problems.Should().Equal(new ReadProblem(ReadProblemKind.FileMissing, Program));
    }

    private List<LeftoverGroup> Read() => [.. CatalogPage.OfLeftovers(_system.ReadCatalog(), hasTypes: false).Groups.Cast<LeftoverGroup>()];

    private void AddVerb(string place, string name, string command) => _system.Registry.Add($@"{Classes}\{place}\shell\{name}\command", ("", command));

    private void AddLibrary(LibraryFit fit)
    {
        _system.WithFile(Archiver, new FileDetails("Archiver", null, null)).Fits[Archiver] = fit;
        _system.Registry.Add($@"{Classes}\CLSID\{ClassId}", ("", "Archiver menu")).Add($@"{Classes}\CLSID\{ClassId}\InprocServer32", ("", Archiver));
    }

    private void AddExtension(string place, string name) => _system.Registry.Add($@"{Classes}\{place}\shellex\ContextMenuHandlers\{name}", ("", ClassId));
}
