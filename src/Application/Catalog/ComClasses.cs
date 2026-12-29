using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>Tells who stands behind a class id from its registration alone; the class is never created.</summary>
internal sealed class ComClasses(IRegistry registry, ItemTexts texts, FileOwners owners, PackageManifests manifests)
{
    private const string Library = "InprocServer32";
    private const string Program = "LocalServer32";

    /// <param name="only">See <see cref="MergedKey.Read"/>.</param>
    /// <param name="isOfCommand">False for an extension of a menu, which Windows may load beside Explorer where it is for another processor. The class of a command
    /// Explorer makes itself.</param>
    public ComClass Read(Guid classId, Hive? only = null, bool isOfCommand = false)
    {
        var id = ClassIds.Text(classId);
        var key = MergedKey.Read(registry, $@"{RegistryLocation.Classes}\CLSID\{id}", only);
        var name = texts.Shown(key.Text("LocalizedString")) ?? texts.Shown(key.Text(""));

        if (Server(key) is { } server)
        {
            var fit = FitOf(key, server, isOfCommand);
            var isOfNoUse = fit is LibraryFit.Foreign || (isOfCommand && fit is not LibraryFit.Fits);
            return new ComClass(name, server.App, server.Description, server.Icon, server.Problem ?? (isOfNoUse ? new ReadProblem(ReadProblemKind.FileForOtherProcessor, server.App.File!) : null), fit);
        }

        if (manifests.ClassOwner(classId, owners) is { } packaged)
            return packaged with { Name = name ?? packaged.Name };

        // An extension for the dialogs of 32-bit programs is registered beside the one for Explorer, often under a class of its own.
        var for32Bit = MergedKey.Read(registry, $@"{RegistryLocation.Classes}\WOW6432Node\CLSID\{id}", only);
        if (Server(for32Bit, isFor32Bit: true) is { } other)
        {
            // A library of .NET may be for any processor, and is for 32-bit programs because it is registered for them.
            var judged = for32Bit.Child(Library).Text("") is { } loader && IsLoaderOfNet(loader) ? owners.OfFile(FoldersFor32Bit.Lead(loader)) : other;
            var fit = !isOfCommand && owners.FitOf(judged) is LibraryFit.EmulatedX86 ? LibraryFit.EmulatedX86 : LibraryFit.Foreign;
            return new ComClass(
                name ?? texts.Shown(for32Bit.Text("")), other.App, other.Description, other.Icon,
                other.Problem ?? (fit is LibraryFit.EmulatedX86 ? null : new ReadProblem(ReadProblemKind.ClassOnlyFor32Bit, id)), fit);
        }

        var problem = new[] { key, for32Bit }.SelectMany(half => new[] { half, half.Child(Library), half.Child(Program) }).SelectMany(part => part.Problems).FirstOrDefault()
            ?? new ReadProblem(IsKnownElsewhere(key, id) ? ReadProblemKind.ClassOutOfReach : ReadProblemKind.ClassNotRegistered, id);
        return new ComClass(name, OwnerApp.Unknown, FileDescription: null, Icon: null, problem);
    }

    /// <summary>True when the class may be there though no server of its own is registered for it: a service or another class stands in for it,
    /// or it is that of a package.</summary>
    private bool IsKnownElsewhere(MergedKey key, string id) =>
        key.Has("AppID") || key.HasSubKey("TreatAs") || !manifests.AreComplete || MergedKey.Read(registry, $@"{RegistryLocation.Classes}\PackagedCom\ClassIndex\{id}").Exists;

    private LibraryFit FitOf(MergedKey key, FileOwner server, bool isOfCommand)
    {
        if (key.Child(Library).Text("") is not { Length: > 0 } file || (isOfCommand && RunsApart(key)))
            return LibraryFit.Fits;
        if (!IsLoaderOfNet(file))
            return owners.FitOf(server);

        // .NET loads it, and only one for x64 alone is known not to go into Explorer. The loader itself, where no more is known, has the number of x64 on Windows for ARM64
        // too, and fits all the same.
        return !isOfCommand && server.App.File is { } library && !IsLoaderOfNet(library) && owners.FitOf(server) is LibraryFit.EmulatedX64 ? LibraryFit.EmulatedX64 : LibraryFit.Fits;
    }

    /// <summary>True when Windows can start a program for the class: one that is registered for it, or its own for such libraries.</summary>
    private bool RunsApart(MergedKey key) =>
        key.Child(Program).Text("") is { Length: > 0 }
        || (key.Text("AppID") is { Length: > 0 } app && MergedKey.Read(registry, $@"{RegistryLocation.Classes}\AppID\{app}").Has("DllSurrogate"));

    private static bool IsLoaderOfNet(string file) => file.EndsWith("mscoree.dll", StringComparison.OrdinalIgnoreCase);

    private FileOwner? Server(MergedKey key, bool isFor32Bit = false)
    {
        var library = key.Child(Library);
        if (library.Text("") is { Length: > 0 } file)
        {
            // A .NET extension is registered with the loader of .NET, and only its code base names the library itself.
            var name = IsLoaderOfNet(file) && Uri.TryCreate(library.Text("CodeBase"), UriKind.Absolute, out var codeBase) ? codeBase.LocalPath : file;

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

internal sealed record ComClass(string? Name, OwnerApp App, string? FileDescription, IconSource? Icon, ReadProblem? Problem, LibraryFit Fit = LibraryFit.Fits);
