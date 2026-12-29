using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

using System.Runtime.InteropServices;
using System.Security;
using System.Security.AccessControl;

using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Domain;

using Windows.ApplicationModel;

namespace WinContextMenuEditor.Infrastructure.Windows.Watching;

/// <summary>Has Windows tell of changes in the keys and the folders of the menus, and of packages that come and go.</summary>
/// <remarks>Explorer writes under the classes of the user each time a folder is opened, so these are watched one by one and that part is
/// left out; those of the computer are watched as a whole.</remarks>
/// <param name="keyOf">Where a key really lies: a test has them in a place of its own.</param>
/// <param name="folderOf">The folder of each menu that is made of files.</param>
public sealed partial class MenuWatch(Func<RegistryLocation, RegistryLocation> keyOf, Func<MenuFolder, string> folderOf, bool hasPackages) : IMenuWatch, IDisposable
{
    private const uint Names = 0x1; // REG_NOTIFY_CHANGE_NAME
    private const uint Values = 0x4; // REG_NOTIFY_CHANGE_LAST_SET
    private const uint WithoutThread = 0x10000000; // REG_NOTIFY_THREAD_AGNOSTIC

    /// <summary>What lies among the classes and has no items of a menu in it.</summary>
    private static readonly HashSet<string> Unrelated = new(StringComparer.OrdinalIgnoreCase)
    {
        "Local Settings", "ActivatableClasses", "AppID", "AppUserModelId", "Extensions", "Installer", "Interface", "PackagedCom", "TypeLib", "Wow6432Node", "WowAA32Node",
    };

    /// <summary>An installer writes thousands of things, and one word of it is enough for a while.</summary>
    private static readonly TimeSpan Breath = TimeSpan.FromMilliseconds(300);

    private readonly AutoResetEvent _changed = new(initialState: false);
    private readonly AutoResetEvent _woken = new(initialState: false);
    private readonly List<RegistryKey> _keys = [];
    private readonly List<FileSystemWatcher> _folders = [];

    private PackageCatalog? _packages;
    private bool _isWatching;

    /// <summary>Watches the menus of the user who runs the app.</summary>
    public static MenuWatch OfUser() => new(key => key, MenuFiles.FolderOfUser, hasPackages: true);

    public WatchSignal Wait(TimeSpan? time)
    {
        // Windows tells once of each key, so after a change everything is watched anew. Whoever is told looks only when it was quiet for
        // a while, and by then nothing is missed.
        if (!_isWatching)
            Watch();

        switch (WaitHandle.WaitAny([_woken, _changed], time ?? Timeout.InfiniteTimeSpan))
        {
            case 0:
                return WatchSignal.Woken;
            case 1:
                _isWatching = false;
                Thread.Sleep(Breath);
                return WatchSignal.Changed;
            default:
                return WatchSignal.TimeIsOver;
        }
    }

    public void Wake() => _woken.Set();

    /// <summary>Watches for whoever does not wait: what is there now is read next.</summary>
    public void Begin() => Watch();

    /// <summary>True once something has changed since <see cref="Begin"/>. It takes no time.</summary>
    public bool HasChanged => _changed.WaitOne(TimeSpan.Zero) && _changed.Set();

    public void Dispose()
    {
        if (_packages is { } packages)
        {
            packages.PackageInstalling -= OnInstalling;
            packages.PackageUpdating -= OnUpdating;
            packages.PackageUninstalling -= OnUninstalling;
            packages.PackageStatusChanged -= OnStatusChanged;
        }

        Close();
        _changed.Dispose();
        _woken.Dispose();
    }

    private void Watch()
    {
        // To let go of a key is a sign too, but one of nothing.
        Close();
        _changed.Reset();

        var classes = new RegistryLocation(Hive.CurrentUser, RegistryLocation.Classes);
        Watch(classes, hasSubKeys: false);
        foreach (var name in SubKeysOf(classes).Where(name => !Unrelated.Contains(name)))
            Watch(classes.Child(name), hasSubKeys: true);
        Watch(classes.In(Hive.LocalMachine), hasSubKeys: true);
        foreach (var hive in new[] { Hive.CurrentUser, Hive.LocalMachine })
            Watch(new RegistryLocation(hive, RegistryLocation.BlockedClasses), hasSubKeys: false);
        Watch(new RegistryLocation(Hive.LocalMachine, RegistryLocation.CommandStore), hasSubKeys: true);

        foreach (var folder in Enum.GetValues<MenuFolder>())
            Watch(folder);
        WatchPackages();
        _isWatching = true;
    }

