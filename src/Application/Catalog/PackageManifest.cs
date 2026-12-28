using System.Xml.Linq;

using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>What an <c>AppxManifest.xml</c> declares for the menus and for the commands in them.</summary>
/// <param name="Verbs">The commands of the modern menu.</param>
/// <param name="Handlers">The extensions of the classic menu.</param>
/// <param name="AppIcon">The name of the small icon of the app, as the Start menu shows it.</param>
/// <param name="AppIcons">The same for the id of each app: a package may have several.</param>
/// <param name="Classes">All classes of the package, also those that serve no menu.</param>
/// <param name="Aliases">For the id of an app the name of a file, by which it is started like a program outside of a package.</param>
/// <param name="NewFiles">The items of "New".</param>
internal sealed record PackageManifest(
    IReadOnlyList<PackageManifest.MenuVerb> Verbs,
    IReadOnlyList<PackageManifest.MenuHandler> Handlers,
    IReadOnlyDictionary<Guid, PackageManifest.Class> Classes,
    string? AppIcon,
    IReadOnlyDictionary<string, string> AppIcons,
    IReadOnlyDictionary<string, string> Aliases,
    IReadOnlyList<PackageManifest.NewFile> NewFiles)
{
    /// <remarks>Elements are told by their local names: each version of the schema adds the same ones in a namespace of its own.</remarks>
    /// <exception cref="System.Xml.XmlException"/>
    /// <exception cref="FormatException">A class id is none.</exception>
    public static PackageManifest Parse(Stream stream)
    {
        var root = XElement.Load(stream);

        var verbs =
            from menu in Named(root.Descendants(), "FileExplorerContextMenus")
            from type in Named(menu.Elements(), "ItemType")
            from verb in Named(type.Elements(), "Verb")
            select new MenuVerb(Guid.Parse(Attribute(verb, "Clsid") ?? ""), new PackagedVerb(new MenuPlace(Attribute(type, "Type") ?? ""), Attribute(verb, "Id") ?? ""));

        var handlers =
            from isForDragging in new[] { false, true }
            from menu in Named(root.Descendants(), isForDragging ? "FileExplorerClassicDragDropContextMenuHandler" : "FileExplorerClassicContextMenuHandler")
            from handler in Named(menu.Elements(), "ExtensionHandler")
            select new MenuHandler(Guid.Parse(Attribute(handler, "Clsid") ?? ""), new MenuPlace(Attribute(handler, "Type") ?? ""), isForDragging);

        var classes =
            from servers in Named(root.Descendants(), "ComServer")
            from server in servers.Elements()
            from item in Named(server.Elements(), "Class")
            select (
                Id: Guid.Parse(Attribute(item, "Id") ?? ""),
                Class: new Class(
                    Attribute(item, "DisplayName") ?? Attribute(server, "DisplayName"),
                    Attribute(item, "Path") ?? Attribute(server, "Path") ?? Attribute(server, "Executable")));

        // Either a file or parameters make the item: the library of Windows that reads them looks for both.
        var newFiles =
            from types in Named(root.Descendants(), "SupportedFileTypes")
            from type in Named(types.Elements(), "FileType")
            let file = OfAnySchema(type, "ShellNewFileName")
            where file is not null || OfAnySchema(type, "ShellNewCommandParameters") is not null
            select new NewFile(type.Value.Trim(), OfAnySchema(type, "ShellNewDisplayName"), file);

        return new PackageManifest(
            [.. verbs],
            [.. handlers],
            classes.GroupBy(entry => entry.Id, entry => entry.Class).ToDictionary(group => group.Key, group => group.First()),
            IconOf(root.Descendants()),
            OfEachApp(app => IconOf(app.Elements())),
            OfEachApp(AliasOf),
            [.. newFiles.DistinctBy(item => item.Extension, StringComparer.OrdinalIgnoreCase)]);

        Dictionary<string, string> OfEachApp(Func<XElement, string?> textOf) =>
            Named(root.Descendants(), "Application").Select(app => (Id: Attribute(app, "Id"), Text: textOf(app))).Where(app => app is { Id: not null, Text: not null })
                .DistinctBy(app => app.Id).ToDictionary(app => app.Id!, app => app.Text!, StringComparer.Ordinal);
    }

    private static string? IconOf(IEnumerable<XElement> elements) => Named(elements, "VisualElements").Select(app => Attribute(app, "Square44x44Logo")).FirstOrDefault(icon => icon is not null);

    /// <summary>An app may also give names to other programs that it brings. Those are not the app.</summary>
    private static string? AliasOf(XElement app)
    {
        var program = Attribute(app, "Executable");
        var names =
            from extensions in Named(app.Elements(), "Extensions")
            from extension in Named(extensions.Elements(), "Extension")
            where Attribute(extension, "Category") is "windows.appExecutionAlias" && IsSame(Attribute(extension, "Executable") ?? program, program)
            from name in Named(extension.Descendants(), "ExecutionAlias")
            select Attribute(name, "Alias");

        // One program may do another thing by another name.
        var all = names.OfType<string>().Where(name => Path.GetFileName(name) == name).ToList();
        return all.Find(name => IsSame(name, Path.GetFileName(program))) ?? all.FirstOrDefault();

        static bool IsSame(string? one, string? other) => string.Equals(one?.Replace('/', '\\'), other?.Replace('/', '\\'), StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<XElement> Named(IEnumerable<XElement> elements, string name) => elements.Where(element => element.Name.LocalName == name);

    private static string? Attribute(XElement element, string name) => element.Attribute(name)?.Value;

    /// <summary>An attribute that came with a later version of the schema has a namespace, and another one in each version.</summary>
    private static string? OfAnySchema(XElement element, string name) => element.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName == name)?.Value;

    internal sealed record MenuVerb(Guid ClassId, PackagedVerb Verb);

    /// <param name="IsForDragging">See <see cref="ShellExtension.IsForDragging"/>.</param>
    internal sealed record MenuHandler(Guid ClassId, MenuPlace Place, bool IsForDragging);

    /// <param name="File">The library or program, by its path in the package.</param>
    internal sealed record Class(string? Name, string? File);

    /// <param name="Name">As it is written there: most often the name of a text among the resources of the package. Null when Windows takes the name of the
    /// type.</param>
    /// <param name="File">What is copied, by its path in the package; null when the app makes the file itself.</param>
    internal sealed record NewFile(string Extension, string? Name, string? File);
}
