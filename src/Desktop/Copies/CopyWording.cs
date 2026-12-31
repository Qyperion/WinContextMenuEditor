using System.Globalization;

using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.Policies;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Desktop.Items;

namespace WinContextMenuEditor.Desktop.Copies;

/// <summary>Says how the menus differ from a copy in the words of the user.</summary>
internal static class CopyWording
{
    public static string Of(MenuCopy copy) => copy.IsPartial ? UiText.CommandsFrom(TimeOf(copy.Origin)) : UiText.CopyFrom(copy.Origin.Computer, TimeOf(copy.Origin));

    /// <summary>Where it was made, and how much of a whole copy is still so. Of the few commands of a partial one those that are not are seen below.</summary>
    public static string DetailsOf(CopyComparison comparison) => comparison.Copy is { IsPartial: true, Origin: var origin }
        ? UiText.CommandsDetails(origin.Windows, origin.App)
        : UiText.CopyDetails(comparison.Copy.Origin.Windows, comparison.Copy.Origin.App, comparison.SameCount);

    /// <summary>What the history calls the copy, for good: no text of the app is in it, since the app may speak another language later.</summary>
    public static string SubjectOf(MenuCopy copy) => copy.IsPartial ? TimeOf(copy.Origin) : $"{copy.Origin.Computer}, {TimeOf(copy.Origin)}";

    /// <param name="isPartial">See <see cref="MenuCopy.IsPartial"/>.</param>
    public static (string Title, string Hint) Of(DifferenceKind kind, bool isPartial) => kind switch
    {
        DifferenceKind.Gone when isPartial => (UiText.NotInMenus, UiText.NotInMenusHint),
        DifferenceKind.TurnedOff => (UiText.SinceTurnedOff, UiText.SinceTurnedOffHint),
        DifferenceKind.TurnedOn => (UiText.SinceTurnedOn, UiText.SinceTurnedOnHint),
        DifferenceKind.Changed => (UiText.SinceChanged, UiText.SinceChangedHint),
        DifferenceKind.Gone => (UiText.SinceGone, UiText.SinceGoneHint),
        DifferenceKind.NotHere => (UiText.SinceNotHere, UiText.SinceNotHereHint),
        DifferenceKind.NoSuchSwitch => (UiText.SinceNoSuchSwitch, UiText.SinceNoSuchSwitchHint),
        _ => (UiText.SinceNew, UiText.SinceNewHint),
    };

    /// <remarks>What is here is called as it is here, and of the rest what is written tells what it is: a name that the file only gives beside it may lie.</remarks>
    public static string NameOf(CopyDifference difference) => difference.NameHere ?? difference.Item?.Name ?? (difference.OfClass.Count > 0 ? Wording.NamesOf(difference.OfClass.Select(item => item.Name)) : difference.Copied switch
    {
        CopiedPackaged packaged => UiText.ClassNamed(ClassIds.Text(packaged.ClassId)),
        CopiedClassic classic => classic.Name,
        CopiedNewFile file => file.Extension,
        CopiedFile file => file.Path,
        CopiedOpenWith program => program.Name,
        CopiedModern modern => modern.Name,
        CopiedStoreCommand command => command.Name,
        CopiedBlock block => UiText.CopiedClass(block.Blocked[0].Value.Name),
        CopiedPolicy { Policy: MenuPolicy.NoDrivesInSendTo } => UiText.DrivesInSendTo,
        CopiedPolicy => UiText.StoreInOpenWith,
        CopiedFirstMenu => UiText.CopiedFirstMenu,
        CopiedOrder => UiText.CopiedOrder,
        CopiedAppMenu app => UiText.EntriesOf(app.App),
        CopiedMenuSwitch option when MenuSwitch.Of(option.Switch) is { } known => known.FamilyName ?? (option.Name is { Length: > 0 } name ? UiText.NameWithSubjects(name, known.Name) : Wording.Of(known)),
        _ => UiText.CopiedOwnMenu,
    });

    /// <summary>What the differences of one thing say together.</summary>
    /// <param name="thing">See <see cref="CopyComparison.Things"/>.</param>
    public static string DescriptionOf(IReadOnlyList<CopyDifference> thing)
    {
        if (thing is [var only])
            return DescriptionOf(only);

        var items = thing.Select(difference => difference.Item!).ToList();
        var places = Wording.PlacesOf(items);
        return DescriptionOf(thing[0], UiText.Listed(items.Select(item => item.Menu).Distinct().Order().Select(Wording.Of)), places.Length > 0 ? places : Wording.NamesOf(items.Select(Wording.SubjectOf).Where(subject => subject.Length > 0)));
    }

