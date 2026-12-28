using Microsoft.Win32;

using System.Security.AccessControl;
using System.Security.Principal;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;

namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>Both hives inside one key of the test's own under <c>HKCU\Software</c>, removed at the end: tests write nowhere
/// else.</summary>
public sealed class TemporaryRegistry : IRegistryEditor, IDisposable
{
    private readonly WindowsRegistryEditor _registry;
    private readonly string _root = $@"Software\WinContextMenuEditor.Tests.{Guid.NewGuid():N}";
    private readonly List<string> _denied = [];

    public TemporaryRegistry()
        : this(WindowsRegistryEditor.WithinRights)
    {
    }

    private TemporaryRegistry(WindowsRegistryEditor registry) => _registry = registry;

    /// <summary>Writes the way the elevated helper does.</summary>
    /// <returns>Null when the tests run without administrator rights.</returns>
    public static TemporaryRegistry? PastRights() => WindowsRegistryEditor.PastRights() is { } registry ? new TemporaryRegistry(registry) : null;

    /// <summary>Everything in both hives: names, types, bytes, owners and rights.</summary>
    public string Snapshot => string.Join('\n', new[] { Hive.CurrentUser, Hive.LocalMachine }.SelectMany(hive =>
        Lines(hive.ToString(), RegistryTree.Read(_registry, new RegistryLocation(Hive.CurrentUser, $@"{_root}\{hive}")))));

    public void Write(RegistryLocation location, params (string Name, object Value, RegistryValueKind Kind)[] values)
    {
        using var key = Registry.CurrentUser.CreateSubKey(LocationOf(location).Path);
        foreach (var (name, value, kind) in values)
            key.SetValue(name, value, kind);
    }

    public void DenyReading(RegistryLocation location)
    {
        Write(location);
        _denied.Add(LocationOf(location).Path);
        ChangeReading(_denied[^1], security => security.AddAccessRule(NoReading));
    }

    public RegistryKeyContent? Read(RegistryLocation location) => _registry.Read(LocationOf(location));

    public string? ReadRights(RegistryLocation location) => _registry.ReadRights(LocationOf(location));

    public DateTimeOffset? WrittenAt(RegistryLocation location) => _registry.WrittenAt(LocationOf(location));

    public void SetValue(RegistryLocation key, string name, RegistryValue value) => _registry.SetValue(LocationOf(key), name, value);

    public void DeleteValue(RegistryLocation key, string name) => _registry.DeleteValue(LocationOf(key), name);

    public void CreateKey(RegistryLocation key, string? rights) => _registry.CreateKey(LocationOf(key), rights);

    public void SetRights(RegistryLocation key, string rights) => _registry.SetRights(LocationOf(key), rights);

    public void DeleteKey(RegistryLocation key) => _registry.DeleteKey(LocationOf(key));

    /// <summary>Where the key of a hive really lies.</summary>
    public RegistryLocation LocationOf(RegistryLocation location) => new(Hive.CurrentUser, $@"{_root}\{location.Hive}\{location.Path}");

    public void Dispose()
    {
        foreach (var path in _denied)
            ChangeReading(path, security => security.RemoveAccessRule(NoReading));

        // A key of another owner does not let this user delete it.
        var editor = WindowsRegistryEditor.PastRights() ?? WindowsRegistryEditor.WithinRights;
        Delete(new RegistryLocation(Hive.CurrentUser, _root));

        void Delete(RegistryLocation key)
        {
            foreach (var name in editor.Read(key)?.SubKeys ?? [])
                Delete(key.Child(name));
            if (editor.Read(key) is not null)
                editor.DeleteKey(key);
        }
    }

    private static IEnumerable<string> Lines(string path, RegistryTree? tree) => tree is null ? [] :
    [
        $"[{path}] {tree.Rights}",
        .. tree.Values.OrderBy(value => value.Name, StringComparer.Ordinal).Select(value => $"  {value.Name} = {value.Value.Type} {Convert.ToHexString(value.Value.Bytes)}"),
        .. tree.SubKeys.SelectMany(key => Lines($@"{path}\{key.Name}", key.Tree)),
    ];

    private static RegistryAccessRule NoReading =>
        new(WindowsIdentity.GetCurrent().User!, RegistryRights.QueryValues, AccessControlType.Deny); // null only for an anonymous user

    private static void ChangeReading(string path, Action<RegistrySecurity> change)
    {
        using var key = Registry.CurrentUser.OpenSubKey(path, RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryRights.ReadPermissions | RegistryRights.ChangePermissions)
            ?? throw new InvalidOperationException($"No key {path}.");
        var security = key.GetAccessControl(AccessControlSections.Access);
        change(security);
        key.SetAccessControl(security);
    }
}
