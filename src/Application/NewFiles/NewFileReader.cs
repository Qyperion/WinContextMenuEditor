using System.Text;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.NewFiles;

/// <summary>Reads the items of the submenu "New".</summary>
internal sealed class NewFileReader(IRegistry registry, ItemTexts texts, FileOwners owners)
{
    private static readonly UTF8Encoding Strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <param name="extensions">All that are registered.</param>
    /// <param name="types">Tells which program opens the files now.</param>
    /// <param name="ofPackages">Those of <see cref="ReadPackaged"/>. Windows goes through both lists at once, and where both have an extension it takes the item of the
    /// package and passes the other by. In an order that is kept it does not find the two together, and shows both.</param>
    public IEnumerable<NewFileItem> Read(IEnumerable<string> extensions, NewFileOrder order, IFileTypes types, IReadOnlyList<PackagedNewFile> ofPackages) =>
        extensions.Append(NewFileKeys.Folder).Select(extension => Item(extension, order, types)).OfType<NewFileItem>()
            .Select(item => item with
            {
                IsTakenByPackage = ofPackages.Any(other => string.Equals(other.Extension, item.Extension, StringComparison.OrdinalIgnoreCase))
                && !(order.IsKept && order.Extensions.Contains(item.Extension, StringComparer.OrdinalIgnoreCase))
            });

    /// <summary>The items that apps from packages add by themselves. They are in no key and in no order that is kept.</summary>
    public IEnumerable<PackagedNewFile> ReadPackaged(PackageManifests manifests) =>
        manifests.All.SelectMany(entry => entry.Manifest.NewFiles, (entry, declared) => Packaged(entry.Package, declared, manifests.IconOf(entry.Package, entry.Manifest)))
            .OrderBy(item => item.Extension, StringComparer.OrdinalIgnoreCase);

    private PackagedNewFile Packaged(InstalledPackage package, PackageManifest.NewFile declared, IconSource? icon) => new()
    {
        // One that leads to a text of a file is no name for a manifest. That file may be on another computer, and whoever looks for it signs in there.
        Name = (declared.Name is { } name and not ['@', ..] ? texts.Shown(PackageManifests.ReferenceTo(package, name)) : null) ?? NameOfType(declared.Extension) ?? declared.Extension,
        Owner = new OwnerApp(package.DisplayName, package.Publisher, File: null),
        Icon = icon,
        Package = package,
        Extension = declared.Extension,
        Template = declared.File is { } file
            ? new NewFileTemplate(NewFileContent.Copy, (package.ContentPath ?? package.InstallPath) is { } folder ? Path.Combine(folder, file) : file)
            : new NewFileTemplate(NewFileContent.Program, ""),
        Lock = ItemLock.OnlyWithItsApp,
    };

    private string? NameOfType(string extension) => MergedKey.Read(registry, $@"{RegistryLocation.Classes}\{extension}").Text("") is { Length: > 0 } itsClass ? NameOf(itsClass) : null;

    /// <summary>The name of the class, which is that of its item.</summary>
    /// <returns>Null when it has none: then Windows shows no item.</returns>
    public string? NameOf(string itsClass)
    {
        var key = MergedKey.Read(registry, $@"{RegistryLocation.Classes}\{itsClass}");
        return texts.Shown(key.Text(NewFileKeys.TypeName)) ?? texts.Shown(key.Text(""));
    }

