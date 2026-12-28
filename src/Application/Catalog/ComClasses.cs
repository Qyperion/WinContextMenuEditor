using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>Tells who stands behind a class id from its registration alone; the class is never created.</summary>
internal sealed class ComClasses(IRegistry registry, ItemTexts texts, FileOwners owners, PackageManifests manifests)
{
    private const string Library = "InprocServer32";
    private const string Program = "LocalServer32";

    /// <param name="only">See <see cref="MergedKey.Read"/>.</param>
    public ComClass Read(Guid classId, Hive? only = null)
    {
        var id = ClassIds.Text(classId);
        var key = MergedKey.Read(registry, $@"{RegistryLocation.Classes}\CLSID\{id}", only);
        var name = texts.Shown(key.Text("LocalizedString")) ?? texts.Shown(key.Text(""));

        if (Server(key) is { } server)
            return new ComClass(name, server.App, server.Description, server.Icon, server.Problem);

        if (manifests.ClassOwner(classId, owners) is { } packaged)
            return packaged with { Name = name ?? packaged.Name };

        // An extension for the dialogs of 32-bit programs is registered beside the one for Explorer, often under a class of its own.
        var for32Bit = MergedKey.Read(registry, $@"{RegistryLocation.Classes}\WOW6432Node\CLSID\{id}", only);
        if (Server(for32Bit, isFor32Bit: true) is { } other)
            return new ComClass(name ?? texts.Shown(for32Bit.Text("")), other.App, other.Description, other.Icon, other.Problem ?? new ReadProblem(ReadProblemKind.ClassOnlyFor32Bit, id));

        var problem = new[] { key, for32Bit }.SelectMany(half => new[] { half, half.Child(Library), half.Child(Program) }).SelectMany(part => part.Problems).FirstOrDefault()
            ?? new ReadProblem(IsKnownElsewhere(key, id) ? ReadProblemKind.ClassOutOfReach : ReadProblemKind.ClassNotRegistered, id);
        return new ComClass(name, OwnerApp.Unknown, FileDescription: null, Icon: null, problem);
    }

    /// <summary>True when the class may be there though no server of its own is registered for it: a service or another class stands in for it,
    /// or it is that of a package.</summary>
    private bool IsKnownElsewhere(MergedKey key, string id) =>
        key.Has("AppID") || key.HasSubKey("TreatAs") || !manifests.AreComplete || MergedKey.Read(registry, $@"{RegistryLocation.Classes}\PackagedCom\ClassIndex\{id}").Exists;

    private FileOwner? Server(MergedKey key, bool isFor32Bit = false)
    {
        var library = key.Child(Library);
        if (library.Text("") is { Length: > 0 } file)
        {
            // A .NET extension is registered with the loader of .NET, and only its code base names the library itself.
            var isNet = file.EndsWith("mscoree.dll", StringComparison.OrdinalIgnoreCase);
            var name = isNet && Uri.TryCreate(library.Text("CodeBase"), UriKind.Absolute, out var codeBase) ? codeBase.LocalPath : file;

            // Windows loads it without its extension as well.
            return Found(Path.HasExtension(Environment.ExpandEnvironmentVariables(name)) ? name : $"{name}.dll", owners.OfFile);
        }

        return key.Child(Program).Text("") is { Length: > 0 } command ? Found(command, owners.OfCommand) : null;

        FileOwner? Found(string name, Func<string, FileOwner?> find)
        {
            if (!isFor32Bit || find(FoldersFor32Bit.Lead(name)) is not { } there)
                return find(name);

            // Not every folder has another one for these programs, so it is only gone when it is in neither.
            return there.Problem is not null && find(name) is { } same && (same.Problem is null || Path.GetFileName(name) == name) ? same : there;
        }
    }
}

internal sealed record ComClass(string? Name, OwnerApp App, string? FileDescription, IconSource? Icon, ReadProblem? Problem);
