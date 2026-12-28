using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

namespace WinContextMenuEditor.UnitTests.Application.Advice;

/// <summary>How items of Windows and of known apps are registered, each written down from a manifest, a registry or the source of its app, and not from the
/// table that is tested with them.</summary>
/// <param name="Kind">What the other three are the names of: see <see cref="PutInto"/>.</param>
internal sealed record MenuFact(string Kind, string One, string Two = "", string Three = "")
{
    private const string User = $@"HKCU\{RegistryLocation.Classes}";

    /// <summary>What the suggestions are made of, by the id of the known item.</summary>
    public static IReadOnlyList<(string Known, MenuFact Fact)> Suggested { get; } =
    [
        ("AskCopilot", new("package", "Microsoft.Copilot_8wekyb3d8bbwe", "{CB3B0003-8088-4EDE-8769-8B354AB2FF8C}", "AskCopilot")),
        ("AskMicrosoft365Copilot", new("package", "Microsoft.MicrosoftOfficeHub_8wekyb3d8bbwe", "{4A616E61-3BFE-4F5C-937F-B8602BF16679}", "AskM365Copilot")),
        ("AskMicrosoft365Copilot", new("package", "Microsoft.MicrosoftOfficeHub_8wekyb3d8bbwe", "{DB6BACB1-FC31-4B28-9C53-7240A4F98404}", "AskM365Copilot")),
        ("Clipchamp", new("package", "Clipchamp.Clipchamp_yxz26nhyzhsrt", "{8AB635F8-9A67-4698-AB99-784AD929F3B4}", "EditWith")),
        ("PhotosDesigner", new("package", "Microsoft.Windows.Photos_8wekyb3d8bbwe", "{7A53B94A-4E6E-4826-B48E-535020B264E5}", "CreateWithDesigner")),
        ("PhotosErase", new("package", "Microsoft.Windows.Photos_8wekyb3d8bbwe", "{1100CBCD-B822-43F0-84CB-16814C2F6B44}", "BEraseObjects")),
        ("PhotosVisualSearch", new("package", "Microsoft.Windows.Photos_8wekyb3d8bbwe", "{9AAFEDA2-97B6-43EA-9466-9DE90501B1B6}", "VisualSearch")),
        ("CastToDevice", new("extension", @"SystemFileAssociations\.mp4", "PlayTo", "{7ad84985-87b4-4a16-be58-8b72a5b390f7}")),
        ("CastToDevice", new("extension", @"SystemFileAssociations\Directory.Audio", "PlayTo", "{7ad84985-87b4-4a16-be58-8b72a5b390f7}")),
        ("GiveAccess", new("extension", @"Directory\Background", "Sharing", "{f81e9010-6ea4-11ce-a7ff-00aa003ca9f6}")),
        ("IncludeInLibrary", new("extension", "Folder", "Library Location", "{3dad6c5d-2167-4cae-9914-f99e41c12cfa}")),
        ("TroubleshootCompatibility", new("extension", "exefile", "Compatibility", "{1d27f844-3a1f-4410-85ac-14651078412d}")),
        ("TroubleshootCompatibility", new("extension", "lnkfile", "{1d27f844-3a1f-4410-85ac-14651078412d}")),
        ("Paint3D", new("verb", @"SystemFileAssociations\.png", "3D Edit")),
        ("Skype", new("package", "Microsoft.SkypeApp_kzf8qxf38zg5c", "{776DBC8D-7347-478C-8D71-791E12EF49D8}", "ShareWithSkype")),
        ("Skype", new("verb", "*", "ShareWithSkype")),
        ("AmdSoftware", new("package", "AdvancedMicroDevicesInc-2.AMDRadeonSoftware_0a9344xs7nr4m", "{6767B3BC-8FF7-11EC-B909-0242AC120002}", "Command1")),
        ("AmdSoftware", new("package", "AdvancedMicroDevicesInc-RSXCM_fhmx3h6dzfmvj", "{FDADFEE3-02D1-4E7C-A511-380F4C98D73B}", "Command1")),
        ("AmdSoftware", new("package", "AdvancedMicroDevicesInc-RSXCM_v2es6h43hjn86", "{FDADFEE3-02D1-4E7C-A511-380F4C98D73B}", "Command1")),
        ("AmdSoftware", new("extension", @"Directory\Background", "ACE", "{5E2121EE-0300-11D4-8D3B-444553540000}")),
        ("NvidiaApp", new("extension", @"Directory\Background", "NvAppDesktopContext", "{F2E8B4A1-9C7D-4F6E-B3A5-8D2C1F4E9B7A}")),
        ("NvidiaControlPanel", new("extension", @"Directory\Background", "NvCplDesktopContext", "{3D1975AF-48C6-4f8e-A182-BE0E08FA86A9}")),
        ("IntelGraphics", new("extension", @"Directory\Background", "igfxcui", "{3AB1675A-CCFF-11D2-8B20-00A0C93CB1F4}")),
        ("IntelGraphics", new("extension", @"Directory\Background", "igfxDTCM", "{9B5F5829-A529-4B12-814A-E81BCB8D93FC}")),
        ("WorkFolders", new("extension", "*", "WorkFolders", "{E61BF828-5E63-4287-BEF1-60B1A4FDE0E3}")),
        ("EditInNotepad", new("package", "Microsoft.WindowsNotepad_8wekyb3d8bbwe", "{CA6CC9F1-867A-481E-951E-A28C5E4F01EA}", "OpenInNotepad")),
        ("EditWithPaint", new("package", "Microsoft.Paint_8wekyb3d8bbwe", "{2430F218-B743-4FD6-97BF-5C76541B4AE9}", "EditInPaint")),
        ("EditWithPhotos", new("package", "Microsoft.Windows.Photos_8wekyb3d8bbwe", "{BFE0E2A4-C70C-4AD7-AC3D-10D1ECEBB5B4}", "AShellEdit")),
        ("OneDrive", new("package", "Microsoft.OneDriveSync_8wekyb3d8bbwe", "{1FA0E654-C9F2-4A1F-9800-B9A75D744B00}", "Command0")),
        ("OneDrive", new("package", "Microsoft.OneDriveSync_8wekyb3d8bbwe", "{1FA0E654-C9F2-4A1F-9800-B9A75D744B01}", "Command1")),
        ("OneDrive", new("package", "Microsoft.OneDriveSync_8wekyb3d8bbwe", "{1FA0E654-C9F2-4A1F-9800-B9A75D744B02}", "Command2")),
        ("OneDrive", new("package", "Microsoft.OneDriveSync_8wekyb3d8bbwe", "{1FA0E654-C9F2-4A1F-9800-B9A75D744B03}", "Command3")),
        ("OneDrive", new("package", "Microsoft.OneDriveSync_8wekyb3d8bbwe", "{1FA0E654-C9F2-4A1F-9800-B9A75D744B04}", "Command4")),
        ("OneDrive", new("package", "Microsoft.OneDriveSync_8wekyb3d8bbwe", "{1FA0E654-C9F2-4A1F-9800-B9A75D744B05}", "Command5")),
        ("OneDrive", new("extension", "*", " FileSyncEx", "{CB3D0F55-BC2C-4C1A-85ED-23ED75B5106B}")),
        ("Share", new("system", "Windows.ModernShare")),
        ("Share", new("system", "Windows.ModernShareFlyout")),
        ("Share", new("extension", "AllFilesystemObjects", "ModernSharing", "{e2bf9676-5f8f-435c-97eb-11607a5bedf7}")),
        ("SendToMyPhone", new("system", "Windows.SendToMyPhone")),
        ("OpenInTerminal", new("package", "Microsoft.WindowsTerminal_8wekyb3d8bbwe", "{9F156763-7844-4DC4-B2B1-901F640F5155}", "OpenTerminalHere")),
        ("RestorePreviousVersions", new("extension", "Drive", "{596AB062-B4D2-4215-9F74-E9109B0A8153}")),
        ("Defender", new("extension", "*", "EPP", "{09A47860-11B0-4DA5-AFA5-26D86198A780}")),
        ("AddToFavorites", new("verb", "*", "pintohomefile")),
        ("PinToQuickAccess", new("verb", "Folder", "pintohome")),
        ("PinToQuickAccess", new("verb", "Drive", "pintohome")),
        ("PinToStart", new("extension", "Folder", "PintoStartScreen", "{470C0EBD-5D73-4d58-9CED-E91E22E23282}")),
        ("PinToStart", new("extension", "exefile", "PintoStartScreen", "{470C0EBD-5D73-4d58-9CED-E91E22E23282}")),
        ("Spotlight", new("verb", "DesktopBackground", ".SpotlightLearnMore")),
        ("Spotlight", new("verb", "DesktopBackground", ".SpotlightNextImage")),
        ("BitLocker", new("verb", "Drive", "encrypt-bde")),
        ("BitLocker", new("verb", "Drive", "encrypt-bde-elev")),
        ("Print", new("verb", @"SystemFileAssociations\image", "print")),
        ("Print", new("verb", "txtfile", "print")),
        ("Print", new("verb", "batfile", "Print")),
        ("Print", new("verb", "cmdfile", "print")),
        ("Print", new("verb", "inifile", "print")),
        ("Print", new("verb", "inffile", "print")),
        ("Print", new("verb", "regfile", "print")),
        ("Print", new("verb", "htmlfile", "print")),
        ("Print", new("verb", "PBrush", "print")),
        ("Print", new("verb", "emffile", "print")),
        ("Print", new("verb", "wmffile", "print")),
        ("Print", new("verb", "rlefile", "print")),
        ("Print", new("verb", "svgfile", "print")),
        ("Print", new("verb", "JSFile", "Print")),
        ("Print", new("verb", "JSEFile", "Print")),
        ("Print", new("verb", "VBSFile", "Print")),
        ("Print", new("verb", "VBEFile", "Print")),
        ("Print", new("verb", "WSFFile", "Print")),
        ("Print", new("verb", "InternetShortcut", "print")),
        ("Print", new("verb", "xhtmlfile", "print")),
        ("Print", new("verb", "ttffile", "print")),
        ("Print", new("verb", "otffile", "print")),
        ("Print", new("verb", "ttcfile", "print")),
        ("Print", new("verb", "fonfile", "print")),
        ("Print", new("verb", "pfmfile", "print")),
        ("Print", new("verb of drops", "wdpfile", "print", "{60fd46de-f830-4894-a628-6fa81bc0190d}")),
        ("Print", new("verb of drops", @"SystemFileAssociations\.heic", "print", "{60fd46de-f830-4894-a628-6fa81bc0190d}")),
        ("Print", new("verb of drops", @"SystemFileAssociations\.jxl", "print", "{60fd46de-f830-4894-a628-6fa81bc0190d}")),
        ("Rotate", new("extension", @"SystemFileAssociations\.jpg", "ShellImagePreview", "{FFE2A43C-56B9-4bf5-9A79-CC6D4285608A}")),
        ("SetAsDesktopBackground", new("verb", @"SystemFileAssociations\.jpg", "setdesktopwallpaper")),
        ("ExtractAll", new("extension", "CompressedFolder", "{b8cdcb65-b1bf-4b42-9428-1dfdb7ee92af}")),
        ("ExtractAll", new("extension", "ArchiveFolder", "{EE07CEF5-3441-4CFB-870A-4002C724783A}")),
        ("AlwaysAvailableOffline", new("extension", "Folder", "Offline Files", "{474C98EE-CF3D-41f5-80E3-4AAB0AB04301}")),
        ("AlwaysAvailableOffline", new("extension", "AllFilesystemObjects", "{474C98EE-CF3D-41f5-80E3-4AAB0AB04301}")),
        ("Dropbox", new("package", "DropboxInc.Dropbox_xbfy0k16fey96", "{ABCDEF01-2222-3333-4444-555555555555}", "Anything")),
        ("Dropbox", new("extension", "*", "DropboxExt", "{ECD97DE5-3C8F-4ACB-AEEE-CCAB78F7711C}")),
        ("Dropbox", new("extension", "Directory", "DropboxExt", "{FB314ED9-A251-47B7-93E1-CDD82E34AF8B}")),
        ("GoogleDrive", new("extension", "Directory", "DriveFS 28 or later", "{ABCDEF01-2222-3333-4444-555555555555}")),
        ("GoogleDrive", new("extension", "*", "GDContextMenu", "{ABCDEF01-2222-3333-4444-555555555555}")),
        ("Acrobat", new("extension", "*", "Adobe.Acrobat.ContextMenu", "{A6595CD1-BF77-430A-A452-18696685F7C7}")),
        ("VisualStudio", new("verb", "Directory", "AnyCode")),
        ("VisualStudio", new("verb", @"Directory\Background", "AnyCode")),
        ("GitGui", new("verb", "Directory", "git_gui")),
        ("GitBash", new("verb", @"LibraryFolder\Background", "git_shell")),
        ("Vlc", new("verb", "Directory", "PlayWithVLC")),
        ("Vlc", new("verb", @"SystemFileAssociations\.mkv", "AddToPlaylistVLC")),
        ("MediaPlayerList", new("verb", @"SystemFileAssociations\Directory.Audio", "Enqueue", "{45597C98-80F6-4549-84FF-752CF55E2D29}")),
        ("NewBitmap", new("new", ".bmp", "Paint.Picture")),
        ("NewRichText", new("new", ".rtf", "Word.RTF.8")),
        ("NewZip", new("new", ".zip", "CompressedFolder")),
        ("NewAccess", new("new", ".accdb", "Access.Application.16")),
        ("NewAccess", new("new", ".mdb", "Access.MDBFile")),
        ("NewPublisher", new("new", ".pub", "Publisher.Document.16")),
        ("SendToMail", new("send to", "Mail Recipient.MAPIMail")),
        ("SendToFax", new("send to", "Fax Recipient.lnk")),
        ("SendToDocuments", new("send to", "Документи.mydocs")),
        ("SendToBluetooth", new("send to", "Bluetooth File Transfer.LNK")),
    ];