    private NewFileItem? Item(string extension, NewFileOrder order, IFileTypes types)
    {
        var itsClass = MergedKey.Read(registry, $@"{RegistryLocation.Classes}\{extension}").Text("");
        if (string.IsNullOrEmpty(itsClass))
            return null;

        var active = KeysOf(NewFileKeys.Template);
        var isOff = active.Count == 0;
        var paths = isOff ? KeysOf(NewFileKeys.Aside) : active;
        if (paths is not [var first, ..])
            return null;

        var key = MergedKey.Read(registry, first);
        var reference = key.Text(NewFileKeys.MenuText) is ['@', ..] text ? text : null;
        var name = reference is null ? NameOf(itsClass) : texts.Shown(reference);
        if (name is null && reference is null)
            return null;

        List<RegistryLocation> keys = [.. paths.SelectMany(path => NewFileKeys.There(registry, path))];
        if (keys is not [var firstKey, ..])
            return null; // deleted since it was found

        var program = ProgramOf(itsClass);
        var template = TemplateOf(key);
        var problem = ProblemOf(extension, itsClass, template, program, types);
        return new NewFileItem
        {
            Key = firstKey,
            Keys = keys,
            Extension = extension,
            Class = itsClass,
            Name = name ?? NameOf(itsClass) ?? extension,
            Owner = program is null ? new OwnerApp(OwnerApp.Windows, Publisher: null, File: null) : KeyMaker.OwnerOf(registry, keys, program.App, program.Problem),
            Icon = owners.IconFrom(key.Text(NewFileKeys.Icon)) ?? owners.IconFrom(MergedKey.Read(registry, $@"{RegistryLocation.Classes}\{itsClass}\DefaultIcon").Text("")) ?? program?.Icon,
            StoredIcon = key.Text(NewFileKeys.Icon) ?? "",
            Template = template,
            IsAboveLine = NewFileKeys.IsAlwaysAbove(extension) || key.Child(NewFileKeys.Position).Has(NewFileKeys.AboveLine),
            DisableMarks = isOff ? [.. keys.Select(place => new DisableMark(DisableMarkKind.MovedAside, place, ValueName: null))] : [],
            Lock = extension == NewFileKeys.Folder ? ItemLock.OfAllUsers : null,
            WorksAlone = problem is not null && WorksForAll(extension, isOff, types),
            Problems =
            [
                .. key.Problems,
                .. problem is null ? [] : new[] { problem },
                .. name is null ? [new ReadProblem(ReadProblemKind.TextMissing, reference!)] : Array.Empty<ReadProblem>(),
                .. !isOff && order.IsKept && !order.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase) ? [new ReadProblem(ReadProblemKind.NotInKeptOrder, extension)] : Array.Empty<ReadProblem>(),
            ],
        };

        List<string> KeysOf(string folder) => [.. NewFileKeys.PathsOf(extension, itsClass, folder).Where(path => NewFileKeys.MakesAnItem(MergedKey.Read(registry, path)))];
    }

    /// <summary>True when what is registered for all users makes an item that is of use, whatever the user has beside it. The item is one for both,
    /// so with it would go what works for the others.</summary>
    private bool WorksForAll(string extension, bool isOff, IFileTypes types)
    {
        const Hive all = Hive.LocalMachine;

        return MergedKey.Read(registry, $@"{RegistryLocation.Classes}\{extension}", all).Text("") is { Length: > 0 } itsClass
            && NewFileKeys.PathsOf(extension, itsClass, isOff ? NewFileKeys.Aside : NewFileKeys.Template).Select(path => MergedKey.Read(registry, path, all)).FirstOrDefault(NewFileKeys.MakesAnItem) is { } key
            && ProblemOf(extension, itsClass, TemplateOf(key), ProgramOf(itsClass, all), types) is null;
    }

    /// <returns>Null when the class names no program that opens its files.</returns>
    private FileOwner? ProgramOf(string itsClass, Hive? only = null) =>
        MergedKey.Read(registry, $@"{RegistryLocation.Classes}\{itsClass}\shell\open\command", only).Text("") is { Length: > 0 } command ? owners.OfCommand(command) : null;

    /// <summary>The item is of no use when the program is gone that makes the file, or the one that opens it, unless another opens it now.</summary>
    private ReadProblem? ProblemOf(string extension, string itsClass, NewFileTemplate template, FileOwner? program, IFileTypes types) =>
        (template is { Content: NewFileContent.Program, Detail: { Length: > 0 } command } ? owners.OfCommand(command)?.Problem : null)
        ?? (program?.Problem is { } problem && !(types.ClassOf(extension) is { } opening && !string.Equals(opening, itsClass, StringComparison.OrdinalIgnoreCase)) ? problem : null);

    private static NewFileTemplate TemplateOf(MergedKey key)
    {
        if (key.Has(NewFileKeys.Handler))
            return new NewFileTemplate(NewFileContent.Program, "");
        if (key.Text(NewFileKeys.Copy) is { } file)
            return file.Length > 0 ? new NewFileTemplate(NewFileContent.Copy, file) : new NewFileTemplate(NewFileContent.Empty, "");
        if (key.Bytes(NewFileKeys.Bytes) is { } bytes)
            return bytes.Length == 0 ? new NewFileTemplate(NewFileContent.Empty, "") : TextIn(bytes) is { } text ? new NewFileTemplate(NewFileContent.Text, text) : new NewFileTemplate(NewFileContent.Bytes, "");

        return key.Has(NewFileKeys.Empty) ? new NewFileTemplate(NewFileContent.Empty, "")
            : key.Has(NewFileKeys.Directory) ? new NewFileTemplate(NewFileContent.Folder, "")
            : new NewFileTemplate(NewFileContent.Program, key.Text(NewFileKeys.Command) ?? "");
    }

    /// <returns>Null when the bytes are no text a person would write.</returns>
    private static string? TextIn(byte[] bytes)
    {
        try
        {
            var text = Strict.GetString(bytes);
            return text.Any(letter => char.IsControl(letter) && letter is not ('\r' or '\n' or '\t')) ? null : text;
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }
}
