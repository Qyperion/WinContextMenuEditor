using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Clicked;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.Policies;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>Everything the menus of this computer hold, turned off or not.</summary>
/// <param name="Gaps">What could not be read at all, so items may be missing. A problem of a single item is with the item.</param>
public sealed record MenuCatalog(IReadOnlyList<MenuItem> Items, IReadOnlyList<ReadProblem> Gaps)
{
    /// <summary>False when Windows did not give the list of packages, so that none of their items is here.</summary>
    public bool KnowsPackages { get; init; } = true;

    /// <summary>The extensions that are registered for the user or for all.</summary>
    public IReadOnlyList<string> Extensions { get; init; } = [];

    /// <summary>The menu of the type the user looks at; null when they look at none.</summary>
    public FileTypeMenu? Type { get; init; }

    /// <summary>The menu of the single thing the user looks at; null when they look at none.</summary>
    public ClickedMenu? Clicked { get; init; }

    /// <summary>The items of all types of files. There are many, so they are read only for a search that asks for them.</summary>
    public IReadOnlyList<MenuItem> ItemsOfTypes { get; init; } = [];

    /// <summary>What an administrator has left out of the menus.</summary>
    public IReadOnlyList<MenuPolicy> Policies { get; init; } = [];

    /// <summary>How the user has arranged the modern menu; null where Windows does not have the one that can be arranged.</summary>
    public MenuArrangement? Arrangement { get; init; }

    /// <summary>The order of the submenu "New".</summary>
    public NewFileOrder NewFiles { get; init; } = new([], IsKept: false);

    /// <summary>Everything that was read, each item once.</summary>
    public IEnumerable<MenuItem> AllItems => Items.Concat(ItemsOfTypes).Concat(Type?.Items ?? []).Concat(Clicked?.AllItems ?? []).DistinctBy(item => item.Id, StringComparer.OrdinalIgnoreCase);

    /// <summary>The commands the user made with this app, each once, for however many places it is shown.</summary>
    public IReadOnlyList<OwnCommand> OwnCommands { get; } = [.. OwnIn(Items)];

    /// <summary>The whole of a command the user made, when the item is a part of one; otherwise the item.</summary>
    public MenuItem WholeOf(MenuItem item) => OwnCommands.FirstOrDefault(own => own.Parts.Any(part => part.Id == item.Id)) ?? item;

    /// <summary>The other commands of its package. Wherever the user puts one of them in the modern menu, these go with it.</summary>
    public IReadOnlyList<PackagedCommand> OthersOfPackage(PackagedCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        return [.. Items.OfType<PackagedCommand>().Where(other => other.Id != command.Id && string.Equals(other.Package.FamilyName, command.Package.FamilyName, StringComparison.OrdinalIgnoreCase))];
    }

    /// <summary>The items that a switch of the modern menu is about. Of a switch of the menu itself there are none, nor of the own commands of the user.</summary>
    public IEnumerable<MenuItem> ItemsOf(MenuSwitch option)
    {
        ArgumentNullException.ThrowIfNull(option);

        return option.FamilyName is { } family ? Items.Where(item => item is PackagedCommand { Package.FamilyName: var other } && string.Equals(other, family, StringComparison.OrdinalIgnoreCase))
            : option.IsOfCommand ? Items.Where(item => item is SwitchedCommand command && command.Key == ArrangedMenu.KeyOfUser(option))
            : [];
    }

    /// <summary>What a command of Windows or an app is called here.</summary>
    /// <returns>Null for one that is not here, and for a switch of the menu itself.</returns>
    public string? NameOf(MenuSwitch option) => ItemsOf(option).FirstOrDefault() switch
    {
        PackagedCommand command => command.Package.DisplayName,
        var item => item?.Name,
    };

    /// <summary>The switches that keep the modern menu from opening. Windows never asks for that of an app that is not here.</summary>
    /// <param name="arrangement">That of the menu now: it may be newer than the catalog.</param>
    public IReadOnlyList<BrokenSwitch> BrokenIn(MenuArrangement arrangement)
    {
        ArgumentNullException.ThrowIfNull(arrangement);

        return
        [
            .. from state in arrangement.Switches.Concat(arrangement.Others)
               where state.Problem is not null && (state.Switch.FamilyName is null || ItemsOf(state.Switch).Any())
               select new BrokenSwitch(state.Switch, state.Problem!, NameOf(state.Switch)),
            .. arrangement.OwnCommands is { Problem: { } problem, FamilyName: var own } ? [new BrokenSwitch(MenuSwitch.OfExtensions(own), problem, Name: null)] : Array.Empty<BrokenSwitch>(),
        ];
    }

    /// <summary>Where the menu that the user can arrange has the item as long as it is on.</summary>
    /// <returns>Null where Windows has no such menu, and for an item that has no place of its own to choose there.</returns>
    public ArrangedPlace? PlaceOf(MenuItem item) => item switch
    {
        PackagedCommand command => command.ArrangedIn,
        _ when item.IsOwn && item.Parts.Any(part => part is ModernVerb) => Arrangement?.OwnCommands?.Place,
        _ => null,
    };

    /// <summary>What the user has made of a command of the classic menu for the modern one.</summary>
    /// <returns>Null when there is nothing, or no longer.</returns>
    public OwnCommand? TakenFrom(ShellVerb command)
    {
        ArgumentNullException.ThrowIfNull(command);

        return OwnCommands.FirstOrDefault(own => own.Parts.OfType<ModernVerb>().Any(verb => verb.TakenFrom.Contains(command.PathInClasses, StringComparer.OrdinalIgnoreCase)));
    }

    /// <summary>The same item as it is here, for one of an older reading. An extension has another key once it is turned off or on.</summary>
    /// <returns>Null when it is gone, or not among what was read.</returns>
    public MenuItem? Find(MenuItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        // Both of its keys may be there. Then the one it had counts.
        return AllItems.Concat(OwnCommands).FirstOrDefault(other => string.Equals(other.Id, item.Id, StringComparison.OrdinalIgnoreCase)) ?? AllItems.FirstOrDefault(other => other.IsSameAs(item));
    }

    private static IEnumerable<OwnCommand> OwnIn(IReadOnlyList<MenuItem> items)
    {
        // One name is one command. Only in the classic menu may another one of the same name be there for all users.
        var modern = items.OfType<ModernVerb>().ToDictionary(verb => verb.Key.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var parts in items.OfType<ShellVerb>().Where(verb => verb.IsOwn)
            .GroupBy(verb => (verb.Key.Hive, Name: verb.Key.Name.ToUpperInvariant())).OrderBy(parts => parts.Key.Hive))
        {
            yield return OwnCommand.Of([.. parts, .. modern.Remove(parts.Key.Name, out var verb) ? [verb] : Array.Empty<MenuItem>()]);
        }

        foreach (var verb in modern.Values)
            yield return OwnCommand.Of([verb]);
    }
}
