using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Application.ModernMenu;

/// <summary>The package for the modern menu that a copy of the app brings.</summary>
/// <param name="Publisher">As its manifest has it. In a signed package it is the subject of the certificate.</param>
/// <param name="IsForOtherProcessor">True for that of an edition Windows only emulates. It would take the package, and show nothing of it.</param>
public sealed record IncludedPackage(Version Version, string Publisher, bool IsSigned, bool IsForOtherProcessor = false);

/// <summary>The package Windows has for the user now.</summary>
/// <param name="Version">Its last number may be higher than that of the app: see <see cref="PackageVersions.Next"/>.</param>
/// <param name="IsSigned">False for one that is there only by way of developer mode.</param>
/// <param name="HasLibrary">False when its files are gone or for another processor. Windows does not notice, and shows nothing.</param>
/// <param name="HasSameLibrary">True when it is the very package the app brings. Of a signed one nobody has to know: two of the same version
/// are the same.</param>
public sealed record InstalledMenuPackage(Version Version, string Publisher, bool IsSigned, bool HasLibrary, bool HasSameLibrary);

public static class PackageVersions
{
    /// <summary>Compares what is there with what the app brings.</summary>
    /// <param name="included">Null when this copy of the app was built without one.</param>
    /// <param name="installed">Null when there is none.</param>
    public static MenuPackageState Compare(IncludedPackage? included, InstalledMenuPackage? installed, bool isDeveloperModeOn)
    {
        var works = installed is { HasLibrary: true };
        if (included is null)
            return works ? MenuPackageState.Registered : MenuPackageState.NotIncluded;

        // The right edition may be on this computer too, and its package is not to be spoiled.
        if (included.IsForOtherProcessor)
            return works ? MenuPackageState.Registered : MenuPackageState.ForOtherProcessor;

        // A newer version of the app was here. What it wrote is for its own library.
        if (works && ReleaseOf(installed!.Version) > ReleaseOf(included.Version))
            return MenuPackageState.Registered;

        var toReplace = installed is null ? MenuPackageState.NotRegistered : works ? MenuPackageState.Outdated : MenuPackageState.Stale;
        if (included.IsSigned)
            return works && installed!.IsSigned && installed.Version == included.Version && string.Equals(installed.Publisher, included.Publisher, StringComparison.Ordinal) ? MenuPackageState.Registered : toReplace;

        // A signed one is not given up for loose files of the same version: it needs no developer mode.
        if (works && (installed!.HasSameLibrary || (installed.IsSigned && installed.Version == included.Version)))
            return MenuPackageState.Registered;

        // An older one goes on to work, so that developer mode was turned off since is no matter.
        return isDeveloperModeOn ? toReplace : works ? MenuPackageState.Registered : MenuPackageState.NeedsDeveloperMode;
    }

    /// <summary>The version to give loose files, so that Windows puts them in the place of those it has. For one it has already it takes no others, and two
    /// builds of the app may share a version. The app itself leaves the last number at zero.</summary>
    /// <param name="registered">Those Windows has now.</param>
    public static Version Next(Version included, IEnumerable<Version> registered)
    {
        ArgumentNullException.ThrowIfNull(included);

        var last = registered.Where(version => ReleaseOf(version) == ReleaseOf(included)).Select(version => version.Revision).DefaultIfEmpty(-1).Max();
        return new Version(included.Major, included.Minor, included.Build, last < ushort.MaxValue ? last + 1 : 0);
    }

    private static Version ReleaseOf(Version version) => new(version.Major, version.Minor, version.Build);
}