    /// <summary>The app and the menu, or what a setting was.</summary>
    public static string DescriptionOf(CopyDifference difference) => difference switch
    {
        { Item: { } item } => DescriptionOf(difference, Wording.MenuOf(item), Wording.SubjectOf(item)),
        { OfClass: [_, ..] items, Copied: var copied } => Joined(
            " · ", Wording.NamesOf(items.Select(Wording.AppOf)), Wording.NamesOf(items.Select(Wording.MenuOf)), UiText.WasInCopy(copied is CopiedPackaged { Blocked: [] } ? UiText.StateOn : UiText.StateOff)),
        // Of one that is not here nothing but this would be restored.
        { Copied: CopiedPackaged packaged } => Joined(
            " · ", UiText.WasInCopy(packaged.Blocked.Count > 0 ? UiText.StateOff : UiText.StateOn), UiText.NameInCopy(UiText.NameWithSubjects(packaged.Name, Joined(", ", packaged.App, packaged.Item.Split('\\')[0])))),
        { Copied: CopiedClassic classic, Place: { } place } => Joined(" · ", Wording.Of(classic.Folder.EndsWith("DragDropHandlers", StringComparison.Ordinal) ? MenuKind.Dragging : MenuKind.Classic), Wording.Of(place), SubmenuOf(difference), classic.IsOnlyMark ? UiText.WasInCopy(UiText.StateOff) : ""),
        { Copied: CopiedNewFile } => UiText.NewFiles,
        // The switch of the app says what is shown, the policy what is not.
        { Copied: CopiedPolicy policy } => UiText.WasInCopy(policy.IsSet ? UiText.StateOff : UiText.StateOn),
        { Copied: CopiedFirstMenu first } => UiText.WasInCopy(Wording.Of(first.Menu)),
        { Copied: CopiedOrder order } => UiText.WasInCopy(order.IsKept ? UiText.OrderWasKept : UiText.OrderWasNotKept),
        { Copied: CopiedModernMenu } => UiText.CopiedOwnMenuHint,
        { Copied: CopiedMenuSwitch option } => Joined(
            " · ", UiText.WasInCopy(StateOf(option)), difference.NameHere is null && MenuSwitch.Of(option.Switch) is { FamilyName: not null } && option.Name is { Length: > 0 } name ? UiText.NameInCopy(name) : ""),
        { Copied: CopiedAppMenu app } => UiText.WasInCopy(UiText.EntriesCount(app.Switches.Count(option => option.IsOn && !IsSubmenu(app, option)), app.Switches.Count(option => !IsSubmenu(app, option)))),
        _ => "",
    };

    private static string DescriptionOf(CopyDifference difference, string menus, string subject) => Joined(
        " · ", Wording.AppOf(difference.Item!), menus, subject, SubmenuOf(difference), difference.NameHere is null || difference.NameHere == difference.Item!.Name ? "" : UiText.NameInCopy(difference.Item!.Name));

    private static string SubmenuOf(CopyDifference difference) => difference.Submenus.Count > 0 ? UiText.InSubmenu(Wording.NamesOf(difference.Submenus.Select(submenu => submenu.Name))) : "";

    private static string StateOf(CopiedMenuSwitch option) =>
        MenuSwitch.Of(option.Switch)?.FamilyName is null ? (option.IsOn ? UiText.StateOn : UiText.StateOff) : option.IsOn ? UiText.InMainMenu : UiText.UnderAppExtensions;

    private static bool IsSubmenu(CopiedAppMenu app, CopiedSwitch option) => KnownAppMenus.All.Any(menu => menu.App == app.App && menu.Submenu is { } submenu && submenu.Value == option.Value && submenu.Bits == option.Bits);

    /// <summary>Why it cannot be picked; empty when it can.</summary>
    public static string ReasonOf(CopyDifference difference) => difference switch
    {
        { CanBeRestored: true } => "",
        { OnlyFor: CommandMenus.Modern } => UiText.OnlyInModernMenu,
        { OnlyFor: CommandMenus.Classic } => UiText.OnlyInClassicMenu,
        { Kind: DifferenceKind.New } => UiText.IsOffAlready,
        { Kind: DifferenceKind.NoSuchSwitch } => "", // the group says it
        { Copied: CopiedOrder } => UiText.CannotKeepOrderYet,
        { Kind: DifferenceKind.NotHere, Writes.Count: 0 } => UiText.CannotPutBack,
        _ => UiText.CannotWriteThere,
    };

    private static string Joined(string separator, params string?[] texts) => string.Join(separator, texts.Where(text => !string.IsNullOrEmpty(text)));

    private static string TimeOf(CopyOrigin origin) => origin.Time.LocalDateTime.ToString("g", CultureInfo.CurrentCulture);

    public static string StartsOf(IReadOnlyList<CopyDifference> thing) => string.Join(Environment.NewLine, thing.SelectMany(difference => difference.Starts).Distinct().Select(ChangeWording.Of));
}