    private void Watch(RegistryLocation key, bool hasSubKeys)
    {
        if (Open(key) is { } opened)
        {
            _keys.Add(opened);

            // What cannot be watched is seen with the next look.
            _ = RegNotifyChangeKeyValue(opened.Handle, hasSubKeys, Names | Values | WithoutThread, _changed.SafeWaitHandle, isAsynchronous: true);
            return;
        }

        // It is noticed when it is made.
        for (var above = key.Parent; above is not null; above = above.Parent)
        {
            if (Open(above) is not { } there)
                continue;

            _keys.Add(there);
            _ = RegNotifyChangeKeyValue(there.Handle, hasSubKeys: false, Names | WithoutThread, _changed.SafeWaitHandle, isAsynchronous: true);
            return;
        }
    }

    private void Watch(MenuFolder folder)
    {
        if (!Directory.Exists(folderOf(folder)))
            return;

        try
        {
            var watcher = new FileSystemWatcher(folderOf(folder))
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Attributes,
            };
            watcher.Created += OnFile;
            watcher.Changed += OnFile;
            watcher.Deleted += OnFile;
            watcher.Renamed += OnFile;
            watcher.Error += (_, _) => _changed.Set();
            watcher.EnableRaisingEvents = true;
            _folders.Add(watcher);
        }
        catch (Exception exception) when (exception is IOException or ArgumentException)
        {
            // It is gone in this moment. It is tried again after the next change.
        }

        void OnFile(object sender, FileSystemEventArgs e) => _changed.Set();
    }

    private void WatchPackages()
    {
        if (!hasPackages || _packages is not null)
            return;

        try
        {
            var packages = PackageCatalog.OpenForCurrentUser();
            packages.PackageInstalling += OnInstalling;
            packages.PackageUpdating += OnUpdating;
            packages.PackageUninstalling += OnUninstalling;
            packages.PackageStatusChanged += OnStatusChanged;
            _packages = packages;
        }
        catch (Exception exception) when (exception is COMException or UnauthorizedAccessException or InvalidOperationException)
        {
            // The service is off. What packages add is seen with the next look.
        }
    }

    private void OnInstalling(PackageCatalog sender, PackageInstallingEventArgs e) => SetIf(e.IsComplete);

    private void OnUpdating(PackageCatalog sender, PackageUpdatingEventArgs e) => SetIf(e.IsComplete);

    private void OnUninstalling(PackageCatalog sender, PackageUninstallingEventArgs e) => SetIf(e.IsComplete);

    private void OnStatusChanged(PackageCatalog sender, PackageStatusChangedEventArgs e) => _changed.Set();

    private void SetIf(bool isComplete)
    {
        if (isComplete)
            _changed.Set();
    }

    /// <summary>Lets go of the keys and the folders. A folder too may be another one by now under the same name.</summary>
    private void Close()
    {
        foreach (var key in _keys)
            key.Dispose();
        foreach (var folder in _folders)
            folder.Dispose();
        _keys.Clear();
        _folders.Clear();
    }

    private IReadOnlyList<string> SubKeysOf(RegistryLocation key)
    {
        try
        {
            using var hive = HiveOf(keyOf(key));
            using var opened = hive.OpenSubKey(keyOf(key).Path);
            return opened?.GetSubKeyNames() ?? [];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            return [];
        }
    }

    private RegistryKey? Open(RegistryLocation key)
    {
        try
        {
            using var hive = HiveOf(keyOf(key));
            return hive.OpenSubKey(keyOf(key).Path, RegistryRights.Notify);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }
    }

    private static RegistryKey HiveOf(RegistryLocation key) =>
        RegistryKey.OpenBaseKey(key.Hive is Hive.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, RegistryView.Registry64);

    [LibraryImport("advapi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RegNotifyChangeKeyValue(
        SafeRegistryHandle key, [MarshalAs(UnmanagedType.Bool)] bool hasSubKeys, uint filter, SafeWaitHandle changed, [MarshalAs(UnmanagedType.Bool)] bool isAsynchronous);
}
