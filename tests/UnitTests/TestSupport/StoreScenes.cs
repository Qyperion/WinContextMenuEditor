using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.UnitTests.TestSupport;

/// <summary>The commands that Windows itself has in the modern menu, registered as Windows does it: in its store of commands, and Share by an extension of the classic menu
/// too.</summary>
internal static class StoreScenes
{
    public const string Handler = "ExplorerCommandHandler";
    public const string Mark = "HideBasedOnVelocityId";
    public const int Hidden = 0x639bc8;

    public const string Share = $@"HKLM\{RegistryLocation.CommandStore}\Windows.ModernShare";
    public const string ShareWith = $@"HKLM\{RegistryLocation.CommandStore}\Windows.ModernShareFlyout";
    public const string SendToMyPhone = $@"HKLM\{RegistryLocation.CommandStore}\Windows.SendToMyPhone";

    // Windows writes them in either case.
    public const string ShareClass = "{e2bf9676-5f8f-435c-97eb-11607a5bedf7}";
    public const string ShareWithClass = "{9ad244df-e071-4b65-b741-2a4c5f52bf32}";
    public const string SendToMyPhoneClass = "{2F788D0F-1317-441B-86D2-4725301BD49D}";

    /// <summary>What brings Share into both menus.</summary>
    public const string Sharing = $@"{RegistryLocation.Classes}\AllFilesystemObjects\shellex\ContextMenuHandlers\ModernSharing";
    public const string SharingAside = $@"{RegistryLocation.Classes}\AllFilesystemObjects\shellex\-ContextMenuHandlers\ModernSharing";

    private const string Library = @"C:\Windows\System32\ntshrui.dll";

    /// <summary>Share, "Share with" and "Send to My Phone".</summary>
    public static FakeSystem WithStoreCommands(this FakeSystem system)
    {
        system.WithShare().WithText("@ntshrui.dll,-5200", "Share with").WithText("@ntshrui.dll,-5185", "Send to My &Phone").Registry
            .Add(ShareWith, (Handler, ShareWithClass)).Add($@"HKLM\{RegistryLocation.Classes}\CLSID\{ShareWithClass}\InprocServer32", ("", Library))
            .Add(SendToMyPhone, (Handler, SendToMyPhoneClass)).Add($@"HKLM\{RegistryLocation.Classes}\CLSID\{SendToMyPhoneClass}\InprocServer32", ("", Library));
        return system;
    }

    public static FakeSystem WithShare(this FakeSystem system)
    {
        system.WithFile(Library, new FileDetails("Microsoft® Windows® Operating System", "Microsoft Corporation", null)).WithText("@ntshrui.dll,-5168", "&Share").Registry
            .Add(Share, (Handler, ShareClass)).Add($@"HKLM\{Sharing}", ("", ShareClass)).Add($@"HKLM\{RegistryLocation.Classes}\CLSID\{ShareClass}\InprocServer32", ("", Library));
        return system;
    }

    public static RegistryLocation Key(string path) => new(path.StartsWith("HKLM", StringComparison.Ordinal) ? Hive.LocalMachine : Hive.CurrentUser, path[5..]);
}
