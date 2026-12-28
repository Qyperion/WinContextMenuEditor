using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.NewFiles;

/// <summary>The list Windows keeps of the items of "New". It puts it together anew, by the extensions in their order, when Explorer
/// starts and whenever a program tells that types of files have changed. An order of one's own lasts only while nobody may write to
/// the list; then no item comes or goes either, but for what is written to the list here.</summary>
/// <param name="Extensions">In the order of the submenu.</param>
/// <param name="IsKept">True when the list is locked.</param>
/// <param name="IsThere">False until Windows has made the list, when the submenu is opened for the first time. Until then there is nothing
/// to lock.</param>
public sealed record NewFileOrder(IReadOnlyList<string> Extensions, bool IsKept, bool IsThere = true)
{
    private const string List = "Classes";

    // Windows makes the list anew when it does not find this beside it.
    private const string Version = "~reserved~";

    private static readonly RegistryValue KnownVersion = new(RegistryValueType.Binary, [8, 0, 0, 0, 0, 0, 6, 0]);

    public static readonly RegistryLocation Key =
        new(Hive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Discardable\PostSetup\ShellNew");

    /// <exception cref="UnauthorizedAccessException"/>
    public static NewFileOrder Read(IRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);

        var key = registry.Read(Key);
        return new NewFileOrder(key?.Values.GetValueOrDefault(List)?.Texts ?? [], KeyLock.IsOn(registry.ReadRights(Key)), key is not null);
    }

    /// <summary>Has the items stay in this order.</summary>
    internal static void Keep(WriteList writes, IReadOnlyList<string> extensions)
    {
        if (writes.Registry.Read(Key) is not { } list)
            return;

        writes.SetRights(Key, KeyLock.Off(RightsIn(writes)));
        writes.Set(Key, List, RegistryValue.OfTexts(extensions));
        if (!list.Values.ContainsKey(Version))
            writes.Set(Key, Version, KnownVersion);
        writes.SetRights(Key, KeyLock.On(RightsIn(writes)));
    }

    /// <summary>Leaves the order to Windows again.</summary>
    internal static void LetGo(WriteList writes) => writes.SetRights(Key, KeyLock.Off(RightsIn(writes)));

    /// <summary>Takes away the lock of this app and no other.</summary>
    internal static void Release(WriteList writes) => writes.SetRights(Key, KeyLock.WithoutOwn(RightsIn(writes)));

    /// <summary>Tells a list that is kept of an item that comes or goes: nobody else can.</summary>
    internal static void Tell(WriteList writes, string extension, bool isShown)
    {
        var order = Read(writes.Registry);
        if (!order.IsKept || order.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase) == isShown)
            return;

        Keep(writes, isShown ? [.. order.Extensions, extension] : [.. order.Extensions.Where(other => !string.Equals(other, extension, StringComparison.OrdinalIgnoreCase))]);
    }

    private static string RightsIn(WriteList writes) => writes.Registry.ReadRights(Key) ?? "";
}
