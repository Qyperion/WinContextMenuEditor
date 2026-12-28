using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.AccessControl;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;

namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>What a user has who has never signed in: a copy of the hive and of the folders that Windows makes every new user from. The hive is
/// loaded for this process alone, and nobody else ever sees it.</summary>
/// <param name="ofMachine">Has the hive of the machine.</param>
internal sealed partial class NewProfile : IRegistryEditor, IDisposable
{
    private static readonly string Default = Path.Combine(Path.GetDirectoryName(Environment.GetEnvironmentVariable("PUBLIC"))!, "Default");

    private readonly string _root = Directory.CreateTempSubdirectory("WinContextMenuEditor.Tests.").FullName;
    private readonly IRegistryEditor _ofMachine;
    private readonly RegistryKey _hive;
    private readonly Dictionary<string, string> _rights = new(StringComparer.OrdinalIgnoreCase);

    public NewProfile(IRegistryEditor ofMachine)
    {
        _ofMachine = ofMachine;
        var file = Path.Combine(_root, "NTUSER.DAT");
        File.Copy(Path.Combine(Default, "NTUSER.DAT"), file);
        File.SetAttributes(file, FileAttributes.Normal);
        var error = RegLoadAppKeyW(file, out var hive, AllAccess, options: 0, reserved: 0);
        _hive = error == 0 ? RegistryKey.FromHandle(hive) : throw new Win32Exception(error);

        Files = FilesIn(Path.Combine(_root, "User"));
    }

    /// <summary>What Windows gives a new user in the folders of the menus, in a folder of the test's own.</summary>
    public static MenuFiles FilesIn(string root)
    {
        foreach (var folder in Enum.GetValues<MenuFolder>())
            Copy(DefaultFolder(folder), Path.Combine(root, folder.ToString()));
        return new MenuFiles(folder => Path.Combine(root, folder.ToString()), DefaultFolder);

        static string DefaultFolder(MenuFolder folder) =>
            Path.Combine(Default, "AppData", folder is MenuFolder.SendTo ? @"Roaming\Microsoft\Windows\SendTo" : @"Local\Microsoft\Windows\WinX");
    }

