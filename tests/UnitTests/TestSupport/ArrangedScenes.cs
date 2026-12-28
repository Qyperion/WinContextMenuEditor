using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.UnitTests.TestSupport;

/// <summary>The keys of the modern menu that the user can arrange, as Windows leaves them.</summary>
internal static class ArrangedScenes
{
    public const string Folder = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\ContextMenu";
    public const string User = $@"{Folder}\Preferences";
    public const string Protected = $@"{Folder}\Preferences2";
    public const string ForAll = @"HKLM\Software\Microsoft\Windows\CurrentVersion\Explorer\ContextMenu\Preferences";

    public const string Store = $@"HKLM\{RegistryLocation.CommandStore}";

    /// <summary>The family of the first app of <see cref="WithApps"/>.</summary>
    public const string Family = "Vendor.Tool_8wekyb3d8bbwe";
    public const string First = "{ABCDEF01-2222-3333-4444-000000000001}";
    public const string Second = "{ABCDEF01-2222-3333-4444-000000000002}";

    public const string OtherFamily = "Other.App_0123456789abc";
    public const string Third = "{ABCDEF01-2222-3333-4444-000000000003}";

    public const string OwnFamily = "WinContextMenuEditor_zbf2e7rmd6mea";

    /// <summary>What is installed with Windows, before anybody has seen the menu.</summary>
    public static FakeSystem Installed()
    {
        var system = new FakeSystem();
        system.Registry.Add(@"HKCU\Software\Classes").Add(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer");
        foreach (var (name, isOn) in new[]
        {
            ("ShowExtensions", 1), ("ShowMore", 0), ("DemoteTopBar", 0), ("CloudStorageActions", 1), ("MoveProperties", 0), ("ShowCustomizeMenu", 1),
            (@"verbs\sendto", 0), (@"verbs\print", 0), (@"verbs\link", 0), (@"verbs\copyaspath", 1), (@"verbs\rotate90", 0),
        })
        {
            system.Registry.Add($@"{ForAll}\{name}", ("DefaultEnabled", isOn));
        }

        return system;
    }

    /// <summary>The same once the menu has opened for the user.</summary>
    public static FakeSystem Live()
    {
        var system = Installed();
        system.Registry.Add($@"{Folder}\DefaultState\extensions").Add(User, ("CustomizeMenuTipSessionCount", 1));
        return system;
    }

    /// <summary>Windows has taken over the switches of commands and of extensions, as it does when it starts to protect them.</summary>
    public static FakeSystem Protect(this FakeSystem system)
    {
        foreach (var group in new[] { "verbs", "extensions" })
        {
            system.Registry.Add($@"{Protected}\{group}", ("IntegrityInitialized", 1));
            foreach (var name in system.Registry.Read(Key($@"{User}\{group}"))?.SubKeys ?? [])
            {
                if (system.Registry.Read(Key($@"{User}\{group}\{name}"))!.Values.TryGetValue("Enabled", out var value))
                    system.Registry.Add($@"{Protected}\{group}\{name}", ("Enabled", value), ("Enabled_Hash", "abc="));
            }
        }

        return system;
    }

    /// <summary>An app with two commands in the modern menu, and another one with a single one.</summary>
    public static FakeSystem WithApps(this FakeSystem system) => system
        .WithPackage(Package(Family, "Tool"), Manifest(("*", "One", First), ("Directory", "Two", Second)))
        .WithPackage(Package(OtherFamily, "Other"), Manifest(("*", "Three", Third)));

    public static FakeSystem WithOwnPackage(this FakeSystem system, string family = OwnFamily) =>
        system.WithPackage(Package(family, OwnPackage.Name), Manifest(("*", "Own", OwnPackage.Class.ToString("B"))));

    public static RegistryLocation Key(string path) => new(path.StartsWith("HKLM", StringComparison.Ordinal) ? Hive.LocalMachine : Hive.CurrentUser, path[5..]);

    public static RegistryValue? ValueOf(this FakeSystem system, string key, string name = "Enabled") => system.Registry.Read(Key(key))?.Values.GetValueOrDefault(name);

    private static InstalledPackage Package(string family, string name) => new() { FullName = $"{name}_1", FamilyName = family, DisplayName = name };

    private static string Manifest(params (string Type, string Id, string Class)[] verbs) =>
        $"""<Package><FileExplorerContextMenus>{string.Concat(verbs.Select(verb => $"""<ItemType Type="{verb.Type}"><Verb Id="{verb.Id}" Clsid="{verb.Class}" /></ItemType>"""))}</FileExplorerContextMenus><ComServer><SurrogateServer DisplayName="Tool">{string.Concat(verbs.Select(verb => $"""<Class Id="{verb.Class}" Path="menu.dll" DisplayName="{verb.Id}" />"""))}</SurrogateServer></ComServer></Package>""";
}