    /// <summary>What must not be taken for any of them: ids that lists of tips have wrong, what looks like one, and what people want to keep.</summary>
    public static IReadOnlyList<MenuFact> NotSuggested { get; } =
    [
        // The ids of a sample of Microsoft, which several apps have kept.
        new("package", "Sandboxie-Plus_abc", "{3282E233-C5D3-4533-9B25-44B8AAAFACFA}", "Command1"),
        new("package", "Sandboxie-Plus_abc", "{30DEEDF6-63EA-4042-A7D8-0A9E1B17BB99}", "Command2"),

        // The right class of somebody else, and classes that are misspelled or serve something else of the same app.
        new("package", "Somebody.Else_abc", "{CB3B0003-8088-4EDE-8769-8B354AB2FF8C}", "AskCopilot"),
        new("package", "Somebody.Else_abc", "{4A616E61-3BFE-4F5C-937F-B8602BF16679}", "AskM365Copilot"),
        new("package", "Microsoft.MicrosoftOfficeHub_8wekyb3d8bbwe", "{4A616E61-3BFE-4F5C-937F-B8602BF16679}", "AskCopilot"),
        new("package", "Clipchamp.Clipchamp_yxz26nhyzhsrt", "{8BCF599D-B158-450F-B4C2-430932F2AF2F}", "Other"),
        new("package", "Clipchamp.Clipchamp_yxz26nhyzhsrt", "{8AB635F8-9A67-4698-AB99-784AD929F512}", "Other"),
        new("package", "Microsoft.Paint_8wekyb3d8bbwe", "{2430F218-B743-4FD6-97BF-5C76541B4EC9}", "Other"),
        new("package", "Microsoft.WindowsNotepad_8wekyb3d8bbwe", "{CA6CC9F1-867A-481E-951E-A90C5E23F9C4}", "Other"),
        new("package", "Microsoft.Windows.Photos_8wekyb3d8bbwe", "{CD349BB6-A2BC-47ED-874F-7185ABA53BD4}", "Other"),
        new("package", "Microsoft.Windows.Photos_8wekyb3d8bbwe", "{6D85624F-305A-491D-8848-C1927AA0D790}", "Other"),
        new("package", "Microsoft.WindowsTerminal_8wekyb3d8bbwe", "{E12CFF52-A866-4C77-9A90-F570A7AA2C6B}", "Other"),
        new("package", "Baidu.NetDisk_abc", "{6D85624F-305A-491D-8848-C1927AA0D790}", "Other"),
        new("package", "Somebody.Else_abc", "{73961F92-4E9C-11EE-BE56-0242AC120002}", "Command1"),
        new("package", "Somebody.Else_abc", "{87672921-698C-4D6F-9C1D-E73BA88324F9}", "Command1"),
        new("package", "NotDropboxInc.Dropbox_xbfy0k16fey96", "{ABCDEF01-2222-3333-4444-555555555555}", "Command1"),
        new("extension", "*", "Defender", "{09A47860-11B0-4DA5-AF54-2EBE81909338}"),
        new("extension", "*", "Drive", "{EE15C2BD-CECB-49F8-A113-CA1BFC528F5B}"),
        new("extension", "*", "Drive", "{BB02B294-8425-42E5-983F-41A1FA970CD6}"),

        // The menu of everything inside the folder of OneDrive, and what Start pins with.
        new("package", "Microsoft.OneDriveSync_8wekyb3d8bbwe", "{5250E46F-BB09-D602-5891-F476DC89B700}", "Command0"),
        new("extension", "Launcher.ImmersiveApplication", "PintoStartScreen", "{470C0EBD-5D73-4d58-9CED-E91E22E23282}"),

        // The same key of another program, or in another place.
        new("verb", "Directory", "Enqueue"),
        new("verb", "Directory", "Enqueue", "{ABCDEF01-2222-3333-4444-555555555555}"),
        new("verb", "*", "3D Edit"),
        new("verb", "Word.Document.12", "print"),
        new("verb", "FoxitPhantomPDF.Document", "print"),
        new("verb", @"SystemFileAssociations\.heic", "print"),
        new("verb of drops", @"SystemFileAssociations\.heic", "print", "{ABCDEF01-2222-3333-4444-555555555555}"),
        new("verb of drops", @"SystemFileAssociations\.heic", "open", "{60fd46de-f830-4894-a628-6fa81bc0190d}"),
        new("verb", "Directory", "pintohomefile"),
        new("verb", "Directory", "ShareWithSkype"),
        new("verb", "*", "setdesktopwallpaper"),
        new("new", ".zip", "WinRAR.ZIP"),
        new("send to", "Documents.lnk"),
        new("send to", "Compressed (zipped) Folder.ZFSendToTarget"),
        new("send to", "Desktop (create shortcut).DeskLink"),

        // What comes when something is dragged with the right button. Nobody meets it by a right-click.
        new("extension of dragging", "Directory", "DropboxExt", "{ECD97DE5-3C8F-4ACB-AEEE-CCAB78F7711C}"),
        new("extension of dragging", "Directory", "DriveFS 28 or later", "{ABCDEF01-2222-3333-4444-555555555555}"),
        new("extension of dragging", "Folder", "Sharing", "{f81e9010-6ea4-11ce-a7ff-00aa003ca9f6}"),
        new("extension of dragging", "Directory", "7-Zip", "{23170F69-40C1-278A-1000-000100020000}"),

        // What people install or like.
        new("package", "Microsoft.PowerToys.PowerRenameContextMenu_8wekyb3d8bbwe", "{1861E28B-A1F0-4EF4-A1FE-4C8CA88E2174}", "PowerRenameCommand"),
        new("package", "Microsoft.PowerToys.FileLocksmithContextMenu_8wekyb3d8bbwe", "{AAF1E27D-4976-49C2-8895-AAFA743C0A7E}", "FileLocksmithCommand"),
        new("package", "Microsoft.PowerToys.ImageResizerContextMenu_8wekyb3d8bbwe", "{8F491918-259F-451A-950F-8C3EBF4864AF}", "ImageResizerCommand"),
        new("package", "Microsoft.PowerToys.NewPlusContextMenu_8wekyb3d8bbwe", "{69824FC6-4660-4A09-9E7C-48DA63C6CC0F}", "NewPlus"),
        new("extension", "AllFilesystemObjects", "PowerRenameExt", "{0440049F-D1DC-4E46-B27B-98393D79486B}"),
        new("extension", "AllFilesystemObjects", "FileLocksmithExt", "{84D68575-E186-46AD-B0CB-BAEB45EE29C0}"),
        new("extension", @"SystemFileAssociations\.png", "ImageResizer", "{51B4D7E5-7568-4234-B4BB-47FB3C016A69}"),
        new("package", "Microsoft.VSCode_8wekyb3d8bbwe", "{1C6DF0C0-192A-4451-BE36-6A59A86A692E}", "OpenWithCode"),
        new("package", "Microsoft.VSCode_8wekyb3d8bbwe", "{F5EA5883-1DA8-4A05-864A-D5DE2D2B2854}", "OpenWithCode"),
        new("verb", "*", "VSCode"),
        new("package", "NotepadPlusPlus_2247w0b46hfww", "{E6950302-61F0-4FEB-97DB-855E30D4A991}", "EditWithNotepadPlusPlus"),
        new("verb", "*", "ANotepad++64"),
        new("package", "WinRAR.ShellExtension_d9ma7nkbkv4rp", "{B41DB860-64E4-11D2-9906-E49FADC173CA}", "ATopItemWinRAR"),
        new("extension", "*", "7-Zip", "{23170F69-40C1-278A-1000-000100020000}"),
        new("package", "40174MouriNaruto.NanaZip_gnj4mf6z9tkrc", "{CAE3F1D4-7765-4D98-A060-52CD14D56EAB}", "NanaZip"),
        new("package", "40174MouriNaruto.NanaZip_gnj4mf6z9tkrc", "{469D94E9-6AF4-4395-B396-99B1308F8CE5}", "NanaZip"),
        new("extension", "AllFilesystemObjects", "CopyAsPathMenu", "{f3d06e7c-1e45-4a26-847e-f9fcdee59be0}"),
        new("extension", "AllFilesystemObjects", "SendTo", "{7BA4C740-9E81-11CF-99D3-00AA004AE837}"),
        new("new", ".gdoc", "GoogleDriveFS.gdoc"),
        new("new", ".gsheet", "GoogleDriveFS.gsheet"),
        new("new", ".gslides", "GoogleDriveFS.gslides"),

        // What Windows cannot do without.
        new("extension", "*", "Open With", "{09799AFB-AD67-11d1-ABCD-00C04FC30936}"),
        new("extension", @"Directory\Background", "New", "{D969A300-E7FF-11d0-A93B-00A0C90F2719}"),
        new("verb", "Folder", "explore"),
        new("verb", "Folder", "opennewwindow"),
        new("verb", "Folder", "opennewtab"),
        new("verb", "exefile", "runas"),
        new("verb", "Drive", "unlock-bde"),
        new("new", ".txt", "txtfile"),
        new("new", ".lnk", "lnkfile"),
    ];

