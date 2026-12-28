using System.Text.RegularExpressions;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.OpenWith;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Names;

/// <summary>Finds what Windows calls the classes that files are of: the program for the class of one, else the type of the files. Nothing is started for that, and nothing on another
/// computer is looked for.</summary>
internal sealed partial class FileClassNames
{
    private const string Programs = $@"{OpenWithPrograms.Folder}\";

    private readonly Dictionary<string, string?> _known = new(StringComparer.OrdinalIgnoreCase);
    private readonly IRegistry _registry;
    private readonly ItemTexts _texts;
    private readonly FileOwners _owners;
    private readonly OpenWithPrograms _programs;

    public FileClassNames(IRegistry registry, IFiles files, ITextResources texts)
    {
        var here = new WithoutNetwork(files, texts, andDrives: true);
        (_registry, _texts, _owners) = (registry, new ItemTexts(here), new FileOwners(here));
        _programs = new OpenWithPrograms(registry, _texts, _owners);
    }

    /// <summary>The place with its name, if it is a class and has one.</summary>
    public MenuPlace Named(MenuPlace place)
    {
        if (!place.IsFileType || place.ClassKey.StartsWith('.') || FileType.Of(place) is not null)
            return place;

        if (!_known.TryGetValue(place.ClassKey, out var name))
            _known.Add(place.ClassKey, name = NameOf(place.ClassKey));
        return place with { Name = name };
    }

    private string? NameOf(string itsClass)
    {
        if (itsClass.StartsWith(Programs, StringComparison.OrdinalIgnoreCase))
            return _programs.NameOf(itsClass[Programs.Length..]);

        var key = MergedKey.Read(_registry, $@"{RegistryLocation.Classes}\{itsClass}");

        // Every app from the Store has it, and so has a program that is offered as a choice in the settings of Windows.
        return TextOf(key.Child("Application"), "ApplicationName") ?? TextOf(key, NewFileKeys.TypeName) ?? TextOf(key, "")
            // Windows makes such a class for a program that the user has picked by its file.
            ?? (key.Child(@"shell\open\command").Text("") is { Length: > 0 } command ? ProgramOf(command)?.Description : null);
    }

    /// <summary>What Windows has a library do is called after the library, not after the program that all of them share.</summary>
    private FileOwner? ProgramOf(string command) => InLibrary().Match(command) is { Success: true } found ? _owners.OfFile(found.Groups["library"].Value) : _owners.OfCommand(command);

    /// <summary>With its ampersands, as in "Snip &amp; Sketch": only a menu takes one for the mark of a letter.</summary>
    private string? TextOf(MergedKey key, string value) => _texts.WithAccessKey(key.Text(value))?.Trim();

    [GeneratedRegex("""^\s*"?([^"]*\\)?rundll32(\.exe)?"?\s+("(?<library>[^"]+)"|(?<library>[^\s",]+))""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex InLibrary();
}
