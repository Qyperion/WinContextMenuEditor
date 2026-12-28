using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Names;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Infrastructure.Windows;

namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>Reads and changes menus with the files and texts of Windows, but without the packages, the types and the folders of this
/// computer unless a test asks for them.</summary>
internal static class Menus
{
    private static readonly string Nowhere = Path.Combine(Path.GetTempPath(), "WinContextMenuEditor.Tests.Nowhere");

    /// <summary>Folders that are not there.</summary>
    public static MenuFiles NoFiles { get; } = new(folder => Path.Combine(Nowhere, folder.ToString()), folder => Path.Combine(Nowhere, "Default", folder.ToString()));

    public static MenuCatalogReader ReaderOf(IRegistry registry, IPackages? packages = null, IFileTypes? types = null, IMenuFiles? files = null) =>
        new(registry, new TextResources(), new WindowsFiles(), packages ?? new NoPackages(), types ?? new FileTypes(), new WindowsFeatures(), files ?? NoFiles, new Shortcuts(), new ItemNames(new TextResources(), _ => null));

    public static ChangePlanner PlannerOf(IRegistry registry, MenuCatalog catalog, IMenuFiles? files = null) => new(registry, files ?? NoFiles, new Shortcuts(), new FileTypes(), catalog);
}
