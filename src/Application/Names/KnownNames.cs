using WinContextMenuEditor.Application.Advice;

namespace WinContextMenuEditor.Application.Names;

/// <summary>The items this app has a name for. Each class was seen on a computer or in the manifest, the setup or the source code of its app, and most of the
/// names are what the extension itself answered when it was asked. The texts of Windows were held against that as well: a library has several that are
/// nearly the same.</summary>
public static class KnownNames
{
    private const string OneDrive = "Microsoft.OneDriveSync_8wekyb3d8bbwe";

    public static IReadOnlyList<KnownName> All { get; } =
    [
        // Windows. Its library puts the name of the product into this one by itself.
        OfAdvice("Defender"),
        OfAdvice("CastToDevice", "@playtomenu.dll,-101"),
        OfAdvice("GiveAccess", "@ntshrui.dll,-103"),
        // Its library has nearly the same text for a button, but not that of the entry.
        OfAdvice("IncludeInLibrary"),
        OfAdvice("TroubleshootCompatibility", "@acppage.dll,-2022"),
        OfAdvice("RestorePreviousVersions", "@twext.dll,-1037"),
        OfAdvice("Rotate", "@shell32.dll,-37612", "@shell32.dll,-37610"),
        OfAdvice("ExtractAll", "@zipfldr.dll,-10039"),
        OfAdvice("AlwaysAvailableOffline", "@cscui.dll,-38"),
        OfAdvice("WorkFolders", "@WorkfoldersControl.dll,-1"),
        new("Share", ["@ntshrui.dll,-5168"], Extension("E2BF9676-5F8F-435C-97EB-11607A5BEDF7")),
        new(
            "Actions", [Environment.ExpandEnvironmentVariables(
                @"@{%SystemRoot%\SystemApps\MicrosoftWindows.Client.FileExp_cw5n1h2txyewy\resources.pri?ms-resource://MicrosoftWindows.Client.FileExp/FileExplorerExtensions/Resources/SmartActionsButtonText}")],
            new ActionsSign()) { HasLetterBehind = true },
        // The last one is that of StartAllBack, which has a menu of its own there.
        new(
            "PinToStart", ["@shell32.dll,-51606"],
            Extension("470C0EBD-5D73-4D58-9CED-E91E22E23282"), Extension("A2A9545D-A0C2-42B4-9708-A0B2BADD77C8"), Extension("A2A9545D-A0C2-42B4-9708-A0B2BADD77C9")),
        new("PinToTaskbar", ["@shell32.dll,-5386"], Extension("90AA3A4E-1CBA-4233-B8BB-535773D48449")),
        new("CopyAsPath", ["@shell32.dll,-30328"], Extension("F3D06E7C-1E45-4A26-847E-F9FCDEE59BE0")),
        new("SendTo", ["@shell32.dll,-30312"], Extension("7BA4C740-9E81-11CF-99D3-00AA004AE837")),
        new("New", ["@shell32.dll,-30315"], Extension("D969A300-E7FF-11D0-A93B-00A0C90F2719")),
        new("OpenWith", ["@shell32.dll,-5376"], Extension("09799AFB-AD67-11D1-ABCD-00C04FC30936")),
        new("OpenFileLocation", ["@shell32.dll,-1033"], Extension("37EA3A21-7493-4208-A011-7F9EA79CE9F5")),
        new("NextDesktopBackground", ["@shell32.dll,-51920"], Extension("0BF754AA-C967-445C-AB3D-D8FDA9BAE7EF")),
        new("ShowInNavigationPane", ["@shell32.dll,-34618"], Extension("0AF96EDE-AEBF-41ED-A1C8-CF7A685505B6")),
        new("BurnToDisc", ["@shell32.dll,-31355"], Extension("FBEB8A05-BEEE-4442-804E-409D6C4515E9")),
        new("Encrypt", [], Extension("A470F8CF-A1E8-4F65-8335-227475AA5C46")),
        new("EnhancedStorage", ["@EhStorShell.dll,-101"], Extension("2854F705-3548-414C-A113-93E27C808C85")),

        // Only Windows for ARM64 has it, by the name of its library. All extensions whose libraries are for x64 come into the menu through this one.
        new("ExtensionsForX64", [], Extension("C228D7C0-BC1C-48EC-852D-4B09615E2674")),

        // All that the menu of a shortcut has of the thing it leads to comes from this one.
        new("MenuOfTarget", [], new ExtensionSign(new Guid("00021401-0000-0000-C000-000000000046"))),
        new("ExtractDragged", ["@zipfldr.dll,-10095"], Dragged("BD472F60-27FA-11CF-B8B4-444553540000"), Dragged("D12E3394-DE4B-4777-93E9-DF0AC88F8584")),
        new("RemoveProperties", ["@shell32.dll,-31254"], new VerbSign("removeproperties") { HandlerClassId = new Guid("09A28848-0E97-4CEF-B950-CEA037161155") }),
        new("Properties", ["@shell32.dll,-33555"], new VerbSign("ModernProperties") { HandlerClassId = new Guid("C2F0A74D-5B89-4F1C-8D6E-2A9B7E4F1C03") }),
        // Disk images: its class is called "Disc Image Mount".
        new("Mount", ["@shell32.dll,-31472"], new VerbSign("mount") { HandlerClassId = new Guid("9AB3B1C9-3225-4BB4-93B6-BFB3C0D93743") }),
        new("SyncCenter", ["@shell32.dll,-22062"], new VerbSign("OfflineFilesLaunchSyncCenter") { HandlerClassId = new Guid("815509B5-2940-4287-83DD-13EA06E181DD") }) { InsteadOf = @"@%SystemRoot%\system32\cscui.dll,-7006" },
        new("ExploreBackground", ["@shell32.dll,-52129"], new VerbSign(".SpotlightLearnMore") { HandlerClassId = new Guid("5C6B744C-4CD1-5EA7-BDC6-0E6679A956BF") }),
        new("NextBackground", ["@shell32.dll,-52130"], new VerbSign(".SpotlightNextImage") { HandlerClassId = new Guid("2ECAB2B4-B6A8-5482-0AE6-D1A5BF594B00") }),
        new("EditStickers", ["@themecpl.dll,-704"], new VerbSign("EditStickers") { HandlerClassId = new Guid("3C0E1E28-51F1-4130-98AC-0FBFB5FE4638") }),

        // The apps of Microsoft.
        OfAdvice("AskCopilot"),
        OfAdvice("AskMicrosoft365Copilot"),
        OfAdvice("Clipchamp"),
        OfAdvice("PhotosDesigner"),
        OfAdvice("PhotosErase"),
        OfAdvice("PhotosVisualSearch"),
        OfAdvice("EditWithPhotos"),
        OfAdvice("EditInNotepad"),
        OfAdvice("EditWithPaint"),
        OfAdvice("OpenInTerminal"),
        OfAdvice("Skype"),

        // Which of its six classes has which entry changes with what is clicked.
        new(
            "OneDriveMenu", [],
            [
                .. Enumerable.Range(0, 6).Select(number => Package(OneDrive, $"1FA0E654-C9F2-4A1F-9800-B9A75D744B0{number}")),
                Package(OneDrive, "5250E46F-BB09-D602-5891-F476DC89B700"),
                Extension("CB3D0F55-BC2C-4C1A-85ED-23ED75B5106B"),
            ]),
        new("PowerRename", [], Package("Microsoft.PowerToys.PowerRenameContextMenu_8wekyb3d8bbwe", "1861E28B-A1F0-4EF4-A1FE-4C8CA88E2174"), Extension("0440049F-D1DC-4E46-B27B-98393D79486B")),
        new("FileLocksmith", [], Package("Microsoft.PowerToys.FileLocksmithContextMenu_8wekyb3d8bbwe", "AAF1E27D-4976-49C2-8895-AAFA743C0A7E"), Extension("84D68575-E186-46AD-B0CB-BAEB45EE29C0")),
        new("ImageResizer", [], Package("Microsoft.PowerToys.ImageResizerContextMenu_8wekyb3d8bbwe", "8F491918-259F-451A-950F-8C3EBF4864AF"), Extension("51B4D7E5-7568-4234-B4BB-47FB3C016A69")),
        new("NewPlus", [], Package("Microsoft.PowerToys.NewPlusContextMenu_8wekyb3d8bbwe", "69824FC6-4660-4A09-9E7C-48DA63C6CC0F")),
        // What its package is called was never seen for certain.
        new("OpenWithCode", [], Package(family: null, "1C6DF0C0-192A-4451-BE36-6A59A86A692E"), Package(family: null, "F5EA5883-1DA8-4A05-864A-D5DE2D2B2854")),

        // Graphics.
        OfAdvice("AmdSoftware"),
        OfAdvice("NvidiaApp"),
        OfAdvice("NvidiaControlPanel"),
        OfAdvice("IntelGraphics"),
        new("RunWithGraphicsProcessor", [], Extension("A929C4CE-FD36-4270-B4F5-34ECAC5BD63C")),
        new("RenderOpenGl", [], Extension("E97DEC16-A50D-49BB-AE24-CF682282E08D")),

        // Others.
        OfAdvice("Dropbox"),
        OfAdvice("GoogleDrive"),
        OfAdvice("Acrobat"),
        new("Mega", [], Package("MEGASyncShellSparse_8hw2nvev9rf4t", "F9E3E837-B080-4BB1-A508-632CC3E751B7")),
        new("SevenZip", [], Extension("23170F69-40C1-278A-1000-000100020000"), Dragged("23170F69-40C1-278A-1000-000100020000")),
        new(
            "Bandizip", [],
            Package("BandizipShellext3_k548er2v6phy8", "0001DEAD-9BF7-4CFA-8A5C-DE8679340001"), Package("BandizipShellext3_k548er2v6phy8", "0001DEAD-9BF7-4CFA-8A5C-DE8679340002"),
            Extension("5B69A6B4-393B-459C-8EBB-214237A9E7AC")),
        new(
            "EditWithNotepadPlusPlus", [],
            Package("NotepadPlusPlus_2247w0b46hfww", "E6950302-61F0-4FEB-97DB-855E30D4A991"), new VerbSign("ANotepad++*") { HandlerClassId = new Guid("B298D29A-A6ED-11DE-BA8C-A68E55D89593") }),
        new("ConvertWithFoxit", [], Package("FoxitPDFEditorCoreApp_p8w8vzan42gcw", "A7D9C6B2-1F34-4C8B-9E5F-ABCDEF123456"), Extension("C5269811-4A29-4818-A4BB-111F9FC63A5F")),
        new("OpenInChatGpt", [], Package("OpenAI.Codex_2p2nqsd0c76g0", "D28D30E7-17F3-41D9-93F0-9BAE6DC4884B")),
        new("PlayWithVlc", [], new VerbSign("PlayWithVLC")),
        new("AddToVlcPlaylist", [], new VerbSign("AddToPlaylistVLC")),
    ];

    /// <summary>The name of what many people turn off. A command of a key tells its own text, and that is what the menu shows.</summary>
    private static KnownName OfAdvice(string id, params string[] textsOfWindows) =>
        new(id, textsOfWindows, [.. KnownItems.All.Single(known => known.Id == id).Signs.Where(sign => sign is not VerbSign)]);

    private static PackageSign Package(string? family, string classId) => new(family, new Guid(classId));

    private static ExtensionSign Extension(string classId) => new(new Guid(classId));

    private static ExtensionSign Dragged(string classId) => new(new Guid(classId)) { IsForDragging = true };
}
