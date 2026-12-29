using WinContextMenuEditor.Application.Names;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>Reads what packages declare for either menu; nothing of it is in the registry.</summary>
internal sealed class PackagedMenuReader(PackageManifests manifests, FileOwners owners, BlockedClasses blocked, ItemNames names)
{
    public IEnumerable<PackagedCommand> Commands()
    {
        var commands = DeclaredCommands().ToList();
        var leftOut = LeftOutCommands.Find(commands, blocked);
        return commands.Select(command => command with { LeftOut = [.. leftOut[command.Id]] });
    }

    private IEnumerable<PackagedCommand> DeclaredCommands() =>
        from entry in manifests.All
        from verbs in entry.Manifest.Verbs.GroupBy(verb => verb.ClassId, verb => verb.Verb)
        let server = ServerOf(entry.Package, entry.Manifest, verbs.Key)
        select names.Named(new PackagedCommand
        {
            Name = server.Name ?? verbs.First().Id,
            Owner = server.App,
            Icon = server.Icon,
            Package = entry.Package,
            ClassId = verbs.Key,
            Verbs = [.. verbs],
            DisableMarks = blocked.MarksOf(verbs.Key),
            AreMarksComplete = blocked.IsComplete,
            Problems = server.Problem is { } problem ? [problem] : server is { Fit: LibraryFit.EmulatedX64, App.File: { } file } ? [new ReadProblem(ReadProblemKind.FileForOtherProcessor, file)] : [],
        });

    public IEnumerable<PackagedExtension> Extensions() =>
        from entry in manifests.All
        from places in entry.Manifest.Handlers.GroupBy(handler => (handler.ClassId, handler.IsForDragging), handler => handler.Place)
        let server = ServerOf(entry.Package, entry.Manifest, places.Key.ClassId)
        select new PackagedExtension
        {
            Name = server.Name ?? server.FileDescription ?? entry.Package.DisplayName,
            Owner = server.App,
            Icon = server.Icon,
            Package = entry.Package,
            ClassId = places.Key.ClassId,
            HandledPlaces = [.. places.Distinct()],
            IsForDragging = places.Key.IsForDragging,
            Fit = server.Fit,
            DisableMarks = blocked.MarksOf(places.Key.ClassId),
            AreMarksComplete = blocked.IsComplete,
            Problems = server.Problem is { } problem ? [problem] : [],
        };

    private ComClass ServerOf(InstalledPackage package, PackageManifest manifest, Guid classId) =>
        manifest.Classes.TryGetValue(classId, out var declared)
            ? manifests.Describe(package, manifest, declared, owners)
            : new ComClass(
                Name: null,
                new OwnerApp(package.DisplayName, package.Publisher, File: null),
                FileDescription: null,
                manifests.IconOf(package, manifest),
                new ReadProblem(ReadProblemKind.ClassNotRegistered, ClassIds.Text(classId)));
}
