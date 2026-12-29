using AwesomeAssertions;

using WinContextMenuEditor.Application.Advice;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Names;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.Application.Advice;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Names;

public class KnownNamesTests
{
    private const string User = $@"HKCU\{RegistryLocation.Classes}";
    private const string Defender = "{09A47860-11B0-4DA5-AFA5-26D86198A780}";

    /// <summary>How the items are registered that are not among the suggestions, each written down from the registry of a computer, a manifest or the source of its app.</summary>
    private static readonly (string Known, MenuFact Fact)[] Others =
    [
        ("Share", new("extension", "AllFilesystemObjects", "ModernSharing", "{e2bf9676-5f8f-435c-97eb-11607a5bedf7}")),
        ("Actions", new("actions", "for pictures")),
        ("PinToStart", new("extension", "Folder", "PintoStartScreen", "{470C0EBD-5D73-4d58-9CED-E91E22E23282}")),
        ("PinToStart", new("extension", "Launcher.ImmersiveApplication", "PintoStartScreen", "{470C0EBD-5D73-4d58-9CED-E91E22E23282}")),
        ("PinToStart", new("extension", "*", "{a2a9545d-a0c2-42b4-9708-a0b2badd77c8}", "Start Menu Pin")),
        ("PinToStart", new("extension", "AllFilesystemObjects", "{a2a9545d-a0c2-42b4-9708-a0b2badd77c9}", "StartIsBack Menu Pin")),
        ("PinToTaskbar", new("extension", "*", "{90AA3A4E-1CBA-4233-B8BB-535773D48449}", "Taskband Pin")),
        ("CopyAsPath", new("extension", "AllFilesystemObjects", "CopyAsPathMenu", "{f3d06e7c-1e45-4a26-847e-f9fcdee59be0}")),
        ("SendTo", new("extension", "AllFilesystemObjects", "SendTo", "{7BA4C740-9E81-11CF-99D3-00AA004AE837}")),
        ("New", new("extension", @"Directory\Background", "New", "{D969A300-E7FF-11d0-A93B-00A0C90F2719}")),
        ("OpenWith", new("extension", "*", "Open With", "{09799AFB-AD67-11d1-ABCD-00C04FC30936}")),
        ("OpenFileLocation", new("extension", "lnkfile", "OpenContainingFolderMenu", "{37ea3a21-7493-4208-a011-7f9ea79ce9f5}")),
        ("NextDesktopBackground", new("extension", "DesktopBackground", "DesktopSlideshow", "{0bf754aa-c967-445c-ab3d-d8fda9bae7ef}")),
        ("ShowInNavigationPane", new("extension", "LibraryFolder", "LibraryFolder", "{0af96ede-aebf-41ed-a1c8-cf7a685505b6}")),
        ("BurnToDisc", new("extension", "Drive", "{fbeb8a05-beee-4442-804e-409d6c4515e9}")),
        ("Encrypt", new("extension", "*", "Open With EncryptionMenu", "{A470F8CF-A1E8-4f65-8335-227475AA5C46}")),
        ("Encrypt", new("extension", "Directory", "EncryptionMenu", "{A470F8CF-A1E8-4f65-8335-227475AA5C46}")),
        ("EnhancedStorage", new("extension", "Drive", "EnhancedStorageShell", "{2854F705-3548-414C-A113-93E27C808C85}")),
        ("ExtensionsForX64", new("extension", "*", "{C228D7C0-BC1C-48EC-852D-4B09615E2674}")),
        ("MenuOfTarget", new("extension", "lnkfile", "{00021401-0000-0000-C000-000000000046}")),
        ("ExtractDragged", new("extension of dragging", "Folder", "{BD472F60-27FA-11cf-B8B4-444553540000}")),
        ("ExtractDragged", new("extension of dragging", "Folder", "{D12E3394-DE4B-4777-93E9-DF0AC88F8584}")),
        ("RemoveProperties", new("drop alone", "*", "removeproperties", "{09a28848-0e97-4cef-b950-cea037161155}")),
        ("Properties", new("verb", "AllFilesystemObjects", "ModernProperties", "{C2F0A74D-5B89-4F1C-8D6E-2A9B7E4F1C03}")),
        ("Mount", new("handler", "Windows.IsoFile", "mount", "{9ab3b1c9-3225-4bb4-93b6-bfb3c0d93743}")),
        ("SyncCenter", new("verb", "AllFilesystemObjects", "OfflineFilesLaunchSyncCenter", "{815509B5-2940-4287-83DD-13EA06E181DD}")),
        ("ExploreBackground", new("handler", "DesktopBackground", ".SpotlightLearnMore", "{5C6B744C-4CD1-5EA7-BDC6-0E6679A956BF}")),
        ("NextBackground", new("handler", "DesktopBackground", ".SpotlightNextImage", "{2ECAB2B4-B6A8-5482-0AE6-D1A5BF594B00}")),
        ("EditStickers", new("handler", "DesktopBackground", "EditStickers", "{3C0E1E28-51F1-4130-98AC-0FBFB5FE4638}")),
        ("OneDriveMenu", new("package", "Microsoft.OneDriveSync_8wekyb3d8bbwe", "{5250E46F-BB09-D602-5891-F476DC89B700}", "Command0")),
        ("PowerRename", new("package", "Microsoft.PowerToys.PowerRenameContextMenu_8wekyb3d8bbwe", "{1861E28B-A1F0-4EF4-A1FE-4C8CA88E2174}", "PowerRenameCommand")),
        ("PowerRename", new("extension", "AllFilesystemObjects", "PowerRenameExt", "{0440049F-D1DC-4E46-B27B-98393D79486B}")),
        ("FileLocksmith", new("package", "Microsoft.PowerToys.FileLocksmithContextMenu_8wekyb3d8bbwe", "{AAF1E27D-4976-49C2-8895-AAFA743C0A7E}", "FileLocksmithCommand")),
        ("FileLocksmith", new("extension", "AllFilesystemObjects", "FileLocksmithExt", "{84D68575-E186-46AD-B0CB-BAEB45EE29C0}")),
        ("ImageResizer", new("package", "Microsoft.PowerToys.ImageResizerContextMenu_8wekyb3d8bbwe", "{8F491918-259F-451A-950F-8C3EBF4864AF}", "ImageResizerCommand")),
        ("ImageResizer", new("extension", @"SystemFileAssociations\.png", "ImageResizer", "{51B4D7E5-7568-4234-B4BB-47FB3C016A69}")),
        ("NewPlus", new("package", "Microsoft.PowerToys.NewPlusContextMenu_8wekyb3d8bbwe", "{69824FC6-4660-4A09-9E7C-48DA63C6CC0F}", "NewPlus")),
        ("OpenWithCode", new("package", "Microsoft.VSCode_8wekyb3d8bbwe", "{1C6DF0C0-192A-4451-BE36-6A59A86A692E}", "OpenWithCode")),
        ("OpenWithCode", new("package", "Microsoft.VSCode_8wekyb3d8bbwe", "{F5EA5883-1DA8-4A05-864A-D5DE2D2B2854}", "OpenWithCode")),
        ("RunWithGraphicsProcessor", new("extension", "exefile", "NvAppShExt", "{A929C4CE-FD36-4270-B4F5-34ECAC5BD63C}")),
        ("RenderOpenGl", new("extension", "lnkfile", "OpenGLShExt", "{E97DEC16-A50D-49BB-AE24-CF682282E08D}")),
        ("Mega", new("package", "MEGASyncShellSparse_8hw2nvev9rf4t", "{F9E3E837-B080-4BB1-A508-632CC3E751B7}", "MEGAShellExtMenuCmd1")),
        ("SevenZip", new("extension", "*", "7-Zip", "{23170F69-40C1-278A-1000-000100020000}")),
        ("SevenZip", new("extension of dragging", "Directory", "7-Zip", "{23170F69-40C1-278A-1000-000100020000}")),
        ("Bandizip", new("extension", "*", "AABdzCtx", "{5B69A6B4-393B-459C-8EBB-214237A9E7AC}")),
        ("Bandizip", new("package", "BandizipShellext3_k548er2v6phy8", "{0001DEAD-9BF7-4CFA-8A5C-DE8679340001}", "Bandizip")),
        ("Bandizip", new("package", "BandizipShellext3_k548er2v6phy8", "{0001DEAD-9BF7-4CFA-8A5C-DE8679340002}", "Bandizip")),
        ("EditWithNotepadPlusPlus", new("package", "NotepadPlusPlus_2247w0b46hfww", "{E6950302-61F0-4FEB-97DB-855E30D4A991}", "EditWithNotepadPlusPlus")),
        ("EditWithNotepadPlusPlus", new("handler", "*", "ANotepad++64", "{B298D29A-A6ED-11DE-BA8C-A68E55D89593}")),
        ("ConvertWithFoxit", new("package", "FoxitPDFEditorCoreApp_p8w8vzan42gcw", "{A7D9C6B2-1F34-4C8B-9E5F-ABCDEF123456}", "ConvertToPDF")),
        ("ConvertWithFoxit", new("extension", "Folder", "Foxit_ConvertToPDF", "{C5269811-4A29-4818-A4BB-111F9FC63A5F}")),
        ("OpenInChatGpt", new("package", "OpenAI.Codex_2p2nqsd0c76g0", "{D28D30E7-17F3-41D9-93F0-9BAE6DC4884B}", "OpenProjectInCodex")),
        ("PlayWithVlc", new("verb", "Directory", "PlayWithVLC")),
        ("AddToVlcPlaylist", new("verb", @"SystemFileAssociations\.mkv", "AddToPlaylistVLC")),
    ];

