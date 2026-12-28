using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>For a test that is about the registry alone.</summary>
internal sealed class NoPackages : IPackages
{
    public IReadOnlyList<InstalledPackage> OfCurrentUser() => [];

    public Stream OpenManifest(InstalledPackage package) => throw new NotSupportedException();

    public string? FindPicture(InstalledPackage package, string name, bool isOnLight) => null;
}
