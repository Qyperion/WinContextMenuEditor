using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.AppMenus;

/// <summary>The apps whose settings are known. An app that keeps them for all users is not here: nothing of this goes through the
/// elevated helper.</summary>
public static class KnownAppMenus
{
    private const string SevenZipKey = @"Software\7-Zip\Options";
    private const string WinRarKey = @"Software\WinRAR\Setup";
    private const string BandizipKey = @"Software\Bandizip";

    // From the source of 7-Zip: ContextMenuFlags.h, ZipRegistry.cpp and ContextMenu.cpp. Without the value it shows everything.
    private static readonly AppMenu SevenZip = new(
        "7-Zip",
        "7-Zip File Manager > Tools > Options > 7-Zip",
        [new Guid("23170F69-40C1-278A-1000-000100020000")],
        Whole("Cascaded context menu", SevenZipKey, "CascadedMenu", missing: 1),
        [
            Flag("Open archive", 1u << 5),
            Flag("Open archive >", 1u << 6),
            Flag("Extract files...", 1u << 0),
            Flag("Extract Here", 1u << 1),
            Flag("Extract to <Folder>", 1u << 2),
            Flag("Test archive", 1u << 4),
            Flag("Add to archive...", 1u << 8),
            Flag("Compress and email...", 1u << 10),
            Flag("Add to <Archive>.7z", 1u << 9),
            Flag("Compress to <Archive>.7z and email", 1u << 11),
            Flag("Add to <Archive>.zip", 1u << 12),
            Flag("Compress to <Archive>.zip and email", 1u << 13),

            // One bit puts it into the submenu of 7-Zip and the other beside that; it is gone only without both.
            Flag("CRC SHA >", (1u << 30) | (1u << 31)),
        ]);

    // Seen in the menu that the extension of WinRAR 7.23 makes, with each of the values and without it. The single command it has in the
    // modern menu without a submenu is another choice: the first that Setup\TopMenuItems leaves on, and the last of them when none is.
    private static readonly AppMenu WinRar = new(
        "WinRAR",
        "WinRAR > Options > Settings > Integration",
        [new Guid("B41DB860-64E4-11D2-9906-E49FADC173CA"), new Guid("B41DB860-8EE4-11D2-9906-E49FADC173CA")],
        Whole("Cascaded context menus", WinRarKey, "CascadedMenu", missing: 0),
        [
            OfWinRar("Open with WinRAR (for usual archives)", "OpenArc"),
            OfWinRar("Open with WinRAR (for SFX archives)", "OpenSFX"),
            OfWinRar("Add to archive...", "AddTo"),
            OfWinRar("Add to <archive name>", "AddArc"),
            OfWinRar("Compress and email...", "EmailOpt"),
            OfWinRar("Compress to <archive name> and email", "EmailArc"),
            OfWinRar("Extract files...", "ExtrTo"),
            OfWinRar("Extract Here", "ExtrHere"),
            OfWinRar("Extract to <folder\\>", "Extr"),
            OfWinRar("Extract each archive to separate folder", "ExtrSep"),
            OfWinRar("Test archive", "Test", missing: 0),
            OfWinRar("Convert archive...", "Convert", missing: 0),
            OfWinRar("Drag and drop: display archiving items", "DragAdd"),
            OfWinRar("Drag and drop: display extraction items", "DragExtr"),
        ])
    {
        FilesInstead = ["WinRAR.ini", @"%APPDATA%\WinRAR\WinRAR.ini"],
        NeedsSubmenuInModernMenu = true,
    };

