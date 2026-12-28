using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.SystemAccess;

public interface IPackages
{
    /// <exception cref="IOException">Windows did not give the list.</exception>
    IReadOnlyList<InstalledPackage> OfCurrentUser();

    /// <returns>Null when it is certainly not there any more: Windows itself gives new users a package without its files.</returns>
    /// <exception cref="IOException">The package has no readable manifest.</exception>
    /// <exception cref="UnauthorizedAccessException">This user may not read the manifest.</exception>
    Stream? OpenManifest(InstalledPackage package);

    /// <summary>Finds a picture by the name the manifest gives it. The package keeps it under longer names, one for each size and
    /// theme.</summary>
    /// <param name="isOnLight">True for a picture that is shown on a light background.</param>
    /// <returns>Null when there is no such picture.</returns>
    string? FindPicture(InstalledPackage package, string name, bool isOnLight);
}
