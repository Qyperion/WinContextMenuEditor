using System.Globalization;
using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

using Windows.ApplicationModel;
using Windows.Management.Deployment;

namespace WinContextMenuEditor.Infrastructure.Windows;

public sealed class UserPackages : IPackages
{
    private const string CurrentUser = "";

    private const string OnLight = "altform-lightunplated";

    /// <summary>The size of an app's small icon at a scale of 100%.</summary>
    private const int SmallIconSize = 44;

    /// <summary>Enough for an icon of a list on a screen of any scale.</summary>
    private const int WantedSize = 48;

    public IReadOnlyList<InstalledPackage> OfCurrentUser()
    {
        try
        {
            return new PackageManager().FindPackagesForUserWithPackageTypes(CurrentUser, PackageTypes.Main | PackageTypes.Optional).Select(Describe).ToList();
        }
        catch (COMException exception)
        {
            throw new IOException(exception.Message, exception);
        }
    }

    public Stream? OpenManifest(InstalledPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);

        if (package.InstallPath is not { } folder)
            throw new DirectoryNotFoundException();

        var manifest = Path.Combine(folder, "AppxManifest.xml");
        try
        {
            return File.OpenRead(manifest);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException && Absence.IsGone(manifest, DriveFacts.Of))
        {
            return null;
        }
    }

    public string? FindPicture(InstalledPackage package, string name, bool isOnLight)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(name);

        if (package.InstallPath is not { } folder)
            return null;

        // The name may come from a file that anybody could have written, and lead elsewhere.
        var picture = Path.GetFullPath(Path.Combine(folder, name));
        if (!picture.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + '\\', StringComparison.OrdinalIgnoreCase))
            return null;

        try
        {
            return Directory.EnumerateFiles(Path.GetDirectoryName(picture) ?? folder, $"{Path.GetFileNameWithoutExtension(picture)}*{Path.GetExtension(picture)}")
                .Select(file => (File: file, Traits: Path.GetFileNameWithoutExtension(file)[Path.GetFileNameWithoutExtension(picture).Length..]))
                .Where(variant => variant.Traits is "" or ['.', ..] && !Has(variant.Traits, "contrast-") && (isOnLight || !Has(variant.Traits, OnLight)))
                .OrderBy(variant => Math.Abs(SizeOf(variant.Traits) - WantedSize))
                // Without a plate of the app's color under it, as icons are elsewhere in the menus.
                .ThenByDescending(variant => Has(variant.Traits, OnLight))
                .ThenByDescending(variant => Has(variant.Traits, "altform-unplated"))
                .Select(variant => variant.File)
                .FirstOrDefault();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        static bool Has(string traits, string trait) => traits.Contains(trait, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The size in pixels by what the name says after its first dot, such as <c>.targetsize-48</c> or <c>.scale-200</c>.</summary>
    private static int SizeOf(string traits)
    {
        foreach (var trait in traits.Split('.', '_'))
        {
            if (trait.Split('-') is not [var kind, var number] || !int.TryParse(number, CultureInfo.InvariantCulture, out var value))
                continue;

            if (string.Equals(kind, "targetsize", StringComparison.OrdinalIgnoreCase))
                return value;
            if (string.Equals(kind, "scale", StringComparison.OrdinalIgnoreCase))
                return SmallIconSize * value / 100;
        }

        return SmallIconSize;
    }

    private static InstalledPackage Describe(Package package)
    {
        var installPath = TextOf(() => package.InstalledPath);
        var contentPath = TextOf(() => package.EffectivePath);
        return new InstalledPackage
        {
            FullName = package.Id.FullName,
            FamilyName = package.Id.FamilyName,
            DisplayName = TextOf(() => package.DisplayName) ?? package.Id.Name,
            Publisher = TextOf(() => package.PublisherDisplayName),
            InstallPath = installPath,
            ContentPath = contentPath,
            LogoPath = LogoOf(TextOf(() => package.Logo.LocalPath), contentPath, installPath),
            IsFromStore = package.SignatureKind is PackageSignatureKind.Store,
        };
    }

    /// <summary>Windows looks for a logo only among the app's files, though a package that just gives an app its identity brings the
    /// logo along with its manifest.</summary>
    private static string? LogoOf(string? logo, string? contentPath, string? installPath)
    {
        if (logo is null || File.Exists(logo))
            return logo;

        if (contentPath is null || installPath is null)
            return null;

        var besideManifest = Path.Combine(installPath, Path.GetRelativePath(contentPath, logo));
        return File.Exists(besideManifest) ? besideManifest : null;
    }

    /// <summary>Of a damaged package any property may fail on its own; the rest still tell whose it is.</summary>
    private static string? TextOf(Func<string?> read)
    {
        try
        {
            return read() is { Length: > 0 } text ? text : null;
        }
        catch (Exception exception) when (exception is COMException or IOException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }
}