    // Seen in the menus that the extension of Bandizip 8.03 makes, with each of the values and without it; the names are those of its settings.
    // They write all of the values as soon as somebody presses OK there. With Shift the classic menu shows more than they say.
    private static readonly AppMenu Bandizip = new(
        "Bandizip",
        "Bandizip > Settings > Context Menu",
        [new Guid("5B69A6B4-393B-459C-8EBB-214237A9E7AC"), new Guid("0001DEAD-9BF7-4CFA-8A5C-DE8679340001"), new Guid("0001DEAD-9BF7-4CFA-8A5C-DE8679340002")],
        OfBandizip("Cascaded context menu", "shell_ShowSubmenu", missing: 0),
        [
            OfBandizip("Extract Here", "shell_ExtractHere", missing: 1),
            OfBandizip("Extract Here (Smart)", "shell_ExtractAuto", missing: 1),
            OfBandizip("Extract to \"Archive-Name\" folder", "shell_ExtractSub", missing: 1),
            OfBandizip("Extract Here and Delete", "shell_ExtractHere_Del", missing: 0),
            OfBandizip("Extract Here (Smart) and Delete", "shell_ExtractAuto_Del", missing: 0),
            OfBandizip("Extract to \"Archive-Name\" folder and Delete", "shell_ExtractSub_Del", missing: 0),
            OfBandizip("Extract to another folder...", "shell_ExtractDlg", missing: 1),
            OfBandizip("Extract as Administrator", "shell_ExtractAsAdmin", missing: 0),
            OfBandizip("Test Archive", "shell_TestArchive", missing: 0),

            // Without the value the modern menu has it and the classic one has not.
            OfBandizip("Open with Bandizip", "shell_OpenArchive", missing: null),
            OfBandizip("Preview Archive", "shell_Preview", missing: 0),
            OfBandizip("Compress to \"FileName.zip\"", "shell_ArchivingAsFileName", missing: 1),
            OfBandizip("Compress to \"FileName.zip\" and delete", "shell_ArchivingAndDel", missing: 0),
            OfBandizip("Compress to \"FileName.zip\" and email", "shell_ArchivingAndEmail", missing: 0),
            OfBandizip("Add to \"FileName.zip\"", "shell_AddtoZip", missing: 0),
            OfBandizip("Compress to \"FileName.zipx\"", "shell_ArchivingZipx", missing: 0),
            OfBandizip("Compress to \"FileName.exe\"", "shell_ArchivingExe", missing: 0),
            OfBandizip("Compress to \"FileName.tar\"", "shell_ArchivingTar", missing: 0),
            OfBandizip("Compress to \"FileName.tgz\"", "shell_ArchivingTgz", missing: 0),
            OfBandizip("Compress to \"FileName.lzh\"", "shell_ArchivingLzh", missing: 0),
            OfBandizip("Compress to \"FileName.iso\"", "shell_ArchivingIso", missing: 0),
            OfBandizip("Compress to \"FileName.7z\"", "shell_Archiving7z", missing: 1),
            OfBandizip("Compress to \"FileName.gz\"", "shell_ArchivingGZ", missing: 0),
            OfBandizip("Compress to \"FileName.xz\"", "shell_ArchivingXZ", missing: 0),
            OfBandizip("Compress to \"FileName.zpaq\"", "shell_ArchivingZPAQ", missing: 0),

            // These two are for several files at once, and what they do without a value was not seen.
            OfBandizip("Compress to each \"File/FolderName.zip\"", "shell_ArchivingEach", missing: null),
            OfBandizip("Compress to each \"File/FolderName.7z\"", "shell_ArchivingEach7z", missing: null),
            OfBandizip("Create an archive (Bandizip)", "shell_ArchivingPopup", missing: 1),
            OfBandizip("Compress as Administrator", "shell_ArchivingAsAdmin", missing: 0),
            OfBandizip("Compress to a custom filename", "shell_ArchivingDate", missing: 0),
            OfBandizip("Checksum information (CRC, SHA...)", "shell_ChecksumInfo", missing: 0),
            OfBandizip("New Folder", "shell_CreateNewFolder", missing: 1),
            OfBandizip("Launch Command Window", "shell_OpenCmd", missing: 0),
        ])
    {
        IsReadOnce = true,
        IsSubmenuInModernMenu = true,
    };

    // It is 2 where the driver sets it for the computer.
    private static readonly AppMenu Nvidia = new(
        "NVIDIA",
        "NVIDIA Control Panel > Desktop > Add Desktop Context Menu",
        [new Guid("3D1975AF-48C6-4F8E-A182-BE0E08FA86A9")],
        Submenu: null,
        [Whole("NVIDIA Control Panel", @"Software\NVIDIA Corporation\Global\NvCplApi\Policies", "ContextUIPolicy", missing: 2) with { On = 2 }]);

    public static IReadOnlyList<AppMenu> All { get; } = [SevenZip, WinRar, Bandizip, Nvidia];

    /// <returns>Null for an item of an app that has no such settings, or none that are known.</returns>
    public static AppMenu? Of(MenuItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return item is ShellExtension or PackagedItem && item.ClassOfCode is { } classId ? All.FirstOrDefault(menu => menu.Classes.Contains(classId)) : null;
    }

    /// <summary>True for a key whose values an extension that is in use does not read again.</summary>
    internal static bool AreReadOnce(RegistryLocation key) => All.Any(menu => menu.IsReadOnce && menu.Switches.Any(option => option.Location == key));

    /// <summary>The classes behind the extensions that go by a setting the writes change.</summary>
    public static IReadOnlyList<Guid> ClassesChangedBy(IReadOnlyList<ChangeWrite> writes) =>
    [
        .. All.Where(menu => writes.OfType<RegistryWrite>().Any(write => menu.Switches.Any(option => option.Location.Hive == write.Key.Hive && MenuKeys.IsAtOrIn(option.Location, write.Key))))
            .SelectMany(menu => menu.Classes),
    ];

    /// <summary>True for a write that turns a switch on or off, and leaves alone what else the number says.</summary>
    internal static bool IsSwitched(ValueWrite write) => All.SelectMany(menu => menu.Switches).Any(option =>
        option.Location == write.Key && string.Equals(option.Value, write.Name, StringComparison.OrdinalIgnoreCase) && option.Part == write.Part
        && option.Part.NumberOf(write.Before) is { } before && write.After is not null && option.Part.NumberOf(write.After) is { } after && after == option.Turned(before, option.IsOnIn(after)));

    private static AppSwitch Flag(string name, uint bits) => new(name, SevenZipKey, "ContextMenu", bits, bits, Missing: uint.MaxValue);

    private static AppSwitch OfWinRar(string name, string value, uint missing = 1) => Whole(name, $@"{WinRarKey}\MenuItems", value, missing);

    private static AppSwitch OfBandizip(string name, string value, uint? missing) => Whole(name, BandizipKey, value, missing);

    /// <summary>A number that says one thing only.</summary>
    private static AppSwitch Whole(string name, string key, string value, uint? missing) => new(name, key, value, uint.MaxValue, On: 1, missing);
}