    private readonly FakeSystem _system = new() { TextOf = id => $"<{id}>" };

    public KnownNamesTests() => _system.Registry.Add(@"HKCU\Software").Add(@"HKLM\Software");

    public static TheoryData<string, string> Named => new(Facts.Where(entry => entry.Fact.Kind is not "actions").Select(entry => (entry.Known, entry.Fact.ToString())));

    public static TheoryData<string> WithoutName =>
    [
        .. MenuFact.Suggested.Select(entry => entry.Fact).Concat(MenuFact.NotSuggested).Where(fact => Facts.All(entry => entry.Fact != fact)).Select(fact => fact.ToString()),
    ];

    /// <summary>What is suggested has its name there. OneDrive does several things, and only one of them is the one people turn it off for.</summary>
    private static IEnumerable<(string Known, MenuFact Fact)> Facts =>
        MenuFact.Suggested.Where(entry => entry.Fact.Kind is "package" or "extension").Select(entry => entry.Known is "OneDrive" ? ("OneDriveMenu", entry.Fact) : entry).Concat(Others).DistinctBy(entry => entry.Fact);

    [Theory]
    [MemberData(nameof(Named))]
    public void KnownItem_HasItsName_AndStaysWhatItIs(string known, string fact)
    {
        // Arrange
        Facts.First(entry => entry.Fact.ToString() == fact).Fact.PutInto(_system);

        // Act
        var item = AllItems().Should().ContainSingle().Subject;
        _system.TextOf = _ => null;
        var asRegistered = AllItems().Single();

        // Assert
        (item.Name, item.KnownAs).Should().Be(($"<{known}>", known));
        (asRegistered.Name, asRegistered.KnownAs).Should().Be((item.RegisteredName, null));
        (asRegistered.Id, asRegistered.Owner, asRegistered.Places.Count).Should().Be((item.Id, item.Owner, item.Places.Count));
    }