    /// <summary>Registers it for the user, as an installer without the rights of an administrator would. Only Windows has its commands for all.</summary>
    public MenuFact PutInto(FakeSystem system)
    {
        switch (Kind)
        {
            case "package":
                system.WithPackage(
                    new InstalledPackage { FullName = $"{One}_{Two}", FamilyName = One, DisplayName = One },
                    $"""<Package><FileExplorerContextMenus><ItemType Type="*"><Verb Id="{Three}" Clsid="{Two}" /></ItemType></FileExplorerContextMenus></Package>""");
                break;
            case "extension":
                Visit(system);
                system.Registry.Add($@"{User}\{One}\shellex\ContextMenuHandlers\{Two}", ("", Three));
                break;
            case "extension of dragging":
                system.Registry.Add($@"{User}\{One}\shellex\DragDropHandlers\{Two}", ("", Three));
                break;
            case "verb of drops":
                Visit(system);
                system.Registry.Add($@"{User}\{One}\shell\{Two}\command", ("", @"C:\tool.exe")).Add($@"{User}\{One}\shell\{Two}\DropTarget", ("CLSID", Three));
                break;
            case "verb":
                Visit(system);
                system.Registry.Add($@"{User}\{One}\shell\{Two}\command", Three.Length > 0 ? ("DelegateExecute", Three) : ("", @"C:\tool.exe"));
                break;
            case "handler":
                Visit(system);
                system.Registry.Add($@"{User}\{One}\shell\{Two}", ("ExplorerCommandHandler", Three));
                break;
            case "drop alone":
                Visit(system);
                system.Registry.Add($@"{User}\{One}\shell\{Two}\DropTarget", ("CLSID", Three));
                break;
            case "system":
                system.Registry.Add($@"HKLM\{RegistryLocation.CommandStore}\{One}", ("ExplorerCommandHandler", One switch
                {
                    "Windows.ModernShare" => StoreScenes.ShareClass,
                    "Windows.ModernShareFlyout" => StoreScenes.ShareWithClass,
                    _ => StoreScenes.SendToMyPhoneClass,
                }));
                if (One is "Windows.ModernShare")
                    system.Registry.Add($@"HKLM\{StoreScenes.Sharing}", ("", StoreScenes.ShareClass)); // the store alone does not bring it
                break;
            case "actions":
                system.WithActions();
                break;
            case "new":
                system.Registry.Add($@"{User}\{One}", ("", Two)).Add($@"{User}\{Two}", ("", Two)).Add($@"{User}\{One}\ShellNew", ("NullFile", ""));
                break;
            case "send to":
                system.Files.Add($@"SendTo\{One}", FakeShortcuts.Text(@"C:\tool.exe"));
                break;
            default:
                throw new InvalidOperationException(Kind);
        }

        return this;
    }

    /// <summary>One extension makes Share of both menus.</summary>
    public int ItemCount => One is "Windows.ModernShare" ? 2 : 1;

    public override string ToString() => string.Join(" · ", new[] { Kind, One, Two, Three }.Where(text => text.Length > 0));

    /// <summary>Has files that Windows looks into the place for.</summary>
    private void Visit(FakeSystem system)
    {
        var name = One.Split('\\')[^1];
        if (name.StartsWith('.'))
            system.Registry.Add($@"{User}\{name}");
        else if (new MenuPlace(One) is { IsFileType: true } place && FileType.Of(place) is null && !place.IsKindOfFolder)
            system.WithFileType(ExtensionOf(One), program: One).Registry.Add($@"{User}\{ExtensionOf(One)}");

        static string ExtensionOf(string program) => $".{string.Concat(program.Where(char.IsLetter))}";
    }
}
