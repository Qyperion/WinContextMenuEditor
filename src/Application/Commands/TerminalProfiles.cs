using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Commands;

/// <summary>A profile that Windows Terminal offers.</summary>
/// <param name="Icon">As a command has it; empty when it is a picture, or when nothing is known of it.</param>
/// <param name="Picture">What an icon can be made of; null for none.</param>
public sealed record TerminalProfile(Guid Id, string Name, string Icon = "", AppPicture? Picture = null);

public enum TerminalSettingsState
{
    Read,

    /// <summary>The terminal writes its settings when it is opened for the first time, with the profiles it finds on the computer.</summary>
    NeverOpened,
    Unreadable,
}

/// <summary>Windows Terminal, or its preview: both may be there, each with settings of its own.</summary>
public sealed record TerminalEdition(string FamilyName, bool IsPreview, TerminalSettingsState State, IReadOnlyList<TerminalProfile> Profiles);

/// <summary>Finds the profiles of Windows Terminal, and makes commands that open it with one of them.</summary>
public sealed class TerminalProfiles(IFiles files, IPackages packages)
{
    private const string Folder = @"%LOCALAPPDATA%\Packages\";
    private const string OfPackage = "ms-appx:///";
    private const string OfThisPackage = "Windows.Terminal.";
    private const string Wsl = "{9acb9455-ca41-5af7-950f-6bca1bc9722f}";

    private static readonly (string Family, bool IsPreview)[] Families = [("Microsoft.WindowsTerminal_8wekyb3d8bbwe", false), ("Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe", true)];

    /// <summary>Where other programs put profiles for the terminal, each in a folder with its name.</summary>
    private static readonly string[] Fragments = [@"%LOCALAPPDATA%\Microsoft\Windows Terminal\Fragments\", @"%ProgramData%\Microsoft\Windows Terminal\Fragments\"];

    private static readonly Guid OfUserAndOthers = new("f65ddb7e-706b-4499-8a50-40313caf510a");
    private static readonly JsonDocumentOptions Lenient = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private readonly WithoutNetwork _files = new(files, NoTexts.Instance, andDrives: true);

    /// <summary>False when there is no terminal whose profiles could be read.</summary>
    public bool AreThere => Families.Any(family => IsThere(family.Family));

    /// <summary>Those that are there. It reads files: not for the thread of a window.</summary>
    public IReadOnlyList<TerminalEdition> Read()
    {
        var installed = PackagesOfUser();
        return [.. Families.Where(family => IsThere(family.Family)).Select(family => Read(family.Family, family.IsPreview, installed))];
    }

    /// <summary>Makes a command of a profile, or a submenu of several.</summary>
    /// <param name="submenu">The name of the submenu.</param>
    /// <param name="around">What the name of a profile stands in where the command is the only one.</param>
    /// <param name="icons">Keeps the pictures of the profiles.</param>
    public static MenuDraft ToDraft(IReadOnlyList<(TerminalEdition Edition, TerminalProfile Profile)> chosen, bool asAdministrator, string submenu, Func<string, string> around, IAppIcons icons)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        ArgumentNullException.ThrowIfNull(icons);

        return chosen is [var only]
            ? DraftOf(only.Edition, only.Profile, around)
            : new SubmenuDraft(ReadyMade.TerminalProfile.Command.Settings with { Name = submenu }, [.. chosen.Select(one => DraftOf(one.Edition, one.Profile, name => name))]);

        CommandDraft DraftOf(TerminalEdition edition, TerminalProfile profile, Func<string, string> put)
        {
            var settings = ReadyMade.OfTerminal(edition.FamilyName, profile.Id, asAdministrator);
            var icon = profile.Icon.Length > 0 ? profile.Icon : profile.Picture is { } picture && icons.Keep(picture) is { } kept ? kept.File : settings.Icon;

            // Somebody has called it so for the list of the terminal, where an ampersand is only that.
            return new CommandDraft(settings with { Name = MenuText.Fitting(NameOf(profile).Replace("&", "&&", StringComparison.Ordinal), put), Icon = icon });
        }
    }

    /// <summary>Windows would take a text that starts with that sign for a place to look it up in, which may be on a server.</summary>
    private static string NameOf(TerminalProfile profile) => profile.Name.TrimStart('@', ' ', '\t') is { Length: > 0 } name ? name : profile.Id.ToString("B");

    /// <summary>Finds the profiles that one of the commands opens already.</summary>
    public static Func<TerminalEdition, TerminalProfile, bool> AddedIn(IRegistry registry, IEnumerable<OwnCommand> commands)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(commands);

