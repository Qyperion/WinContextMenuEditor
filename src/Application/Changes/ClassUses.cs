namespace WinContextMenuEditor.Application.Changes;

/// <summary>What Windows has a class for beside its line in the menu. When the class is blocked, that is gone as well.</summary>
public enum ClassUse
{
    /// <summary>The tab "Sharing" in the properties of a folder.</summary>
    SharingTab,

    /// <summary>The tab "Previous Versions" in the properties.</summary>
    PreviousVersionsTab,

    /// <summary>Share in the other menu, and the button Share of Explorer.</summary>
    ModernShare,

    /// <summary>The old Photo Viewer shows and prints pictures with it.</summary>
    PhotoViewer,

    /// <summary>What is pinned to Start by Start itself.</summary>
    Start,

    /// <summary>The button of Explorer that copies a path.</summary>
    CopyPathButton,

    /// <summary>Whatever is added to Quick access and to the favorites, or taken away there.</summary>
    QuickAccess,

    /// <summary>The menu that cannot be arranged is not opened without it: files open the classic one then.</summary>
    ModernMenu,
}

/// <summary>The classes of Windows that do more than an item of a menu.</summary>
public static class ClassUses
{
    private static readonly Dictionary<Guid, ClassUse> Known = new()
    {
        [new("F81E9010-6EA4-11CE-A7FF-00AA003CA9F6")] = ClassUse.SharingTab,
        [new("596AB062-B4D2-4215-9F74-E9109B0A8153")] = ClassUse.PreviousVersionsTab,
        [new("E2BF9676-5F8F-435C-97EB-11607A5BEDF7")] = ClassUse.ModernShare,
        [new("FFE2A43C-56B9-4BF5-9A79-CC6D4285608A")] = ClassUse.PhotoViewer,
        [new("470C0EBD-5D73-4D58-9CED-E91E22E23282")] = ClassUse.Start,
        [new("F3D06E7C-1E45-4A26-847E-F9FCDEE59BE0")] = ClassUse.CopyPathButton,
        [new("B455F46E-E4AF-4035-B0A4-CF18D2F6F28E")] = ClassUse.QuickAccess,
        [new("2F788D0F-1317-441B-86D2-4725301BD49D")] = ClassUse.ModernMenu,
        [new("9AD244DF-E071-4B65-B741-2A4C5F52BF32")] = ClassUse.ModernMenu,
    };

    /// <returns>Null for a class that nothing more is known of.</returns>
    public static ClassUse? Of(Guid classId) => Known.TryGetValue(classId, out var use) ? use : null;

    /// <summary>True for a class whose loss nobody would bargain for: the app does not offer to block it. A copy may ask for it all the same.</summary>
    public static bool IsNeverBlocked(Guid classId) => Of(classId) is ClassUse.QuickAccess or ClassUse.ModernMenu;
}
