namespace WinContextMenuEditor.Application.Advice;

/// <summary>The items that many people turn off, those asked for most before the others. Each sign was held against the manifest, the registry or the source
/// code of its app: lists of tips are full of classes that are misspelled, or belong to something else.</summary>
public static class KnownItems
{
    private const string OneDrive = "Microsoft.OneDriveSync_8wekyb3d8bbwe";
    private const string Photos = "Microsoft.Windows.Photos_8wekyb3d8bbwe";

    /// <summary>The place of any single extension.</summary>
    private const string AnyType = @"SystemFileAssociations\.*";

    /// <summary>Where the command comes from Windows. Those of other programs are for documents, which people do print.</summary>
    private static readonly string[] PrintedByWindows =
    [
        @"SystemFileAssociations\image", "PBrush", "emffile", "wmffile", "rlefile", "wdpfile", "svgfile", "txtfile", "batfile", "cmdfile", "inifile", "inffile", "regfile",
        "JSFile", "JSEFile", "VBSFile", "VBEFile", "WSFFile", "InternetShortcut", "htmlfile", "xhtmlfile", "ttffile", "otffile", "ttcfile", "fonfile", "pfmfile",
    ];

    private static readonly ItemSign[] Unpackers =
    [
        Extension("23170F69-40C1-278A-1000-000100020000"), // 7-Zip
        Extension("B41DB860-64E4-11D2-9906-E49FADC173CA"), // WinRAR
        Extension("B41DB860-8EE4-11D2-9906-E49FADC173CA"),
        new PackageSign("WinRAR.ShellExtension_d9ma7nkbkv4rp"),
        new PackageSign("40174MouriNaruto.NanaZip*"),
    ];

