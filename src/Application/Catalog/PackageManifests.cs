using System.Xml;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

internal sealed class PackageManifests(IPackages packages, IReadOnlyList<(InstalledPackage Package, PackageManifest Manifest)> manifests)
{
    public IReadOnlyList<(InstalledPackage Package, PackageManifest Manifest)> All => manifests;

    /// <summary>False when Windows did not give the list.</summary>
    public bool AreListed { get; private init; } = true;

    /// <summary>False also when one of the packages could not be read: a class nobody knows may be its.</summary>
    public bool AreComplete { get; private init; } = true;

    public static PackageManifests Read(IPackages packages, ICollection<ReadProblem> gaps)
    {
        IReadOnlyList<InstalledPackage> installed;
        try
        {
            installed = packages.OfCurrentUser();
        }
        catch (IOException exception)
        {
            gaps.Add(new ReadProblem(ReadProblemKind.PackageUnreadable, exception.Message));
            return new PackageManifests(packages, []) { AreListed = false, AreComplete = false };
        }

        var manifests = new List<(InstalledPackage, PackageManifest)>(installed.Count);
        var areComplete = true;
        foreach (var package in installed)
        {
            try
            {
                // Without its files a package adds nothing to the menus either.
                using var stream = packages.OpenManifest(package);
                if (stream is not null)
                    manifests.Add((package, PackageManifest.Parse(stream)));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or XmlException or FormatException)
            {
                areComplete = false;
                gaps.Add(new ReadProblem(ReadProblemKind.PackageUnreadable, package.InstallPath is null ? package.FullName : $"{package.FullName}: {exception.Message}"));
            }
        }

        return new PackageManifests(packages, manifests) { AreComplete = areComplete };
    }

    /// <summary>A class of a package is not under <c>CLSID</c>, yet the classic menu may use it too.</summary>
    public ComClass? ClassOwner(Guid classId, FileOwners owners)
    {
        foreach (var (package, manifest) in manifests)
        {
            if (manifest.Classes.TryGetValue(classId, out var declared))
                return Describe(package, manifest, declared, owners);
        }

        return null;
    }

    public ComClass Describe(InstalledPackage package, PackageManifest manifest, PackageManifest.Class declared, FileOwners owners)
    {
        var file = declared.File is { } relative ? FileOf(package, relative, owners) : null;
        return new ComClass(
            // A text from the package's own resources would need the package's identity to load.
            declared.Name?.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase) is true ? null : declared.Name,
            new OwnerApp(package.DisplayName, package.Publisher, file?.App.File),
            file?.Description,
            IconOf(package, manifest) ?? (IconSource?)file?.Icon,
            file?.Problem,
            // It may be a program, and those run on any Windows that takes the package.
            file is null || declared.File!.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? LibraryFit.Fits : owners.FitOf(file));
    }

    /// <summary>Where Windows finds a text of the manifest: most often that is only the name of one among the resources of the package.</summary>
    /// <returns>The text itself when it is none of these.</returns>
    public static string ReferenceTo(InstalledPackage package, string text)
    {
        const string scheme = "ms-resource:";
        if (!text.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
            return text;

        // It may be a whole address, one without the name of the package, or no more than the last part of one.
        var path = text[scheme.Length..];
        var isWhole = path is ['/', '/', not '/', ..];
        path = path.TrimStart('/');
        return $"@{{{package.FullName}?{scheme}//{(isWhole ? "" : $"{package.FullName.Split('_')[0]}/")}{(isWhole || path.Contains('/', StringComparison.Ordinal) ? "" : "Resources/")}{path}}}";
    }

    /// <summary>The icon of the app comes before the logo of the package: that one is for the pages of the Store, and a package that
    /// is not there may have an empty picture in its place.</summary>
    /// <param name="app">One of the apps in the package; null for any.</param>
    public ImageIcon? IconOf(InstalledPackage package, PackageManifest manifest, string? app = null)
    {
        if ((app is null ? manifest.AppIcon : manifest.AppIcons.GetValueOrDefault(app)) is { } name && packages.FindPicture(package, name, isOnLight: false) is { } file)
        {
            var onLight = packages.FindPicture(package, name, isOnLight: true);
            return new ImageIcon(file, onLight == file ? null : onLight);
        }

        return package.LogoPath is { } logo ? new ImageIcon(logo) : null;
    }

    private static FileOwner? FileOf(InstalledPackage package, string relative, FileOwners owners)
    {
        var candidates = new[] { package.ContentPath, package.InstallPath }.OfType<string>()
            .Select(folder => owners.OfFile(Path.GetFullPath(Path.Combine(folder, relative)))).ToList();
        return candidates.Find(file => file.Problem is null) ?? candidates.FirstOrDefault();
    }
}
