using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.UnitTests.TestSupport;

/// <summary>Items of the menus with only what a test says of them.</summary>
internal static class TestItems
{
    public static ShellVerb Verb(string name, MenuPlace? place = null, string? app = "Tool", string? command = null, bool isOff = false)
    {
        var at = place ?? MenuPlace.AllFiles;
        var key = new RegistryLocation(Hive.LocalMachine, $@"{RegistryLocation.Classes}\{at.ClassKey}\shell\{name}");
        return new ShellVerb
        {
            Name = name,
            Owner = new OwnerApp(app, Publisher: null, File: null),
            Place = at,
            Key = key,
            Command = command,
            DisableMarks = isOff ? [new DisableMark(DisableMarkKind.LegacyDisable, key, "LegacyDisable")] : [],
        };
    }

    public static PackagedCommand Packaged(string name, string app = "Tool", bool isFromStore = false, params IEnumerable<MenuPlace> places) => new()
    {
        Name = name,
        Owner = new OwnerApp(app, "Tool Makers", @"C:\Tools\menu.dll"),
        ClassId = Guid.Parse("{ABCDEF01-2222-3333-4444-555555555555}"),
        Package = new InstalledPackage
        {
            FullName = "Vendor.Tool_1.0.0.0_x64__abc",
            FamilyName = "Vendor.Tool_abc",
            DisplayName = app,
            IsFromStore = isFromStore,
        },
        Verbs = [.. places.Select(place => new PackagedVerb(place, "OpenTool"))],
    };
}