    public static IReadOnlyList<KnownItem> All { get; } =
    [
        new("AskCopilot", AdviceGroup.HardlyMissed, Package("Microsoft.Copilot_8wekyb3d8bbwe", "CB3B0003-8088-4EDE-8769-8B354AB2FF8C")),

        // Its class is another one with some versions.
        new("AskMicrosoft365Copilot", AdviceGroup.HardlyMissed, new PackageSign("Microsoft.MicrosoftOfficeHub_8wekyb3d8bbwe", Verb: "AskM365Copilot")),
        new("Clipchamp", AdviceGroup.HardlyMissed, Package("Clipchamp.Clipchamp_yxz26nhyzhsrt", "8AB635F8-9A67-4698-AB99-784AD929F3B4")),
        new("PhotosDesigner", AdviceGroup.HardlyMissed, Package(Photos, "7A53B94A-4E6E-4826-B48E-535020B264E5")),
        new("PhotosErase", AdviceGroup.HardlyMissed, Package(Photos, "1100CBCD-B822-43F0-84CB-16814C2F6B44")),
        new("PhotosVisualSearch", AdviceGroup.HardlyMissed, Package(Photos, "9AAFEDA2-97B6-43EA-9466-9DE90501B1B6")),
        new("CastToDevice", AdviceGroup.HardlyMissed, Extension("7AD84985-87B4-4A16-BE58-8B72A5B390F7")),
        new("GiveAccess", AdviceGroup.HardlyMissed, Extension("F81E9010-6EA4-11CE-A7FF-00AA003CA9F6")),
        new("IncludeInLibrary", AdviceGroup.HardlyMissed, Extension("3DAD6C5D-2167-4CAE-9914-F99E41C12CFA")),
        new("TroubleshootCompatibility", AdviceGroup.HardlyMissed, Extension("1D27F844-3A1F-4410-85AC-14651078412D")),
        new("Paint3D", AdviceGroup.HardlyMissed, new VerbSign("3D Edit", AnyType)),
        new(
            "Skype", AdviceGroup.HardlyMissed,
            Package("Microsoft.SkypeApp_kzf8qxf38zg5c", "776DBC8D-7347-478C-8D71-791E12EF49D8"), new VerbSign("ShareWithSkype", "*")),
        new(
            "AmdSoftware", AdviceGroup.HardlyMissed,
            Package("AdvancedMicroDevicesInc-2.AMDRadeonSoftware_*", "6767B3BC-8FF7-11EC-B909-0242AC120002"),
            Package("AdvancedMicroDevicesInc-RSXCM_*", "FDADFEE3-02D1-4E7C-A511-380F4C98D73B"),
            Extension("5E2121EE-0300-11D4-8D3B-444553540000")),
        new("NvidiaApp", AdviceGroup.HardlyMissed, Extension("F2E8B4A1-9C7D-4F6E-B3A5-8D2C1F4E9B7A")),
        new("NvidiaControlPanel", AdviceGroup.HardlyMissed, Extension("3D1975AF-48C6-4F8E-A182-BE0E08FA86A9")),
        new("IntelGraphics", AdviceGroup.HardlyMissed, Extension("3AB1675A-CCFF-11D2-8B20-00A0C93CB1F4"), Extension("9B5F5829-A529-4B12-814A-E81BCB8D93FC")),
        new("WorkFolders", AdviceGroup.HardlyMissed, Extension("E61BF828-5E63-4287-BEF1-60B1A4FDE0E3")) { IsForWork = true },

        new("EditInNotepad", AdviceGroup.OnlyIfUnused, Package("Microsoft.WindowsNotepad_8wekyb3d8bbwe", "CA6CC9F1-867A-481E-951E-A28C5E4F01EA")),
        new("EditWithPaint", AdviceGroup.OnlyIfUnused, Package("Microsoft.Paint_8wekyb3d8bbwe", "2430F218-B743-4FD6-97BF-5C76541B4AE9")),
        new("EditWithPhotos", AdviceGroup.OnlyIfUnused, Package(Photos, "BFE0E2A4-C70C-4AD7-AC3D-10D1ECEBB5B4")),

        // Its class {5250E46F-BB09-D602-5891-F476DC89B700} is behind the menu of everything inside the folder of OneDrive.
        new(
            "OneDrive", AdviceGroup.OnlyIfUnused,
            [.. Enumerable.Range(0, 6).Select(number => Package(OneDrive, $"1FA0E654-C9F2-4A1F-9800-B9A75D744B0{number}")), Extension("CB3D0F55-BC2C-4C1A-85ED-23ED75B5106B")]),
        new(
            "Share", AdviceGroup.OnlyIfUnused,
            new SystemSign("Windows.ModernShare"), new SystemSign("Windows.ModernShareFlyout"), Extension("E2BF9676-5F8F-435C-97EB-11607A5BEDF7")),
        new("SendToMyPhone", AdviceGroup.OnlyIfUnused, new SystemSign("Windows.SendToMyPhone")),
        new("OpenInTerminal", AdviceGroup.OnlyIfUnused, Package("Microsoft.WindowsTerminal_8wekyb3d8bbwe", "9F156763-7844-4DC4-B2B1-901F640F5155")),
        new("RestorePreviousVersions", AdviceGroup.OnlyIfUnused, Extension("596AB062-B4D2-4215-9F74-E9109B0A8153")),
        new("Defender", AdviceGroup.OnlyIfUnused, Extension("09A47860-11B0-4DA5-AFA5-26D86198A780")),
        new("AddToFavorites", AdviceGroup.OnlyIfUnused, new VerbSign("pintohomefile", "*")),
        new("PinToQuickAccess", AdviceGroup.OnlyIfUnused, new VerbSign("pintohome", "Folder", "Drive")),
        new("PinToStart", AdviceGroup.OnlyIfUnused, new ExtensionSign(new Guid("470C0EBD-5D73-4D58-9CED-E91E22E23282")) { ExceptIn = "Launcher.*" }), // there it serves Start
        new("Spotlight", AdviceGroup.OnlyIfUnused, new VerbSign(".SpotlightLearnMore", "DesktopBackground"), new VerbSign(".SpotlightNextImage", "DesktopBackground")),
        new("BitLocker", AdviceGroup.OnlyIfUnused, new VerbSign("encrypt-bde", "Drive"), new VerbSign("encrypt-bde-elev", "Drive")),

        // Some types of pictures have a command of their own, which comes before the one of all pictures and prints with the same class.
        new(
            "Print", AdviceGroup.OnlyIfUnused,
            new VerbSign("print", PrintedByWindows), new VerbSign("print", AnyType) { HandlerClassId = new Guid("60FD46DE-F830-4894-A628-6FA81BC0190D") }),
        new("Rotate", AdviceGroup.OnlyIfUnused, Extension("FFE2A43C-56B9-4BF5-9A79-CC6D4285608A")),
        new("SetAsDesktopBackground", AdviceGroup.OnlyIfUnused, new VerbSign("setdesktopwallpaper", AnyType)),
        new("ExtractAll", AdviceGroup.OnlyIfUnused, Extension("B8CDCB65-B1BF-4B42-9428-1DFDB7EE92AF"), Extension("EE07CEF5-3441-4CFB-870A-4002C724783A")) { OnlyBeside = Unpackers },
        new("AlwaysAvailableOffline", AdviceGroup.OnlyIfUnused, Extension("474C98EE-CF3D-41F5-80E3-4AAB0AB04301")) { IsForWork = true },
        new("Dropbox", AdviceGroup.OnlyIfUnused, new PackageSign("DropboxInc.Dropbox_*"), new ExtensionSign(ClassId: null, "DropboxExt")),
        new("GoogleDrive", AdviceGroup.OnlyIfUnused, new ExtensionSign(ClassId: null, "DriveFS*"), new ExtensionSign(ClassId: null, "GDContextMenu")),
        new("Acrobat", AdviceGroup.OnlyIfUnused, Extension("A6595CD1-BF77-430A-A452-18696685F7C7")),
        new("VisualStudio", AdviceGroup.OnlyIfUnused, new VerbSign("AnyCode", "Directory", @"Directory\Background")),
        new("GitGui", AdviceGroup.OnlyIfUnused, new VerbSign("git_gui")),
        new("GitBash", AdviceGroup.OnlyIfUnused, new VerbSign("git_shell")),
        new("Vlc", AdviceGroup.OnlyIfUnused, new VerbSign("PlayWithVLC"), new VerbSign("AddToPlaylistVLC")),
        new("MediaPlayerList", AdviceGroup.OnlyIfUnused, new VerbSign("Enqueue") { HandlerClassId = new Guid("45597C98-80F6-4549-84FF-752CF55E2D29") }),

        new("NewBitmap", AdviceGroup.OnlyIfUnused, new NewFileSign(".bmp")),
        new("NewRichText", AdviceGroup.OnlyIfUnused, new NewFileSign(".rtf")),
        new("NewZip", AdviceGroup.OnlyIfUnused, new NewFileSign(".zip", "CompressedFolder")),
        new("NewAccess", AdviceGroup.OnlyIfUnused, new NewFileSign(".accdb"), new NewFileSign(".mdb")),
        new("NewPublisher", AdviceGroup.OnlyIfUnused, new NewFileSign(".pub")),

        new("SendToMail", AdviceGroup.OnlyIfUnused, new SendToSign("*.MAPIMail")),
        new("SendToFax", AdviceGroup.OnlyIfUnused, new SendToSign("Fax Recipient.lnk")),
        new("SendToDocuments", AdviceGroup.OnlyIfUnused, new SendToSign("*.mydocs")),
        new("SendToBluetooth", AdviceGroup.OnlyIfUnused, new SendToSign("Bluetooth File Transfer.lnk")),
    ];

    private static PackageSign Package(string family, string classId) => new(family, new Guid(classId));

    private static ExtensionSign Extension(string classId) => new(new Guid(classId));
}