    [Theory]
    [MemberData(nameof(WithoutName))]
    public void ItemThatTellsItsTextItself_OrThatNobodyKnows_KeepsItsName(string fact)
    {
        // Arrange
        var one = MenuFact.Suggested.Select(entry => entry.Fact).Concat(MenuFact.NotSuggested).First(entry => entry.ToString() == fact).PutInto(_system);

        // Act
        var item = AllItems().Should().HaveCount(one.ItemCount).And.Subject.First();

        // Assert
        (item.Name, item.KnownAs).Should().Be((item.RegisteredName, null));
    }

    [Fact]
    public void EverySign_IsOneThatWasSeen()
    {
        // Arrange
        foreach (var (_, fact) in Facts)
            fact.PutInto(_system);
        var items = AllItems().ToList();

        // Act
        var unseen = KnownNames.All.SelectMany(known => known.Signs.Where(sign => !items.Exists(sign.Fits)).Select(sign => $"{known.Id}: {sign}"));

        // Assert
        unseen.Should().BeEmpty("a name for what nobody has seen may be that of something else");
        KnownNames.All.Should().OnlyContain(known => known.Signs.Count > 0).And.OnlyHaveUniqueItems(known => known.Id);
        items.Should().OnlyContain(item => KnownNames.All.Count(known => known.Fits(item)) == 1);
    }

