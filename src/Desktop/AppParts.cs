using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Application.Removal;
using WinContextMenuEditor.Application.Settings;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.Infrastructure.Windows.Elevation;
using WinContextMenuEditor.Infrastructure.Windows.Looks;
using WinContextMenuEditor.Infrastructure.Windows.Watching;

namespace WinContextMenuEditor.Desktop;

/// <summary>What the app works with, whichever part of it runs: the menus of this user on this computer.</summary>
internal sealed class AppParts
{
    public AppParts()
    {
        Runner = new ChangeRunner(Registry, MenuFiles, new ChangeWriter(WindowsRegistryEditor.WithinRights, MenuFiles), Helper, Log, TimeProvider.System);
        Reader = NewReader();
        Samples = LookSamples.OfUser(Shortcuts);
        Apps = new StoreApps(new InstalledApps(), Packages, Files);
        Terminals = new TerminalProfiles(Files, Packages);
        Package = new OwnMenuPackage(RegisteredPackage, Registry, Runner, Privileges.AreRaised);

        OwnData = new OwnData(Reader, Registry, MenuFiles, Runner, Log, Seen, Settings, AppIcons, Package, Icon);
    }

    /// <summary>True for the edition for another processor than that of Windows, which runs it all the same.</summary>
    public static bool IsEmulated { get; } = RuntimeInformation.ProcessArchitecture != RuntimeInformation.OSArchitecture;

    public IRegistry Registry { get; } = new WindowsRegistry();

    public IMenuFilesEditor MenuFiles { get; } = Infrastructure.Windows.MenuFiles.OfUser;

    public IShortcuts Shortcuts { get; } = new Shortcuts();

    public ITextResources Texts { get; } = new TextResources();

    public IFiles Files { get; } = new WindowsFiles();

    public ISignatures Signatures { get; } = new Signatures();

    public IFileTypes Types { get; } = new FileTypes();

    public IPackages Packages { get; } = new UserPackages();

    private IWindowsFeatures Features { get; } = new WindowsFeatures();

    public IInstalledApps Apps { get; }

    public TerminalProfiles Terminals { get; }

    public IAppIcons AppIcons { get; } = Infrastructure.Windows.AppIcons.OfUser;

    public IShell Shell { get; } = new WindowsShell();

    public IStarter Starter { get; } = new Starter();

    /// <summary>What there is to be asked about and tried on, where the user has named nothing.</summary>
    public ILookSamples Samples { get; }

    public ILookPrograms LookPrograms { get; } = Infrastructure.Windows.Looks.LookPrograms.OfThisApp;

    public ElevatedWriter Helper { get; } = ElevatedWriter.OfThisApp;

    private IMenuPackage RegisteredPackage { get; } = MenuPackage.OfThisApp;

    public OwnMenuPackage Package { get; }

    public IWatchIcon Icon { get; } = WatchIcon.OfThisApp;

    public IToasts Toasts { get; } = Infrastructure.Windows.Watching.Toasts.OfThisApp;

    public Uninstaller Uninstaller { get; } = Uninstaller.OfThisApp;

    public IChangeLog Log { get; } = ChangeLogFolder.OfUser;

    public ISeenMenus Seen { get; } = SeenMenusFile.OfUser;

    public ISettingsStore Settings { get; } = SettingsFile.OfUser;

    public MenuCatalogReader Reader { get; }

    public AppMenuSettings AppMenus => new(Registry, Files);

    public ChangeRunner Runner { get; }

    public OwnData OwnData { get; }

    /// <summary>A look takes seconds, and nothing the window reads should wait for it, so it has a reader of its own. What that one knows of
    /// files and classes goes with it.</summary>
    public MenuNews NewNews() => new(NewReader(), Registry, MenuFiles, Log, Seen, TimeProvider.System);

    public MenuWatch NewWatch() => MenuWatch.OfUser();

    private MenuCatalogReader NewReader() => new(Registry, Texts, Files, Packages, Types, Features, MenuFiles, Shortcuts, PlainNames.All);
}