        List<string> texts = [.. commands.SelectMany(command => command.Parts).OfType<IKeyedCommand>().Select(part => ReadOrNull(part.Key)).OfType<RegistryTree>().SelectMany(TextsOf)];
        return (edition, profile) => texts.Exists(text => text.Contains(ReadyMade.NameInTerminal(edition.FamilyName, profile.Id), StringComparison.OrdinalIgnoreCase));

        RegistryTree? ReadOrNull(RegistryLocation key)
        {
            try
            {
                return RegistryTree.Read(registry, key);
            }
            catch (UnauthorizedAccessException)
            {
                // Then the list does not say so, and the user may add the profile once more.
                return null;
            }
        }

        static IEnumerable<string> TextsOf(RegistryTree tree) => tree.Values.Select(value => value.Value.Text).OfType<string>().Concat(tree.SubKeys.SelectMany(key => TextsOf(key.Tree)));
    }

    /// <summary>What the terminal calls a profile that has no name of that kind in the settings, as many that were written by hand.</summary>
    /// <param name="source">Who has brought it; empty for the user.</param>
    internal static Guid IdOf(string name, string source) => NameIn(source.Length > 0 ? NameIn(OfUserAndOthers, source) : OfUserAndOthers, name);

    private bool IsThere(string family) => _files.Find(ReadyMade.ProgramOfTerminal(family)) is not null;

    private TerminalEdition Read(string family, bool isPreview, IReadOnlyList<InstalledPackage> installed)
    {
        if (_files.ReadSmall(Environment.ExpandEnvironmentVariables($@"{Folder}{family}\LocalState\settings.json")) is not { } content)
            return new TerminalEdition(family, isPreview, TerminalSettingsState.NeverOpened, []);

        try
        {
            using var settings = Parse(content);
            return new TerminalEdition(family, isPreview, TerminalSettingsState.Read, [.. ProfilesIn(settings.RootElement, installed.FirstOrDefault(package => IsOf(package, family)), installed).DistinctBy(profile => profile.Id)]);
        }
        catch (JsonException)
        {
            return new TerminalEdition(family, isPreview, TerminalSettingsState.Unreadable, []);
        }
    }

    private IEnumerable<TerminalProfile> ProfilesIn(JsonElement settings, InstalledPackage? terminal, IReadOnlyList<InstalledPackage> installed)
    {
        var turnedOff = ListIn(settings, "disabledProfileSources").Select(TextOf).OfType<string>().ToHashSet(StringComparer.Ordinal);
        foreach (var profile in ListOfProfiles(settings))
        {
            if (TextOf(profile, "name") is not { Length: > 0 } name || (profile.TryGetProperty("hidden", out var hidden) && hidden.ValueKind is JsonValueKind.True))
                continue;

            // The terminal keeps a profile whose program is gone, and shows it no more.
            var source = TextOf(profile, "source") ?? "";
            var brought = source.Length > 0 && !source.StartsWith(OfThisPackage, StringComparison.Ordinal) ? BroughtBy(source) : [];
            if (turnedOff.Contains(source) || (source.Length > 0 && !source.StartsWith(OfThisPackage, StringComparison.Ordinal) && brought.Count == 0 && !installed.Any(package => IsOf(package, source))))
                continue;

            var id = Guid.TryParse(TextOf(profile, "guid"), out var stored) ? stored : IdOf(name, source);
            var (icon, picture) = IconOf(id, name, source, TextOf(profile, "icon") ?? brought.FirstOrDefault(other => other.Id == id).Icon, terminal);
            yield return new TerminalProfile(id, name, icon, picture);
        }
    }

    /// <summary>The profiles that a program has put into its folder, each with its icon.</summary>
    /// <returns>Empty when there is no such folder.</returns>
    private List<(Guid Id, string? Icon)> BroughtBy(string source)
    {
        List<(Guid, string?)> found = [];

        // It comes from a file that anybody could have written, and is to be the name of a folder.
        if (source.AsSpan().ContainsAny('\\', '/', ':') || source is "." or "..")
            return found;

        foreach (var file in Fragments.SelectMany(folder => _files.FilesIn(Environment.ExpandEnvironmentVariables(folder) + source, ".json")))
        {
            try
            {
                using var fragment = _files.ReadSmall(file) is { } content ? Parse(content) : null;
                foreach (var profile in fragment is null ? [] : ListOfProfiles(fragment.RootElement))
                    found.Add((Guid.TryParse(TextOf(profile, "guid"), out var id) ? id : IdOf(TextOf(profile, "name") ?? "", source), TextOf(profile, "icon")));
            }
            catch (JsonException)
            {
                // The terminal takes nothing of it either.
            }
        }

        return found;
    }

    private (string Icon, AppPicture? Picture) IconOf(Guid id, string name, string source, string? named, InstalledPackage? terminal)
    {
        var picture = named switch
        {
            { } inPackage when inPackage.StartsWith(OfPackage, StringComparison.OrdinalIgnoreCase) => InPackage(Uri.UnescapeDataString(inPackage[OfPackage.Length..]).Replace('/', '\\')),
            { Length: > 0 } => null,
            _ => InPackage($@"ProfileIcons\{id:B}.png") ?? (source switch
            {
                OfThisPackage + "Wsl" => InPackage($@"ProfileIcons\{Wsl}.png"),
                OfThisPackage + "PowershellCore" => InPackage(@"ProfileIcons\pwsh.png"),
                OfThisPackage + "VisualStudio" => InPackage(name.Contains("PowerShell", StringComparison.OrdinalIgnoreCase) ? @"ProfileIcons\vs-powershell.png" : @"ProfileIcons\vs-cmd.png"),
                _ => null,
            }),
        };
        if (picture is not null)
            return ("", PictureOf(picture));

        // Only what is on this computer: it may also be the address of a picture, or a letter that is drawn.
        // Git for Windows writes its path with slashes, and those Windows would look for in the menu in vain.
        named = named?.Replace('/', '\\');
        if (named is not { Length: > 0 } || !WithoutNetwork.IsOnDrive(named))
            return ("", null);

        var file = named.LastIndexOf(',') is > 0 and var comma ? named[..comma] : named;
        return _files.Find(file) is not { } found ? ("", null)
            : Path.GetExtension(found).ToUpperInvariant() switch
            {
                ".ICO" or ".EXE" or ".DLL" => (named, null),
                ".PNG" => ("", PictureOf(found)),
                _ => ("", null),
            };

        // A path from the root of a drive or from a server would lead out of the package.
        string? InPackage(string path) => terminal is null || Path.IsPathRooted(path) || path.Contains(':', StringComparison.Ordinal) || path.Contains("..", StringComparison.Ordinal) ? null : packages.FindPicture(terminal, path, isOnLight: true);

        AppPicture PictureOf(string path) => new($"terminal-{id:D}", new ImageIcon(path));
    }

    private IReadOnlyList<InstalledPackage> PackagesOfUser()
    {
        try
        {
            return packages.OfCurrentUser();
        }
        catch (IOException)
        {
            // Then the icons are missing, and what the packages of others have brought.
            return [];
        }
    }

    private static bool IsOf(InstalledPackage package, string family) => string.Equals(package.FamilyName, family, StringComparison.OrdinalIgnoreCase);

    private static JsonDocument Parse(byte[] content) => JsonDocument.Parse(content.AsMemory(content.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble.Length : 0), Lenient);

    /// <summary>The list was all there was of the profiles once, and still may be.</summary>
    private static IEnumerable<JsonElement> ListOfProfiles(JsonElement settings) =>
        (settings.ValueKind is JsonValueKind.Object && settings.TryGetProperty("profiles", out var profiles) && profiles.ValueKind is JsonValueKind.Object ? ListIn(profiles, "list") : ListIn(settings, "profiles"))
            .Where(profile => profile.ValueKind is JsonValueKind.Object);

    private static IEnumerable<JsonElement> ListIn(JsonElement element, string name) =>
        element.ValueKind is JsonValueKind.Object && element.TryGetProperty(name, out var list) && list.ValueKind is JsonValueKind.Array ? list.EnumerateArray() : [];

    private static string? TextOf(JsonElement element, string name) => element.TryGetProperty(name, out var value) ? TextOf(value) : null;

    private static string? TextOf(JsonElement value)
    {
        try
        {
            return value.ValueKind is JsonValueKind.String ? value.GetString() : null;
        }
        catch (InvalidOperationException)
        {
            // The file was saved with the letters of another code page, or has half of a letter in it. Nothing looks at that before the text is asked for.
            return null;
        }
    }

    [SuppressMessage("Security", "CA5350:Do Not Use Weak Cryptographic Algorithms", Justification = "The terminal makes the names so (RFC 9562, version 5). Nothing is kept secret by it.")]
    private static Guid NameIn(Guid space, string name)
    {
        var text = Encoding.Unicode.GetBytes(name);
        var content = new byte[16 + text.Length];
        space.TryWriteBytes(content, bigEndian: true, out _);
        text.CopyTo(content, 16);

        var hash = SHA1.HashData(content).AsSpan(0, 16);
        BinaryPrimitives.WriteUInt16BigEndian(hash[6..], (ushort)((BinaryPrimitives.ReadUInt16BigEndian(hash[6..]) & 0x0FFF) | 0x5000));
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash, bigEndian: true);
    }

    private sealed class NoTexts : ITextResources
    {
        public static readonly NoTexts Instance = new();

        public string? Load(string reference) => null;
    }
}
