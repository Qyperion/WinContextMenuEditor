using System.Text.Json;

using WinContextMenuEditor.Application.Names;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>Finds the submenu "AI actions". Nothing in the registry tells of it, so it is told of only where all that is known of it says that it is there: Windows has the
/// program that knows the actions, and lets Explorer show them in the region this computer was set up for.</summary>
internal sealed class ActionsMenuReader(IRegistry registry, IFiles files, IWindowsFeatures features, PackageManifests manifests, ItemNames names)
{
    /// <summary>Windows leaves the submenu out where there are no actions once this is switched on.</summary>
    public const int HidesWhenEmpty = 59193521;

    /// <summary>What Windows itself calls it in English.</summary>
    private const string Name = "AI actions";

    private const string Family = "MicrosoftWindows.Client.CBS_cw5n1h2txyewy";
    private const string Program = "AppActions.exe";

    /// <summary>What is off or on by the region, as laws in some of them ask for.</summary>
    public const string Policies = @"%SystemRoot%\System32\IntegratedServicesRegionPolicySet.json";

    /// <summary>That of the actions in Explorer.</summary>
    private static readonly Guid Policy = new("F3A8C2D4-5B7E-4C9A-8F3D-1E2B3C4D5E6F");

    public static readonly RegistryLocation Region = new(Hive.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Control Panel\DeviceRegion");

    /// <summary>The submenu of the menu that the user cannot arrange. The other one does not have it.</summary>
    /// <returns>Null where it is not there for certain.</returns>
    public ActionsMenu? Read() => HasActions() && IsAllowedHere()
        ? names.Named(new ActionsMenu
        {
            Name = names.Of("Actions") ?? Name,
            Owner = new OwnerApp(OwnerApp.Windows, Publisher: null, File: null),
            Lock = features.IsOn(HidesWhenEmpty) ? ItemLock.UntilItsAppsAreOff : ItemLock.KeptByWindows,
        })
        : null;

    private bool HasActions() => manifests.All.Any(entry => string.Equals(entry.Package.FamilyName, Family, StringComparison.OrdinalIgnoreCase)
        && entry.Manifest.Classes.Values.Any(server => string.Equals(server.File, Program, StringComparison.OrdinalIgnoreCase)));

    private bool IsAllowedHere()
    {
        try
        {
            return registry.Read(Region)?.Values.GetValueOrDefault("DeviceRegion")?.Number is { } number && features.LettersOfRegion(number) is { } region
                && files.ReadSmall(Environment.ExpandEnvironmentVariables(Policies)) is { } policies && IsAllowed(policies, region);
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or JsonException)
        {
            return false;
        }
    }

    private static bool IsAllowed(byte[] policies, string region)
    {
        using var file = JsonDocument.Parse(policies);
        if (file.RootElement is not { ValueKind: JsonValueKind.Object } root || !root.TryGetProperty("policies", out var all) || all.ValueKind is not JsonValueKind.Array)
            return false;

        foreach (var policy in all.EnumerateArray())
        {
            if (Text(policy, "guid") is { } id && Guid.TryParse(id, out var found) && found == Policy)
                return IsAllowed(policy, region);
        }

        return false;
    }

    /// <summary>The policy has a state, and the regions where it is the other one. One with any other condition is not for this app to judge.</summary>
    private static bool IsAllowed(JsonElement policy, string region)
    {
        var isOn = Text(policy, "defaultState") switch { "enabled" => true, "disabled" => false, _ => (bool?)null };
        if (isOn is null || !policy.TryGetProperty("conditions", out var conditions))
            return isOn is true;
        if (conditions.ValueKind is not JsonValueKind.Object || conditions.EnumerateObject().ToList() is not [{ Name: "region", Value: { ValueKind: JsonValueKind.Object } regions }]
            || regions.EnumerateObject().ToList() is not [{ Name: var state, Value: { ValueKind: JsonValueKind.Array } named }] || state != (isOn is true ? "disabled" : "enabled"))
        {
            return false;
        }

        return isOn is true != named.EnumerateArray().Any(letters => letters.ValueKind is JsonValueKind.String && string.Equals(letters.GetString(), region, StringComparison.OrdinalIgnoreCase));
    }

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind is JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.String ? value.GetString() : null;
}
