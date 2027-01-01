using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>Which keys the types of files have, and what is registered in each, by the names alone. To read the items of all types takes seconds, and this well under one: of the items
/// only those need be read that may be the one somebody asks for.</summary>
public sealed class TypePlaces
{
    private readonly Dictionary<MenuPlace, List<FileType>> _types = [];
    private readonly ILookup<string, MenuPlace> _commands;
    private readonly ILookup<Guid, MenuPlace> _extensions;

    internal TypePlaces(IRegistry registry, IFileTypes types, IReadOnlyList<string> extensions)
    {
        Extensions = extensions;

        // Windows has commands for some extensions that no program has registered.
        var ofWindows = MergedKey.Read(registry, $@"{RegistryLocation.Classes}\{FileType.Associations}").SubKeys.Where(name => name.StartsWith('.'));
        foreach (var type in extensions.Union(ofWindows, StringComparer.OrdinalIgnoreCase).Select(extension => new FileType(extension)).Concat(FileType.KindsOfFiles).Concat(FileType.Special))
        {
            foreach (var place in FileTypeReader.KeysOf(registry, types, type).Select(key => key.Place).Distinct())
            {
                if (!_types.TryGetValue(place, out var ofPlace))
                    _types[place] = ofPlace = [];
                ofPlace.Add(type);
            }
        }

        _commands = _types.Keys.SelectMany(place => MergedKey.Read(registry, $@"{RegistryLocation.Classes}\{place.ClassKey}\shell").SubKeys.Select(name => (Name: WithoutNumber(name), Place: place)))
            .ToLookup(found => found.Name, found => found.Place, StringComparer.OrdinalIgnoreCase);
        _extensions = _types.Keys.SelectMany(place => ClassesIn(registry, place).Select(classId => (Class: classId, Place: place))).ToLookup(found => found.Class, found => found.Place);
    }

    /// <summary>Those it was made for.</summary>
    public IReadOnlyList<string> Extensions { get; }

    /// <summary>The types whose menu has what is registered at the place.</summary>
    internal IReadOnlyList<FileType> TypesOf(MenuPlace place) => _types.GetValueOrDefault(place) ?? [];

    /// <summary>The places that may have the same item.</summary>
    internal IEnumerable<MenuPlace> PlacesWith(ClassicMenuItem item) => item switch
    {
        ShellVerb { Key.Name: var name } => _commands[WithoutNumber(name)].Distinct(),
        ShellExtension { ClassId: { } classId } => _extensions[classId].Distinct(),
        _ => [],
    };

    /// <summary>A program that registers the same command for many types may count them.</summary>
    internal static string WithoutNumber(string name) => string.Concat(name.Where(sign => !char.IsAsciiDigit(sign)));

    private static IEnumerable<Guid> ClassesIn(IRegistry registry, MenuPlace place) =>
        new[] { HandlerFolder.OfMenu, HandlerFolder.Aside(HandlerFolder.OfMenu) }.Select(folder => $@"{RegistryLocation.Classes}\{place.ClassKey}\shellex\{folder}")
            .SelectMany(folder => MergedKey.Read(registry, folder).SubKeys.SelectMany(name => ClassIds.Parse(name) is { } named ? [named] : ClassesOf(registry, $@"{folder}\{name}")));

    /// <summary>Both hives are asked: where the user has turned an extension off, theirs has a mark in the place of the class.</summary>
    private static IEnumerable<Guid> ClassesOf(IRegistry registry, string path) =>
        new[] { Hive.CurrentUser, Hive.LocalMachine }.Select(hive => ClassIds.Parse(MergedKey.Read(registry, path, hive).Text(""))).OfType<Guid>().Distinct();
}