    /// <summary>Deletes a folder of a test whatever its files are marked with.</summary>
    public static void Delete(string root)
    {
        foreach (var entry in new DirectoryInfo(root).EnumerateFileSystemInfos("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.None }))
            entry.Attributes = FileAttributes.Normal;
        Directory.Delete(root, recursive: true);
    }

    /// <summary>False without administrator rights: Windows lets nobody else write to this hive.</summary>
    public static bool CanBeMade => Environment.IsPrivilegedProcess;

    public MenuFiles Files { get; }

    /// <summary>The number of changes to the registry that succeed before one fails.</summary>
    public int? FailsAfter { get; set; }

    public int ChangeCount { get; private set; }

    /// <summary>Every key, value, byte and right of the hive, and every file with its attributes.</summary>
    public string Snapshot => string.Join('\n', Lines("", _hive).Concat(_rights.Select(key => $"{key.Key} {key.Value}")).Concat(
        new DirectoryInfo(Path.Combine(_root, "User")).EnumerateFileSystemInfos("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.None }).OrderBy(entry => entry.FullName, StringComparer.Ordinal)
            .Select(entry => $"{entry.FullName[_root.Length..]} {entry.Attributes} {(entry is FileInfo ? Convert.ToHexString(File.ReadAllBytes(entry.FullName)) : "")}")));

    public RegistryKeyContent? Read(RegistryLocation location)
    {
        if (location.Hive is Hive.LocalMachine)
            return _ofMachine.Read(location);

        using var key = _hive.OpenSubKey(location.Path);
        return key is null ? null : new RegistryKeyContent(key.GetSubKeyNames(), ValuesOf(key));
    }

    public string? ReadRights(RegistryLocation location)
    {
        if (location.Hive is Hive.LocalMachine)
            return _ofMachine.ReadRights(location);

        using var key = _hive.OpenSubKey(location.Path);
        return key is null ? null : _rights.GetValueOrDefault(location.Path) ?? RightsOf(key);
    }

    /// <summary>No test asks for it here.</summary>
    public DateTimeOffset? WrittenAt(RegistryLocation location) => null;

    public void SetValue(RegistryLocation key, string name, RegistryValue value) => Change(key, RegistryRights.SetValue, editor => editor.SetValue(key, name, value), opened =>
        Check(RegSetValueExW(opened.Handle, name, 0, (uint)value.Type, value.Bytes, (uint)value.Bytes.Length)));

    public void DeleteValue(RegistryLocation key, string name) => Change(key, RegistryRights.SetValue, editor => editor.DeleteValue(key, name), opened => opened.DeleteValue(name));

    public void CreateKey(RegistryLocation key, string? rights) => Change(key.Parent!, RegistryRights.CreateSubKey, editor => editor.CreateKey(key, rights), parent =>
    {
        parent.CreateSubKey(key.Name).Dispose();
        if (rights is not null)
            _rights[key.Path] = rights;
    });

    /// <remarks>Windows gives all keys of such a hive the same rights and lets nobody change them, so others are only remembered. What a lock
    /// does is seen in a real key: see <see cref="Windows.NewFileTests"/>.</remarks>
    public void SetRights(RegistryLocation key, string rights) => Change(key, RegistryRights.ReadKey, editor => editor.SetRights(key, rights), _ => _rights[key.Path] = rights);

    public void DeleteKey(RegistryLocation key) => Change(key.Parent!, RegistryRights.CreateSubKey, editor => editor.DeleteKey(key), parent =>
    {
        parent.DeleteSubKey(key.Name);
        _rights.Remove(key.Path);
    });

    /// <summary>Takes away what a test has made of Windows' own.</summary>
    public void DeleteTree(RegistryLocation key)
    {
        _hive.DeleteSubKeyTree(key.Path);
        _rights.Clear();
    }

    public void Dispose()
    {
        _hive.Dispose();

        // The hive is unloaded with the last handle, which .NET may not have closed yet.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        Delete(_root);
    }

    private static void Copy(string from, string to)
    {
        var made = Directory.CreateDirectory(to);
        foreach (var file in new DirectoryInfo(from).EnumerateFiles("*", new EnumerationOptions { AttributesToSkip = FileAttributes.None }))
        {
            var attributes = file.Attributes;
            file.CopyTo(Path.Combine(to, file.Name));
            File.SetAttributes(Path.Combine(to, file.Name), attributes);
        }

        foreach (var folder in new DirectoryInfo(from).EnumerateDirectories("*", new EnumerationOptions { AttributesToSkip = FileAttributes.None }))
            Copy(folder.FullName, Path.Combine(to, folder.Name));
        made.Attributes = File.GetAttributes(from);
    }

    /// <param name="rights">What the change takes. The lock of a key keeps its own user from setting values as well, but not from its rights.</param>
    private void Change(RegistryLocation key, RegistryRights rights, Action<IRegistryEditor> ofMachine, Action<RegistryKey> ofUser)
    {
        ChangeCount++;
        if (FailsAfter is { } count && ChangeCount == count + 1)
            throw new UnauthorizedAccessException("Access is denied.");

        if (key.Hive is Hive.LocalMachine)
        {
            ofMachine(_ofMachine);
            return;
        }

        using var opened = _hive.OpenSubKey(key.Path, RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryRights.ReadKey | rights) ?? throw new IOException($"There is no key {key}.");
        ofUser(opened);
    }



    private static string RightsOf(RegistryKey key) => key.GetAccessControl(AccessControlSections.Access).GetSecurityDescriptorSddlForm(AccessControlSections.Access);

    private static Dictionary<string, RegistryValue> ValuesOf(RegistryKey key) => key.GetValueNames().ToDictionary(name => name, name =>
    {
        var length = 0u;
        Check(RegQueryValueExW(key.Handle, name, 0, out var type, null, ref length));
        var bytes = new byte[length];
        Check(RegQueryValueExW(key.Handle, name, 0, out type, bytes, ref length));
        return new RegistryValue((RegistryValueType)type, bytes);
    }, StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<string> Lines(string path, RegistryKey key) =>
    [
        $"[{path}] {RightsOf(key)}",
        .. ValuesOf(key).OrderBy(value => value.Key, StringComparer.Ordinal).Select(value => $"  {value.Key} = {value.Value.Type} {Convert.ToHexString(value.Value.Bytes)}"),
        .. key.GetSubKeyNames().SelectMany(name =>
        {
            using var inner = key.OpenSubKey(name)!;
            return Lines($@"{path}\{name}", inner).ToList();
        }),
    ];

    private static void Check(int error)
    {
        if (error != 0)
            throw new IOException(new Win32Exception(error).Message);
    }

    private const uint AllAccess = 0xF003F;

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RegLoadAppKeyW(string file, out SafeRegistryHandle key, uint access, uint options, uint reserved);

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RegSetValueExW(SafeRegistryHandle key, string name, uint reserved, uint type, byte[] data, uint length);

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RegQueryValueExW(SafeRegistryHandle key, string name, nint reserved, out uint type, byte[]? data, ref uint length);
}