    /// <summary>The history of the user has them. One that is gone, or stands for something else, would give an old change another name.</summary>
    [Fact]
    public void IdsOfTheHistory_AreStillThere() => KnownNames.All.Select(known => known.Id).Should().Contain(
    [
        "Defender", "CastToDevice", "GiveAccess", "IncludeInLibrary", "TroubleshootCompatibility", "RestorePreviousVersions", "Rotate", "ExtractAll", "AlwaysAvailableOffline", "WorkFolders", "Share", "PinToStart",
        "PinToTaskbar", "CopyAsPath", "SendTo", "New", "OpenWith", "OpenFileLocation", "NextDesktopBackground", "ShowInNavigationPane", "BurnToDisc", "Encrypt", "EnhancedStorage", "ExtensionsForX64", "MenuOfTarget", "ExtractDragged",
        "RemoveProperties", "Properties", "SyncCenter", "ExploreBackground", "NextBackground", "EditStickers", "AskCopilot", "AskMicrosoft365Copilot", "Clipchamp", "PhotosDesigner", "PhotosErase", "PhotosVisualSearch",
        "EditWithPhotos", "EditInNotepad", "EditWithPaint", "OpenInTerminal", "Skype", "OneDriveMenu", "PowerRename", "FileLocksmith", "ImageResizer", "NewPlus", "OpenWithCode", "AmdSoftware", "NvidiaApp",
        "NvidiaControlPanel", "IntelGraphics", "RunWithGraphicsProcessor", "RenderOpenGl", "Dropbox", "GoogleDrive", "Acrobat", "Mega", "SevenZip", "Bandizip", "EditWithNotepadPlusPlus", "ConvertWithFoxit", "OpenInChatGpt",
        "PlayWithVlc", "AddToVlcPlaylist", "Mount",
    ]);

    [Fact]
    public void TextOfWindows_ComesBeforeThatOfTheApp_WhenAllOfItIsThere()
    {
        // Arrange
        AddExtension("PlayTo", "{7AD84985-87B4-4A16-BE58-8B72A5B390F7}");
        AddExtension("ShellImagePreview", "{FFE2A43C-56B9-4BF5-9A79-CC6D4285608A}");
        _system.WithText("@playtomenu.dll,-101", "&Cast to Device").WithText("@shell32.dll,-37612", "Rotate ri&ght");

        // Act
        var withOne = Names();
        _system.WithText("@shell32.dll,-37610", "Rotate &left");
        var withBoth = Names();

        // Assert
        withOne.Should().Equal("Cast to Device", "<Rotate>");
        withBoth.Should().Equal("Cast to Device", "Rotate right, Rotate left");
    }

    /// <summary>The suggestions speak the language of the app, and the menus that of Windows.</summary>
    [Fact]
    public void ItemThatWindowsNamesInItsOwnLanguage_IsFoundByTheNameOfTheAppToo()
    {
        // Arrange
        AddExtension("PlayTo", "{7AD84985-87B4-4A16-BE58-8B72A5B390F7}");
        AddExtension("EPP", Defender);
        _system.WithText("@playtomenu.dll,-101", "Трансляція на пристрій").TextOf = id => id is "CastToDevice" ? "Cast to Device" : $"<{id}>";

        // Act
        var items = AllItems().ToList();
        _system.WithText("@playtomenu.dll,-101", "&Cast to device...");
        var same = AllItems().First();

        // Assert
        items.Select(item => (item.Name, item.OtherName)).Should().Equal(("Трансляція на пристрій", "Cast to Device"), ("<Defender>", null));
        items.FindAll(SearchQuery.Parse("cast to")!.Matches).Should().ContainSingle().Which.Name.Should().Be("Трансляція на пристрій");
        same.OtherName.Should().BeNull("signs make no other name");
    }

    /// <summary>One suggestion speaks of both commands, and each of them is only one.</summary>
    [Fact]
    public void CommandsOfOneSuggestion_AreEachFoundByTheirOwnName()
    {
        // Arrange
        foreach (var (key, text) in new[] { ("AddToPlaylistVLC", "Додати до списку відтворення VLC"), ("PlayWithVLC", "Відтворити у VLC") })
            _system.Registry.Add($@"{User}\Directory\shell\{key}", ("MUIVerb", text)).Add($@"{User}\Directory\shell\{key}\command", ("", @"C:\tool.exe"));

        // Act
        var items = AllItems().ToList();

        // Assert
        items.Select(item => (item.Name, item.OtherName)).Should().Equal(("Додати до списку відтворення VLC", "<AddToVlcPlaylist>"), ("Відтворити у VLC", "<PlayWithVlc>"));
        items.Should().AllSatisfy(item => KnownItems.All.Where(known => known.Fits(item)).Should().ContainSingle().Which.Id.Should().Be("Vlc"));
    }

