using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.AppMenus;

/// <summary>What the user has chosen in an app. Only what is known to have an effect is in it.</summary>
/// <param name="IsInSubmenu">Null when there is no choice.</param>
public sealed record AppMenuState(AppMenu Menu, bool? IsInSubmenu, IReadOnlyList<AppEntryState> Entries)
{
    /// <summary>True for the settings as an item of the modern menu goes by them.</summary>
    public bool IsOfModernMenu { get; init; }

    /// <summary>True when the item is one command and not the entries: which of them are on makes no difference to it.</summary>
    public bool HasSingleCommand => IsOfModernMenu && Menu.NeedsSubmenuInModernMenu && IsInSubmenu is false;

    /// <summary>True when it is worth telling how many of the entries are on.</summary>
    public bool HasCount => Entries.Count > 1 && !HasSingleCommand;

    /// <summary>What it is as soon as all that waits is switched.</summary>
    public AppMenuState With(IReadOnlyDictionary<AppSwitch, bool> waiting) => this with
    {
        IsInSubmenu = IsInSubmenu is { } isOn && Menu.Submenu is { } submenu ? waiting.GetValueOrDefault(submenu, isOn) : IsInSubmenu,
        Entries = [.. Entries.Select(entry => entry with { IsOn = waiting.GetValueOrDefault(entry.Entry, entry.IsOn) })],
    };
}

public sealed record AppEntryState(AppSwitch Entry, bool IsOn);

/// <summary>Reads and changes what the extensions of apps add, in the settings of these apps.</summary>
public sealed class AppMenuSettings(IRegistry registry, IFiles files)
{
    /// <returns>Null for an item without such settings, also when the app is gone or keeps them in another place.</returns>
    public AppMenuState? Read(MenuItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (KnownAppMenus.Of(item) is not { } menu || item.Problems.Any(problem => problem.Kind is ReadProblemKind.FileMissing or ReadProblemKind.ClassNotRegistered) || IsInFile(menu, item))
            return null;

        var isInSubmenu = menu.Submenu is { } submenu && !(menu.IsSubmenuInModernMenu && item is PackagedCommand) ? IsOn(submenu) : null;
        List<AppEntryState> entries = [.. menu.Entries.Select(entry => IsOn(entry) is { } isOn ? new AppEntryState(entry, isOn) : null).OfType<AppEntryState>()];
        return isInSubmenu is null && entries.Count == 0 ? null : new AppMenuState(menu, isInSubmenu, entries) { IsOfModernMenu = item is PackagedCommand };
    }

    /// <summary>Whether it is on now; null when what is there says nothing this app can read.</summary>
    public bool? IsOn(AppSwitch option)
    {
        ArgumentNullException.ThrowIfNull(option);

        return NumberOf(registry, option) is { } number ? option.IsOnIn(number) : null;
    }

    public ChangePlan Switch(AppMenu menu, AppSwitch option, bool isOn)
    {
        ArgumentNullException.ThrowIfNull(menu);
        ArgumentNullException.ThrowIfNull(option);

        var writes = new WriteList(registry);
        Switch(writes, option, isOn);

        var (kind, subject) = option == menu.Submenu
            ? (isOn ? ChangeKind.PutIntoSubmenu : ChangeKind.TakeOutOfSubmenu, menu.App)
            : (isOn ? ChangeKind.TurnOn : ChangeKind.TurnOff, $"{menu.App}: {option.Name}");
        return new ChangePlan(kind, subject, Items: [], writes.Writes, AlsoAffected: []) { ItemCount = 1 };
    }

    /// <summary>Writes nothing when it is so already, or when what is there says nothing this app can read.</summary>
    internal static void Switch(WriteList writes, AppSwitch option, bool isOn)
    {
        if (NumberOf(writes.Registry, option) is { } number && option.IsOnIn(number) != isOn)
            writes.Set(option.Location, option.Value, RegistryValue.OfNumber(unchecked((int)option.Turned(number, isOn))), option.Part);
    }

    private static uint? NumberOf(IRegistry registry, AppSwitch option)
    {
        try
        {
            return option.Part.NumberOf(registry.Read(option.Location)?.Values.GetValueOrDefault(option.Value));
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private bool IsInFile(AppMenu menu, MenuItem item) =>
        menu.FilesInstead.Any(file => files.Find(Path.GetFileName(file) == file ? Path.Join(Path.GetDirectoryName(item.Owner.File), file) : file) is not null);
}
