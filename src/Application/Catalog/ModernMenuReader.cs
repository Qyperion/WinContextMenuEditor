using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>Reads what the user made for the modern menu.</summary>
/// <param name="hasPackage">False when Windows has no package to show it by.</param>
internal sealed class ModernMenuReader(IRegistry registry, FileOwners owners, BlockedClasses blocked, bool hasPackage)
{
    public IEnumerable<ModernVerb> Read() => SubmenuFolder.OfModernMenuItself.NamesIn(registry).Select(name => Verb(RegistryLocation.ModernCommands.Child(name)));

    private ModernVerb Verb(RegistryLocation key)
    {
        var verb = MergedKey.Read(registry, key.Path);
        var settings = CommandValues.Read(verb);
        var opensSubmenu = CommandReader.IsSubmenu(verb);
        var command = verb.Child(CommandValues.Command).Text("");
        var program = opensSubmenu || string.IsNullOrWhiteSpace(command) ? null : owners.OfCommand(command);

        return new ModernVerb
        {
            Key = key,
            ShownFor = CommandValues.PlacesOf(verb),
            Extensions = settings.Files.Extensions,
            NamePattern = settings.Files.Kind is FileFilterKind.NamePattern ? settings.Files.Text : null,
            TakenFrom = verb.Texts(CommandValues.TakenFrom) ?? [],
            Name = MenuText.Shown(settings.Name),
            Owner = program?.App ?? OwnerApp.Unknown,
            Icon = owners.IconFrom(settings.Icon, settings.Modern.IconOnDark) ?? program?.Icon,
            Command = command,
            OpensSubmenu = opensSubmenu,
            AsAdministrator = settings.Line.AsAdministrator && !opensSubmenu,
            DisableMarks =
            [
                .. verb.All(CommandValues.TurnedOff).Select(stored => new DisableMark(DisableMarkKind.TurnedOff, stored.Key, stored.Name)),
                .. blocked.MarksOf(OwnPackage.Class),
            ],
            AreMarksComplete = verb.Problems.Count == 0 && blocked.IsComplete,
            Problems =
            [
                .. verb.Problems,
                .. program?.Problem is { } problem ? [problem] : Array.Empty<ReadProblem>(),
                .. hasPackage ? [] : new[] { new ReadProblem(ReadProblemKind.NotInModernMenu, "") },
            ],
        };
    }
}
