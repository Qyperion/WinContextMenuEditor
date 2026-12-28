using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Browsing;

/// <summary>Where Windows and the web tell more about an item.</summary>
public static class ItemLinks
{
    /// <summary>The list of installed apps, where one can be uninstalled.</summary>
    public static readonly Uri InstalledApps = new("ms-settings:appsfeatures");

    /// <summary>The page with the switches of the modern menu. Where Windows has no such menu it opens the first page of its settings.</summary>
    public static readonly Uri MenuSettings = new("ms-settings:personalization-contextmenu");

    /// <summary>The same page, at what it has for the commands of apps.</summary>
    public static readonly Uri AppExtensions = new("ms-settings:personalization-contextmenu-extensions");

    /// <summary>The page with a switch for each app that has actions for files.</summary>
    public static readonly Uri Actions = new("ms-settings:appactions");

    public static Uri SettingsOf(InstalledPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);

        return new Uri($"ms-settings:appsfeatures-app?{package.FamilyName}");
    }

    /// <returns>Null when the package did not come from the Store.</returns>
    public static Uri? StorePageOf(InstalledPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);

        return package.IsFromStore ? new Uri($"ms-windows-store://pdp/?PFN={package.FamilyName}") : null;
    }

    public static Uri SearchFor(MenuItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        // A name such as "EPP" finds anything but the item: the app and the subject keep the search where it belongs. It is the one others know it by, too.
        var named = item.KnownAs is null ? item.Name : $"{item.RegisteredName} {item.Name}";
        var app = item.Owner.Name is { } name && !named.Contains(name, StringComparison.OrdinalIgnoreCase) ? $" {name}" : "";
        return new Uri($"https://www.google.com/search?q={Uri.EscapeDataString($"{named}{app} context menu")}");
    }
}
