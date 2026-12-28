using AwesomeAssertions;

using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.AppMenus;

public class AppMenuTests
{
    private const string Library = @"C:\Program Files\App\menu.dll";
    private const string SevenZipOptions = @"HKCU\Software\7-Zip\Options";
    private const string WinRarItems = @"HKCU\Software\WinRAR\Setup\MenuItems";
    private const string BandizipKey = @"HKCU\Software\Bandizip";

    private readonly FakeSystem _system = new();
    private readonly FakeChangeLog _log = new();

    public AppMenuTests() => Registry.Add(@"HKCU\Software");

    private FakeRegistry Registry => _system.Registry;

    private AppMenuSettings Settings => new(Registry, _system);

    private ChangeRunner Runner => new(Registry, _system.Files, new ChangeWriter(Registry, _system.Files), new ChangeWriter(Registry), _log, TimeProvider.System);

    /// <summary>Every switch there is, by the app and the name it has there.</summary>
    public static TheoryData<string, string> Switches
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var menu in KnownAppMenus.All)
            {
                foreach (var option in menu.Switches)
                    data.Add(menu.App, option.Name);
            }

            return data;
        }
    }

    /// <summary>The number 7-Zip has before anything is changed, null when it has none, and an order to undo three changes in.</summary>
    public static TheoryData<uint?, int[]> UndoOrders
    {
        get
        {
            var data = new TheoryData<uint?, int[]>();
            foreach (var number in new uint?[] { null, uint.MaxValue, 0x4000_3777 })
            {
                foreach (var order in new int[][] { [0, 1, 2], [0, 2, 1], [1, 0, 2], [1, 2, 0], [2, 0, 1], [2, 1, 0] })
                    data.Add(number, order);
            }

            return data;
        }
    }

    public static TheoryData<string> Apps => [.. KnownAppMenus.All.Select(menu => menu.App)];

    [Theory]
    [MemberData(nameof(Switches))]
    public void Switch_GoesOffAndOn_AndLeavesTheOthersAsTheyAre(string app, string name)
    {
        // Arrange
        var (menu, option) = Find(app, name);
        FillIn(menu);
        var others = StatesWithout(menu, option);

        // Act
        Runner.Make(Settings.Switch(menu, option, isOn: false));
        var off = (Settings.IsOn(option), StatesWithout(menu, option));
        Runner.Make(Settings.Switch(menu, option, isOn: true));

        // Assert
        off.Should().BeEquivalentTo((false, others));
        Settings.IsOn(option).Should().BeTrue();
        StatesWithout(menu, option).Should().Equal(others);
    }

    [Theory]
    [MemberData(nameof(Switches))]
    public void Switch_IsUndoneToTheByte_AlsoWhenTheAppHadNoSettings(string app, string name)
    {
        // Arrange
        var (menu, option) = Find(app, name);
        if (option.Missing is null)
            FillIn(menu);
        var before = Registry.Snapshot;

        // Act
        var change = Runner.Make(Settings.Switch(menu, option, Settings.IsOn(option) is false));

        // Assert
        Registry.Snapshot.Should().NotBe(before);
        Runner.Run(Runner.Plan(change)).State.Should().Be(ChangeState.Undone);
        Registry.Snapshot.Should().Be(before);
    }

    [Theory]
    [MemberData(nameof(Switches))]
    public void Switch_IsForTheUserOnly_NoNews_AndMayBeInACopy(string app, string name)
    {
        // Arrange
        var (menu, option) = Find(app, name);
        FillIn(menu);

        // Act
        var plan = Settings.Switch(menu, option, isOn: false);

        // Assert
        plan.Writes.Should().ContainSingle();
        plan.NeedsAdministrator.Should().BeFalse();
        plan.Writes.SelectMany(NewsIds.Of).Should().BeEmpty("what the user does in the app is no news");
        CopyKeys.Allow(Registry, plan.Writes).Should().BeTrue("a copy has all that the app can change in the menus");
        KnownAppMenus.ClassesChangedBy(plan.Writes).Should().Equal(menu.Classes);
        KnownAppMenus.ClassesChangedBy([new KeyWrite(option.Location.Parent!, null, RegistryTree.Empty)]).Should().Contain(menu.Classes, "the settings may come and go with a key above them");
        MenuKeys.Allow(Registry, [.. plan.Writes.Cast<RegistryWrite>().Select(write => (write with { Key = write.Key.In(Hive.LocalMachine) }))])
            .Should().BeFalse("the elevated helper has nothing to do with it");
    }

    [Theory]
    [MemberData(nameof(Switches))]
    public void ValueOfAnotherType_IsNotOfferedAndLeftAlone(string app, string name)
    {
        // Arrange
        var (menu, option) = Find(app, name);
        FillIn(menu);
        Registry.Add($@"HKCU\{option.Key}", (option.Value, "1"));

        // Act
        var plan = Settings.Switch(menu, option, isOn: false);

        // Assert
        plan.Writes.Should().BeEmpty();
        var state = Settings.Read(Extension(menu));
        (option == menu.Submenu ? state?.IsInSubmenu : state?.Entries.FirstOrDefault(entry => entry.Entry == option)?.IsOn).Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(Apps))]
    public void SwitchesOfAnApp_DoNotGetInEachOthersWay(string app)
    {
        // Arrange
        var menu = KnownAppMenus.All.Single(menu => menu.App == app);

        // Assert
        menu.Switches.Select(option => option.Name).Should().OnlyHaveUniqueItems();
        menu.Switches.Should().AllSatisfy(option => (option.On & ~option.Bits, option.On != 0).Should().Be((0u, true)));
        foreach (var sameValue in menu.Switches.GroupBy(option => (option.Location, option.Value)))
        {
            sameValue.Aggregate(0u, (all, option) => all + option.Bits).Should().Be(sameValue.Aggregate(0u, (all, option) => all | option.Bits), "no bit says two things");
            sameValue.Select(option => option.Missing).Distinct().Should().ContainSingle();
        }
    }

    /// <summary>All entries of 7-Zip are parts of one number.</summary>
    [Theory]
    [MemberData(nameof(UndoOrders))]
    public void EntriesOf7Zip_AreUndoneAndMadeAgain_InAnyOrder_WithoutTheOthers(uint? number, int[] order)
    {
        // Arrange
        if (number is { } saved)
            Registry.Add(SevenZipOptions, ("ContextMenu", unchecked((int)saved)));
        var menu = KnownAppMenus.All.Single(menu => menu.App == "7-Zip");
        var options = new[] { "Test archive", "Extract Here", "Compress and email..." }.Select(name => Find("7-Zip", name).Option).ToArray();
        var before = StatesOf(menu);
        var changes = Array.ConvertAll(options, option => Runner.Make(Settings.Switch(menu, option, isOn: false)));

        // Act, Assert
        foreach (var isOn in new[] { true, false, true })
        {
            var expected = StatesOf(menu);
            foreach (var index in order)
            {
                var replay = Runner.Plan(changes[index]);
                changes[index] = Runner.Run(replay);

                expected[options[index]] = isOn;
                StatesOf(menu).Should().Equal(expected);
                replay.Conflicts.Should().BeEmpty("nothing but this app wrote there");
                changes[index].State.Should().Be(isOn ? ChangeState.Undone : ChangeState.Done);
            }
        }

        StatesOf(menu).Should().Equal(before);
        if (number is { } original)
            Number(SevenZipOptions, "ContextMenu").Should().Be(original);
    }

    [Fact]
    public void Undo_KeepsWhat7ZipItselfHasChangedSince()
    {
        // Arrange
        var (menu, option) = Find("7-Zip", "Test archive");
        var change = Runner.Make(Settings.Switch(menu, option, isOn: false));
        Registry.Add(SevenZipOptions, ("ContextMenu", unchecked((int)0xFFFF_FFE0)));

        // Act
        var replay = Runner.Plan(change);
        Runner.Run(replay);

        // Assert
        replay.Conflicts.Should().BeEmpty();
        Number(SevenZipOptions, "ContextMenu").Should().Be(0xFFFF_FFF0);
    }

    [Fact]
    public void Undo_OfAnEntryThat7ZipItselfHasChangedSince_NamesTheKey()
    {
        // Arrange
        var (menu, option) = Find("7-Zip", "CRC SHA >");
        var change = Runner.Make(Settings.Switch(menu, option, isOn: false));
        Registry.Add(SevenZipOptions, ("ContextMenu", unchecked((int)0xBFFF_FFFE)));

        // Act
        var replay = Runner.Plan(change);
        Runner.Run(replay);

        // Assert
        replay.Conflicts.Should().Equal(SevenZipOptions);
        Number(SevenZipOptions, "ContextMenu").Should().Be(0xFFFF_FFFE);
    }

    [Fact]
    public void Undo_OfASettingThatIsGoneWithItsKey_HasNothingToWrite()
    {
        // Arrange
        Registry.Add(WinRarItems, ("Extr", 1));
        var (menu, option) = Find("WinRAR", "Extract to <folder\\>");
        var change = Runner.Make(Settings.Switch(menu, option, isOn: false));
        Registry.DeleteKey(option.Location);

        // Act
        var replay = Runner.Plan(change);

        // Assert
        replay.Writes.Should().BeEmpty("without the key it is on");
        replay.Conflicts.Should().BeEmpty();
    }

    [Fact]
    public void Classes_AreOfOneAppEach() => KnownAppMenus.All.SelectMany(menu => menu.Classes).Should().OnlyHaveUniqueItems();

    [Fact]
    public void SevenZip_WithoutSettings_ShowsEverythingInASubmenu()
    {
        // Act
        var state = Settings.Read(Extension("7-Zip"))!;

        // Assert
        state.IsInSubmenu.Should().BeTrue();
        state.Entries.Should().HaveCount(13).And.AllSatisfy(entry => entry.IsOn.Should().BeTrue());
    }

    /// <summary>The bits as 7-Zip has them in its source.</summary>
    [Theory]
    [InlineData("Extract files...", 0xFFFFFFFE)]
    [InlineData("Extract Here", 0xFFFFFFFD)]
    [InlineData("Extract to <Folder>", 0xFFFFFFFB)]
    [InlineData("Test archive", 0xFFFFFFEF)]
    [InlineData("Open archive", 0xFFFFFFDF)]
    [InlineData("Open archive >", 0xFFFFFFBF)]
    [InlineData("Add to archive...", 0xFFFFFEFF)]
    [InlineData("Add to <Archive>.7z", 0xFFFFFDFF)]
    [InlineData("Compress and email...", 0xFFFFFBFF)]
    [InlineData("Compress to <Archive>.7z and email", 0xFFFFF7FF)]
    [InlineData("Add to <Archive>.zip", 0xFFFFEFFF)]
    [InlineData("Compress to <Archive>.zip and email", 0xFFFFDFFF)]
    [InlineData("CRC SHA >", 0x3FFFFFFF)]
    public void EntryOf7Zip_IsItsBit_AndUnknownBitsStay(string name, uint left)
    {
        // Arrange
        var (menu, option) = Find("7-Zip", name);

        // Act
        Runner.Make(Settings.Switch(menu, option, isOn: false));

        // Assert
        Number(SevenZipOptions, "ContextMenu").Should().Be(left);
    }

    /// <summary>The names as they are in the source of 7-Zip, in the library of WinRAR and in the settings of Bandizip.</summary>
    [Theory]
    [InlineData("7-Zip", "Cascaded context menu", SevenZipOptions, "CascadedMenu")]
    [InlineData("WinRAR", "Cascaded context menus", @"HKCU\Software\WinRAR\Setup", "CascadedMenu")]
    [InlineData("WinRAR", "Open with WinRAR (for usual archives)", WinRarItems, "OpenArc")]
    [InlineData("WinRAR", "Open with WinRAR (for SFX archives)", WinRarItems, "OpenSFX")]
    [InlineData("WinRAR", "Add to archive...", WinRarItems, "AddTo")]
    [InlineData("WinRAR", "Add to <archive name>", WinRarItems, "AddArc")]
    [InlineData("WinRAR", "Compress and email...", WinRarItems, "EmailOpt")]
    [InlineData("WinRAR", "Compress to <archive name> and email", WinRarItems, "EmailArc")]
    [InlineData("WinRAR", "Extract files...", WinRarItems, "ExtrTo")]
    [InlineData("WinRAR", "Extract Here", WinRarItems, "ExtrHere")]
    [InlineData("WinRAR", "Extract to <folder\\>", WinRarItems, "Extr")]
    [InlineData("WinRAR", "Extract each archive to separate folder", WinRarItems, "ExtrSep")]
    [InlineData("WinRAR", "Test archive", WinRarItems, "Test")]
    [InlineData("WinRAR", "Convert archive...", WinRarItems, "Convert")]
    [InlineData("WinRAR", "Drag and drop: display archiving items", WinRarItems, "DragAdd")]
    [InlineData("WinRAR", "Drag and drop: display extraction items", WinRarItems, "DragExtr")]
    [InlineData("Bandizip", "Cascaded context menu", BandizipKey, "shell_ShowSubmenu")]
    [InlineData("Bandizip", "Extract Here", BandizipKey, "shell_ExtractHere")]
    [InlineData("Bandizip", "Extract Here (Smart)", BandizipKey, "shell_ExtractAuto")]
    [InlineData("Bandizip", "Extract to \"Archive-Name\" folder", BandizipKey, "shell_ExtractSub")]
    [InlineData("Bandizip", "Extract Here and Delete", BandizipKey, "shell_ExtractHere_Del")]
    [InlineData("Bandizip", "Extract Here (Smart) and Delete", BandizipKey, "shell_ExtractAuto_Del")]
    [InlineData("Bandizip", "Extract to \"Archive-Name\" folder and Delete", BandizipKey, "shell_ExtractSub_Del")]
    [InlineData("Bandizip", "Extract to another folder...", BandizipKey, "shell_ExtractDlg")]
    [InlineData("Bandizip", "Extract as Administrator", BandizipKey, "shell_ExtractAsAdmin")]
    [InlineData("Bandizip", "Test Archive", BandizipKey, "shell_TestArchive")]
    [InlineData("Bandizip", "Open with Bandizip", BandizipKey, "shell_OpenArchive")]
    [InlineData("Bandizip", "Preview Archive", BandizipKey, "shell_Preview")]
    [InlineData("Bandizip", "Compress to \"FileName.zip\"", BandizipKey, "shell_ArchivingAsFileName")]
    [InlineData("Bandizip", "Compress to \"FileName.zip\" and delete", BandizipKey, "shell_ArchivingAndDel")]
    [InlineData("Bandizip", "Compress to \"FileName.zip\" and email", BandizipKey, "shell_ArchivingAndEmail")]
    [InlineData("Bandizip", "Add to \"FileName.zip\"", BandizipKey, "shell_AddtoZip")]
    [InlineData("Bandizip", "Compress to \"FileName.zipx\"", BandizipKey, "shell_ArchivingZipx")]
    [InlineData("Bandizip", "Compress to \"FileName.exe\"", BandizipKey, "shell_ArchivingExe")]
    [InlineData("Bandizip", "Compress to \"FileName.tar\"", BandizipKey, "shell_ArchivingTar")]
    [InlineData("Bandizip", "Compress to \"FileName.tgz\"", BandizipKey, "shell_ArchivingTgz")]
    [InlineData("Bandizip", "Compress to \"FileName.lzh\"", BandizipKey, "shell_ArchivingLzh")]
    [InlineData("Bandizip", "Compress to \"FileName.iso\"", BandizipKey, "shell_ArchivingIso")]
    [InlineData("Bandizip", "Compress to \"FileName.7z\"", BandizipKey, "shell_Archiving7z")]
    [InlineData("Bandizip", "Compress to \"FileName.gz\"", BandizipKey, "shell_ArchivingGZ")]
    [InlineData("Bandizip", "Compress to \"FileName.xz\"", BandizipKey, "shell_ArchivingXZ")]
    [InlineData("Bandizip", "Compress to \"FileName.zpaq\"", BandizipKey, "shell_ArchivingZPAQ")]
    [InlineData("Bandizip", "Compress to each \"File/FolderName.zip\"", BandizipKey, "shell_ArchivingEach")]
    [InlineData("Bandizip", "Compress to each \"File/FolderName.7z\"", BandizipKey, "shell_ArchivingEach7z")]
    [InlineData("Bandizip", "Create an archive (Bandizip)", BandizipKey, "shell_ArchivingPopup")]
    [InlineData("Bandizip", "Compress as Administrator", BandizipKey, "shell_ArchivingAsAdmin")]
    [InlineData("Bandizip", "Compress to a custom filename", BandizipKey, "shell_ArchivingDate")]
    [InlineData("Bandizip", "Checksum information (CRC, SHA...)", BandizipKey, "shell_ChecksumInfo")]
    [InlineData("Bandizip", "New Folder", BandizipKey, "shell_CreateNewFolder")]
    [InlineData("Bandizip", "Launch Command Window", BandizipKey, "shell_OpenCmd")]
    public void Switch_WritesTheValueTheAppReads(string app, string name, string key, string value)
    {
        // Arrange
        var (menu, option) = Find(app, name);
        FillIn(menu);

        // Act
        Runner.Make(Settings.Switch(menu, option, isOn: false));

        // Assert
        Number(key, value).Should().Be(0);
    }

    [Fact]
    public void ChecksumsOf7Zip_AreOn_WhereverTheyAre()
    {
        // Arrange
        var (_, option) = Find("7-Zip", "CRC SHA >");
        Registry.Add(SevenZipOptions, ("ContextMenu", unchecked((int)0x8000_0000)));

        // Assert
        Settings.IsOn(option).Should().BeTrue("they are beside the submenu then");
    }

    [Fact]
    public void WinRar_WithoutSettings_ShowsWhatItsExtensionWasSeenToShow()
    {
        // Act
        var state = Settings.Read(Extension("WinRAR"))!;

        // Assert
        state.IsInSubmenu.Should().BeFalse();
        state.Entries.Where(entry => !entry.IsOn).Select(entry => entry.Entry.Name).Should().Equal("Test archive", "Convert archive...");
    }

    [Theory]
    [InlineData("WinRAR", false, true)]
    [InlineData("WinRAR", true, false)]
    [InlineData("Bandizip", false, false)]
    public void EntriesOfAModernItem_AreSaidToMakeNoDifference_WhenItIsASingleCommand(string app, bool isInSubmenu, bool isSingle)
    {
        // Arrange
        var menu = KnownAppMenus.All.Single(menu => menu.App == app);
        FillIn(menu);
        Runner.Make(Settings.Switch(menu, menu.Submenu!, isInSubmenu));

        // Act
        var (modern, classic) = (Settings.Read(TestItems.Packaged("Tool") with { ClassId = menu.Classes[0] })!, Settings.Read(Extension(menu))!);

        // Assert
        (modern.HasSingleCommand, modern.HasCount).Should().Be((isSingle, !isSingle));
        (classic.HasSingleCommand, classic.HasCount).Should().Be((false, true), "the classic menu has room for all of them");
    }

    [Fact]
    public void SingleEntry_IsNotCounted()
    {
        // Assert
        Settings.Read(Extension("NVIDIA"))!.HasCount.Should().BeFalse();
        Settings.Read(Extension("7-Zip"))!.HasCount.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(Switches))]
    public void SwitchThatWaits_IsShownWhereTheUserHasPutIt(string app, string name)
    {
        // Arrange
        var (menu, option) = Find(app, name);
        FillIn(menu);
        var state = Settings.Read(Extension(menu))!;

        // Act
        var shown = state.With(new Dictionary<AppSwitch, bool> { [option] = false });

        // Assert
        shown.IsInSubmenu.Should().Be(menu.Submenu is null ? null : option != menu.Submenu);
        shown.Entries.Should().Equal(state.Entries.Select(entry => entry with { IsOn = entry.Entry != option }));
    }

    [Fact]
    public void NumberThatIsOnInAnotherWay_IsKept_WhenItIsTurnedOnAgain()
    {
        // Arrange
        var (menu, option) = Find("WinRAR", "Test archive");
        Registry.Add(WinRarItems, ("Test", 2));

        // Assert
        Settings.IsOn(option).Should().BeTrue();
        Settings.Switch(menu, option, isOn: true).Writes.Should().BeEmpty();
    }

    [Theory]
    [InlineData(@"C:\Program Files\App\WinRAR.ini")]
    [InlineData(@"%APPDATA%\WinRAR\WinRAR.ini")]
    public void WinRarThatKeepsItsSettingsInAFile_IsNotOffered(string file)
    {
        // Arrange
        _system.WithFile(file);

        // Assert
        Settings.Read(Extension("WinRAR")).Should().BeNull("the registry has no say then");
    }

    [Fact]
    public void Bandizip_WithoutSettings_ShowsWhatItsExtensionWasSeenToShow()
    {
        // Act
        var state = Settings.Read(Extension("Bandizip"))!;

        // Assert
        state.IsInSubmenu.Should().BeFalse();
        state.Entries.Where(entry => entry.IsOn).Select(entry => entry.Entry.Name).Should().Equal(
            "Extract Here", "Extract Here (Smart)", "Extract to \"Archive-Name\" folder", "Extract to another folder...",
            "Compress to \"FileName.zip\"", "Compress to \"FileName.7z\"", "Create an archive (Bandizip)", "New Folder");
    }

    [Theory]
    [InlineData("Open with Bandizip", "shell_OpenArchive")]
    [InlineData("Compress to each \"File/FolderName.zip\"", "shell_ArchivingEach")]
    public void EntryNobodyKnowsTheStateOf_IsOfferedOnceItHasAValue(string name, string value)
    {
        // Arrange
        var before = Settings.Read(Extension("Bandizip"))!;
        Registry.Add(BandizipKey, (value, 0), ("shell_Unheard", 1));

        // Act
        var after = Settings.Read(Extension("Bandizip"))!;

        // Assert
        before.Entries.Should().NotContain(entry => entry.Entry.Name == name);
        after.Entries.Should().HaveCount(before.Entries.Count + 1).And.Contain(entry => entry.Entry.Name == name && !entry.IsOn);
    }

    [Fact]
    public void SubmenuOfBandizip_IsAChoiceInTheClassicMenuOnly()
    {
        // Arrange
        var menu = KnownAppMenus.All.Single(menu => menu.App == "Bandizip");
        Registry.Add(BandizipKey, ("shell_ShowSubmenu", 0));

        // Act
        var modern = Settings.Read(TestItems.Packaged("Tool") with { ClassId = menu.Classes[^1] })!;

        // Assert
        modern.IsInSubmenu.Should().BeNull("there it is always one");
        modern.Entries.Should().NotBeEmpty();
        Settings.Read(Extension("Bandizip"))!.IsInSubmenu.Should().BeFalse();
    }

    [Fact]
    public void Nvidia_IsTurnedOnTheWayItDoesItself()
    {
        // Arrange
        var (menu, option) = Find("NVIDIA", "NVIDIA Control Panel");
        Registry.Add(@"HKCU\Software\NVIDIA Corporation\Global\NvCplApi\Policies", ("ContextUIPolicy", 0));

        // Act
        Runner.Make(Settings.Switch(menu, option, isOn: true));

        // Assert
        Number(@"HKCU\Software\NVIDIA Corporation\Global\NvCplApi\Policies", "ContextUIPolicy").Should().Be(2);
    }

    [Theory]
    [MemberData(nameof(Apps))]
    public void Extension_IsKnownByItsClass_InWhicheverMenuItIs(string app)
    {
        // Arrange
        var menu = KnownAppMenus.All.Single(menu => menu.App == app);
        FillIn(menu);

        // Assert
        Settings.Read(Extension(menu))!.Menu.Should().BeSameAs(menu);
        Settings.Read(TestItems.Packaged("Tool") with { ClassId = menu.Classes[^1] })!.Menu.Should().BeSameAs(menu);
        Settings.Read(TestItems.Verb("Tool") with { HandlerClassId = menu.Classes[0] }).Should().BeNull("it is one entry, whatever is behind it");
        Settings.Read(TestItems.Packaged("Tool")).Should().BeNull();
    }

    [Theory]
    [InlineData(ReadProblemKind.FileMissing)]
    [InlineData(ReadProblemKind.ClassNotRegistered)]
    public void AppThatIsGone_HasNothingToChoose(ReadProblemKind problem) =>
        Settings.Read(Extension("7-Zip") with { Problems = [new ReadProblem(problem, Library)] }).Should().BeNull();

    [Fact]
    public void KeyThatMayNotBeRead_IsNotOffered()
    {
        // Arrange
        Registry.Deny(SevenZipOptions);

        // Assert
        Settings.Read(Extension("7-Zip")).Should().BeNull();
    }

    [Theory]
    [InlineData("7-Zip", false)]
    [InlineData("WinRAR", false)]
    [InlineData("Bandizip", true)]
    public void Explorer_IsStartedAgain_OnlyForAnExtensionThatReadsItsSettingsOnce(string app, bool needsRestart)
    {
        // Arrange
        var menu = KnownAppMenus.All.Single(menu => menu.App == app);
        FillIn(menu);

        // Act
        var change = Runner.Make(Settings.Switch(menu, menu.Entries[0], isOn: false));

        // Assert
        change.NeedsExplorerRestart.Should().Be(needsRestart);
    }

    [Fact]
    public void Change_SaysWhatOfWhichAppItIsAbout()
    {
        // Arrange
        var (menu, option) = Find("7-Zip", "Test archive");

        // Act
        ChangePlan[] plans =
        [
            Settings.Switch(menu, option, isOn: false), Settings.Switch(menu, option, isOn: true),
            Settings.Switch(menu, menu.Submenu!, isOn: false), Settings.Switch(menu, menu.Submenu!, isOn: true),
        ];

        // Assert
        plans.Select(plan => (plan.Kind, plan.Subject, plan.ItemCount)).Should().Equal(
            (ChangeKind.TurnOff, "7-Zip: Test archive", 1), (ChangeKind.TurnOn, "7-Zip: Test archive", 1),
            (ChangeKind.TakeOutOfSubmenu, "7-Zip", 1), (ChangeKind.PutIntoSubmenu, "7-Zip", 1));
    }

    private static (AppMenu Menu, AppSwitch Option) Find(string app, string name)
    {
        var menu = KnownAppMenus.All.Single(menu => menu.App == app);
        return (menu, menu.Switches.Single(option => option.Name == name));
    }

    private static ShellExtension Extension(string app) => Extension(KnownAppMenus.All.Single(menu => menu.App == app));

    private static ShellExtension Extension(AppMenu menu) => new()
    {
        Name = menu.App,
        Owner = new OwnerApp(menu.App, Publisher: null, Library),
        Place = MenuPlace.AllFiles,
        Key = new RegistryLocation(Hive.LocalMachine, $@"{RegistryLocation.Classes}\*\{HandlerFolder.OfMenu}\{menu.App}"),
        ClassId = menu.Classes[0],
    };

    /// <summary>Gives the app a value for all it can choose, with everything turned on.</summary>
    private void FillIn(AppMenu menu)
    {
        foreach (var value in menu.Switches.GroupBy(option => (option.Location, option.Value)))
            Registry.Add(value.Key.Location.ToString(), (value.Key.Value, unchecked((int)value.Aggregate(0u, (all, option) => all | option.On))));
    }

    private Dictionary<AppSwitch, bool?> StatesOf(AppMenu menu) => menu.Switches.ToDictionary(option => option, Settings.IsOn);

    private List<bool?> StatesWithout(AppMenu menu, AppSwitch option) => [.. menu.Switches.Where(other => other != option).Select(Settings.IsOn)];

    private uint Number(string key, string value) => unchecked((uint)Registry.Read(new RegistryLocation(Hive.CurrentUser, key[@"HKCU\".Length..]))!.Values[value].Number!.Value);
}
