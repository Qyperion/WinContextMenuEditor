using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Changes;

/// <summary>Which of the two menus a right click opens for this user. Windows has no setting for it; what works is to take the
/// class of the modern menu away from Explorer, by an empty registration that comes before that of Windows.</summary>
public sealed class FirstMenu(IRegistry registry)
{
    private const string ModernMenuClass = "{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";

    // The modern menu that the user can arrange in Settings has a class of its own. Windows may switch it on at any time, so both are taken away.
    private const string ArrangedMenuClass = "{51668040-5e31-4023-bbe3-149163bd80f1}";

    private const string StartAllBack = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\StartAllBack";
    private const string StartAllBackSettings = @"Software\StartIsBack";

    /// <exception cref="UnauthorizedAccessException"/>
    public MenuKind Current => IsSetByStartAllBack || Registered is MenuKind.Classic ? MenuKind.Classic : MenuKind.Modern;

    /// <summary>True when StartAllBack opens the classic menu, whatever is registered. It does that until its option "Classic context
    /// menus" is turned off, so a setting that is not there counts as on.</summary>
    /// <exception cref="UnauthorizedAccessException"/>
    public bool IsSetByStartAllBack
    {
        get
        {
            if (!new[] { Hive.CurrentUser, Hive.LocalMachine }.Any(hive => registry.Read(new RegistryLocation(hive, StartAllBack)) is not null))
                return false;

            var settings = registry.Read(new RegistryLocation(Hive.CurrentUser, StartAllBackSettings))?.Values;
            return settings?.GetValueOrDefault("Disabled")?.Number is null or 0 && settings?.GetValueOrDefault("NoXAMLMenus")?.Number is not 0;
        }
    }

    /// <summary>The menu that is registered, whatever another program does.</summary>
    internal MenuKind Registered => IsTakenAway(registry, new ArrangedMenu(registry).IsLive ? ArrangedMenuClass : ModernMenuClass) ? MenuKind.Classic : MenuKind.Modern;

    /// <summary>True when somebody has had the classic menu open first in the way that was enough until Windows got the modern menu that can be arranged.
    /// That one opens instead.</summary>
    /// <exception cref="UnauthorizedAccessException"/>
    public bool IsClassicLost => IsTakenAway(registry, ModernMenuClass) && Registered is MenuKind.Modern && !IsSetByStartAllBack;

    /// <summary>True for the keys that decide on it, and for those that hold nothing else.</summary>
    internal static bool Decides(RegistryLocation key) =>
        new[] { ModernMenuClass, ArrangedMenuClass }.Select(ServerOf).Any(server => server == key || server.Parent == key);

    /// <summary>True for a write that has the modern menu open first again.</summary>
    internal static bool GivesBack(RegistryWrite write) => Decides(write.Key) && write is ValueWrite { After: null } or KeyWrite { After: null };

    /// <exception cref="UnauthorizedAccessException"/>
    public ChangePlan Open(MenuKind menu)
    {
        var writes = new WriteList(registry);
        foreach (var classId in new[] { ModernMenuClass, ArrangedMenuClass })
        {
            if (menu is MenuKind.Classic)
                writes.Set(ServerOf(classId), "", RegistryValue.OfText(""));
            else if (IsTakenAway(registry, classId))
                GiveBack(writes, ServerOf(classId));
        }

        return new ChangePlan(
            menu is MenuKind.Classic ? ChangeKind.OpenClassicMenuFirst : ChangeKind.OpenModernMenuFirst, Subject: "", Items: [], writes.Writes, AlsoAffected: []);
    }

    private static RegistryLocation ServerOf(string classId) =>
        new(Hive.CurrentUser, $@"{RegistryLocation.Classes}\CLSID\{classId}\InprocServer32");

    private static bool IsTakenAway(IRegistry registry, string classId) =>
        registry.Read(ServerOf(classId))?.Values.GetValueOrDefault("")?.Text is "";

    /// <summary>Removes the empty registration, but nothing else that may be there.</summary>
    private static void GiveBack(WriteList writes, RegistryLocation server)
    {
        writes.Set(server, "", value: null);
        foreach (var key in new[] { server, server.Parent }.OfType<RegistryLocation>())
        {
            if (RegistryTree.Read(writes.Registry, key)?.IsEmpty is true)
                writes.Delete(key);
        }
    }
}
