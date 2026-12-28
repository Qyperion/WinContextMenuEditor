using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Application.Commands;

/// <summary>The installed apps, those of the Store as programs where they can be started so: then they get the path of what was clicked like any other.</summary>
public sealed class StoreApps(IInstalledApps apps, IPackages packages, IFiles files) : IInstalledApps
{
    // Windows keeps the names of each package in a folder of its own as well, where no other app can take them away.
    private const string Names = @"%LOCALAPPDATA%\Microsoft\WindowsApps\";

    public IReadOnlyList<InstalledApp> OfCurrentUser()
    {
        var found = apps.OfCurrentUser();
        var manifests = PackageManifests.Read(packages, gaps: []);
        var ofFamily = manifests.All.ToLookup(entry => entry.Package.FamilyName, StringComparer.OrdinalIgnoreCase);
        return [.. found.Select(app => app.Program.StartsWith(InstalledApp.ById, StringComparison.OrdinalIgnoreCase) && app.Program[InstalledApp.ById.Length..].Split('!') is [var family, var id] ? OfPackage(app, family, id) : app)];

        InstalledApp OfPackage(InstalledApp app, string family, string id)
        {
            if (ofFamily[family].FirstOrDefault() is not { Manifest: { } manifest, Package: var package })
                return app;

            var picture = manifests.IconOf(package, manifest, id) is { } image ? new AppPicture($"{family}!{id}", image) : null;

            // The user can turn a name off in the settings of Windows. Then the file is gone.
            return manifest.Aliases.GetValueOrDefault(id) is { } name && $@"{Names}{family}\{name}" is var program && files.Find(program) is not null
                ? app with { Program = program, IsStoreProgram = true, Picture = picture }
                : app with { Picture = picture };
        }
    }
}