    [Fact]
    public void ItemWithoutAnyBetterText_KeepsItsName()
    {
        // Arrange
        AddExtension("EPP", Defender);
        AddExtension("PlayTo", "{7AD84985-87B4-4A16-BE58-8B72A5B390F7}");
        _system.WithText("@playtomenu.dll,-101", "PlayTo").TextOf = _ => "";

        // Act
        var items = AllItems().ToList();

        // Assert
        items.Select(item => (item.Name, item.RegisteredName, item.KnownAs)).Should().Equal(("EPP", "EPP", null), ("PlayTo", "PlayTo", null));
    }

    [Theory]
    [InlineData(null, "<RemoveProperties>")]
    [InlineData("Clean this file", "Clean this file")]
    public void CommandWithATextInItsKey_KeepsIt_SinceTheMenuShowsIt(string? text, string expected)
    {
        // Arrange
        new MenuFact("drop alone", "*", "removeproperties", "{09A28848-0E97-4CEF-B950-CEA037161155}").PutInto(_system);
        if (text is not null)
            _system.Registry.Add($@"{User}\*\shell\removeproperties", ("MUIVerb", text));

        // Act & Assert
        Names().Should().Equal(expected);
    }

    [Theory]
    [InlineData(@"@%SystemRoot%\system32\cscui.dll,-7006", "<SyncCenter>")]
    [InlineData("My syncs", "My syncs")]
    public void TextOfWindowsThatSaysLess_IsReplaced_ButNotThatOfTheUser(string text, string expected)
    {
        // Arrange
        new MenuFact("verb", "AllFilesystemObjects", "OfflineFilesLaunchSyncCenter", "{815509B5-2940-4287-83DD-13EA06E181DD}").PutInto(_system.WithText(@"@%SystemRoot%\system32\cscui.dll,-7006", "Launches Sync Center."));
        _system.Registry.Add($@"{User}\AllFilesystemObjects\shell\OfflineFilesLaunchSyncCenter", ("MuiVerb", text));

        // Act & Assert
        Names().Should().Equal(expected);
    }

    [Fact]
    public void WhatKeepsAnotherCommandOutOfTheMenu_IsToldByItsName()
    {
        // Arrange
        new MenuFact("package", "Microsoft.WindowsNotepad_8wekyb3d8bbwe", "{CA6CC9F1-867A-481E-951E-A28C5E4F01EA}", "OpenInNotepad").PutInto(_system);
        new MenuFact("package", "Zebra_abc", "{ABCDEF01-2222-3333-4444-555555555555}", "Zebra").PutInto(_system);
        _system.Registry.Add($@"HKCU\{RegistryLocation.BlockedClasses}", ("{CA6CC9F1-867A-481E-951E-A28C5E4F01EA}", ""));

        // Act
        var leftOut = AllItems().OfType<PackagedCommand>().SelectMany(command => command.LeftOut);

        // Assert
        leftOut.Should().ContainSingle().Which.Because.Should().Be("<EditInNotepad>");
    }

    [Fact]
    public void NameThatWasKept_IsReadInTheLanguageOfNow_AndOneFromElsewhereIsNone()
    {
        // Arrange
        var language = "en";
        var names = new ItemNames(_system.WithText("@shell32.dll,-30312", "Se&nd to"), id => $"{language} {id}");

        // Act
        var before = names.Of("Defender");
        language = "uk";
        var after = names.Of("Defender");

        // Assert
        (before, after).Should().Be(("en Defender", "uk Defender"));
        names.Of("SendTo").Should().Be("Send to");
        names.Of("OfALaterVersion").Should().BeNull();
        names.Of(id: null).Should().BeNull();
    }

    private void AddExtension(string key, string classId) => _system.Registry.Add($@"{User}\*\shellex\ContextMenuHandlers\{key}", ("", classId));

    private IEnumerable<string> Names() => AllItems().Select(item => item.Name);

    private IEnumerable<MenuItem> AllItems() => _system.ReadCatalog(new CatalogScope(HasAllTypes: true)).AllItems;
}
