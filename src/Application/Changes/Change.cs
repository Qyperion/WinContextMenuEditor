using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Policies;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Changes;

public enum ChangeKind
{
    TurnOn,
    TurnOff,

    /// <summary>It is off for everybody who has it, and not only for this user.</summary>
    TurnOffForAllUsers,

    /// <summary>The class of the item is blocked for the user, wherever it is used.</summary>
    Block,
    BlockForAllUsers,
    Delete,

    /// <summary>A command, a submenu or a separator is new.</summary>
    Add,
    Edit,

    /// <summary>An entry of a submenu changes places with others.</summary>
    Move,
    OpenModernMenuFirst,
    OpenClassicMenuFirst,

    /// <summary>The submenu "New" keeps its order from now on.</summary>
    KeepOrder,
    LetGoOfOrder,

    /// <summary>What Windows gives a new user is back.</summary>
    BringBackSendTo,
    BringBackWinX,

    /// <summary>The drives are left out of "Send to", for all users.</summary>
    HideDrives,
    ShowDrives,

    /// <summary>"Open with" no longer offers to look in the Store, for all users.</summary>
    HideStore,
    OfferStore,

    /// <summary>Items are again what they are in a copy.</summary>
    Restore,

    /// <summary>An app keeps what its extension adds in a submenu.</summary>
    PutIntoSubmenu,
    TakeOutOfSubmenu,

    /// <summary>What the user had turned off is off again after something else had turned it on.</summary>
    TurnOffAgain,

    /// <summary>One of <see cref="MenuSwitch.OfMenu"/> is moved. The subject is its name, for the window to say in its own language.</summary>
    SwitchOn,
    SwitchOff,

    /// <summary>The commands of a package are in the main menu from now on, or under "App extensions". Without a subject they are the user's own.</summary>
    PutIntoMainMenu,
    PutUnderExtensions,

    /// <summary>What kept the modern menu from opening is gone. Everything is switched as before.</summary>
    PutRight,

    /// <summary>Commands of the classic menu are shown to the user only while Shift is held down from now on, or always again.</summary>
    ShowOnlyWithShift,
    ShowAlways,
}

public enum ChangeState
{
    /// <summary>Recorded, but not known to have come to its end.</summary>
    Started,
    Done,
    Undone,
}

/// <summary>What the user asked for as a list of writes, not made yet.</summary>
/// <param name="Subject">The item or the app the change is about; empty when there is none.</param>
/// <param name="Items">The items the user asked to change.</param>
/// <param name="AlsoAffected">Other items that change with them, since they share a class.</param>
public sealed record ChangePlan(
    ChangeKind Kind, string Subject, IReadOnlyList<MenuItem> Items, IReadOnlyList<ChangeWrite> Writes, IReadOnlyList<MenuItem> AlsoAffected)
{
    /// <summary>How many things the user asked for, items or not.</summary>
    public int ItemCount { get; init; } = Items.Count;

    public bool NeedsAdministrator => Writes.NeedAdministrator;

    /// <summary>True when it applies to all users in one part and only to this one in another.</summary>
    public bool IsForAllInPart => NeedsAdministrator && Writes.Any(write => !write.IsOfMachine);

    /// <summary>True when the same is done to several items: whoever asks for that wants to see which they are first, and not the keys of each. What comes
    /// from a copy is another matter.</summary>
    public bool IsOfSeveral => Items.Count > 1 && Kind is ChangeKind.TurnOn or ChangeKind.TurnOff or ChangeKind.TurnOffForAllUsers or ChangeKind.TurnOffAgain or ChangeKind.Delete or ChangeKind.ShowOnlyWithShift or ChangeKind.ShowAlways;

    /// <summary>True when a file says what is written, and not the user.</summary>
    public bool IsFromCopy { get; init; }

    /// <summary>True when the app is being removed. No command of it may stay then, and a double-click may do again what it would do without them.</summary>
    public bool IsForRemoval { get; init; }

    /// <summary>What comes from a copy and may run from now on.</summary>
    public IReadOnlyList<Started> Starts { get; init; } = [];

    /// <summary>What the user asked to change as well, but what stays as it is: this app may not or cannot do that to it.</summary>
    public IReadOnlyList<MenuItem> LeftAlone { get; init; } = [];

    /// <summary>True when some of that is what a double-click does.</summary>
    public bool KeepsDoubleClick { get; init; }

    /// <summary>What was to be deleted because the program behind it was gone, and stays because it is there again.</summary>
    public IReadOnlyList<MenuItem> CameBack { get; init; } = [];

    /// <summary>What the user has read of the items where that is not what the menus were found to call them, by the ids of these.</summary>
    public IReadOnlyDictionary<string, string> Names { get; init; } = new Dictionary<string, string>();

    /// <summary>The ids of the known items the user has read instead of the items; null when it was not about those. Their names are texts of this app,
    /// which speaks another language when the user wants it to.</summary>
    public IReadOnlyList<string>? KnownItems { get; init; }

    /// <summary>The commands that stay on, but disappear from the classic menu, each with the places it disappears from.</summary>
    public IReadOnlyList<PackagedCommand> LeftOut { get; init; } = [];

    /// <summary>What is gone with the classes it blocks, beside the items they are behind.</summary>
    public IReadOnlyList<ClassUse> AlsoLost =>
    [
        .. Writes.OfType<ValueWrite>().Where(write => write is { Key.IsBlockedClasses: true, After: not null })
            .Select(write => ClassIds.Parse(write.Name) is { } classId ? ClassUses.Of(classId) : null).OfType<ClassUse>().Distinct(),
    ];

    /// <summary>True when more than items is lost with the classes it blocks, and to turn the items off would take only them away. A command of a package
    /// is turned off by its class too, and one that is locked not at all.</summary>
    public bool CanTurnOffInstead => AlsoLost.Count > 0 && Kind is ChangeKind.Block or ChangeKind.BlockForAllUsers
        && Items.All(item => item is ShellExtension { CanBeSwitched: true, State: not MenuItemState.Disabled });

    /// <summary>True when an item of an app changes that the user did not ask about.</summary>
    public bool ReachesOtherApps => AlsoAffected.Any(other =>
        Items.All(item => !string.Equals(item.Owner.Name, other.Owner.Name, StringComparison.OrdinalIgnoreCase)));

    public string NameOf(MenuItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return Names.GetValueOrDefault(item.Id, item.Name);
    }

    /// <summary>The change as the history is to keep it. The user reads the names of now, but these are texts of this app or of Windows, which may both speak
    /// another language tomorrow: so it keeps what the items are registered by, and beside that which name it was.</summary>
    internal Change ToKeep(Guid id, DateTimeOffset time)
    {
        var kept = Items.Select(item => Names.TryGetValue(item.Id, out var read) ? (Name: read, KnownAs: null) : (Name: item.RegisteredName, item.KnownAs))
            .DistinctBy(item => (item.Name.ToUpperInvariant(), item.KnownAs)).ToList();
        var ofSubject = ItemCount == 1 && Items.FirstOrDefault(item => item.KnownAs is not null && item.Name == Subject && !Names.ContainsKey(item.Id)) is { } only ? only : null;
        var areSeveral = Items.Count > 1 && ItemCount > 1;
        return new Change(
            id, time, Kind, ofSubject?.RegisteredName ?? Subject, ItemCount, ChangeState.Started, Writes, areSeveral ? kept.ConvertAll(item => item.Name) : null, KnownItems,
            ofSubject is not null ? [ofSubject.KnownAs] : areSeveral && kept.Exists(item => item.KnownAs is not null) ? kept.ConvertAll(item => item.KnownAs) : null);
    }
}

/// <summary>A change as the history keeps it.</summary>
/// <param name="ItemCount">The items it was asked for.</param>
/// <param name="Subject">The item or the app; empty for several items that the user has picked.</param>
/// <param name="Writes">From the state before the change to the one after it, also when the change is undone.</param>
/// <param name="ItemNames">What the items are called, each name once; null for a single one, and in the records of older versions.</param>
/// <param name="KnownItems">See <see cref="ChangePlan.KnownItems"/>. The names of then are recorded as well: a later version may not know them.</param>
/// <param name="KnownNames">For each of the names, or for the subject when there are none, which of <see cref="Names.KnownNames"/> the user has read in its place;
/// null for one they have read as it is. Null altogether when there is nothing of that, and in the records of older versions.</param>
public sealed record Change(
    Guid Id, DateTimeOffset Time, ChangeKind Kind, string Subject, int ItemCount, ChangeState State, IReadOnlyList<ChangeWrite> Writes, IReadOnlyList<string>? ItemNames = null,
    IReadOnlyList<string>? KnownItems = null, IReadOnlyList<string?>? KnownNames = null)
{
    /// <summary>False for what the way back leaves out, so that nothing would come of it: see <see cref="ArrangedMenu.WithoutBreaking"/>.</summary>
    public bool CanBeUndone => Kind is not ChangeKind.PutRight;

    /// <summary>For whom it turns something off, as far as the writes tell.</summary>
    public ChangeReach Reach
    {
        get
        {
            if (Writes.NeedAdministrator)
                return Writes.All(write => write.IsOfMachine) ? ChangeReach.ForAllUsers : ChangeReach.NotTold;

            // What only this user has is turned off in its own key or beside it. One of all users gets a key of theirs for nothing but the mark.
            var made = Writes.OfType<KeyWrite>().Where(write => write is { Before: null, After.IsEmpty: true }).Select(write => write.Key).ToHashSet();
            var values = Writes.OfType<ValueWrite>().ToList();
            return values.Count > 0 && values.TrueForAll(write => write.Key.IsBlockedClasses || (made.Contains(write.Key) && UserMarks.Hides(write.Key, write.Name, write.After))) ? ChangeReach.ForUser : ChangeReach.NotTold;
        }
    }

    /// <summary>Explorer reads which menu to open and which classes are blocked only when it starts, and the library of an app may read its
    /// settings only when Explorer loads it. The files of Send to and Win+X are read each time.</summary>
    public bool NeedsExplorerRestart => Writes.OfType<RegistryWrite>().Any(IsReadAtStart);

    /// <summary>Which of the menus shows the change only after Explorer was started again. The menu that the user can arrange asks each time it opens which
    /// classes are blocked, and has nothing but commands of packages; the classic one still knows them from the start of Explorer. To have it open first again
    /// takes no restart either, but the other way round does.</summary>
    /// <param name="catalog">The menus the change was made to.</param>
    public RestartNeed RestartNeedIn(MenuCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var late = (State is ChangeState.Undone ? Writes.Reversed : Writes).OfType<RegistryWrite>().Where(write => IsReadAtStart(write) && (catalog.Arrangement is null || !FirstMenu.GivesBack(write))).ToList();
        if (late.Count == 0)
            return RestartNeed.None;

        var packaged = catalog.Arrangement is null ? [] : catalog.Items.OfType<PackagedCommand>().Select(command => command.ClassId).Append(OwnPackage.Class).ToHashSet();
        return late.TrueForAll(write => write.Key.IsBlockedClasses && (write is not ValueWrite { Name: var name } || (ClassIds.Parse(name) is { } classId && packaged.Contains(classId))))
            ? RestartNeed.OnlyForClassicMenu : RestartNeed.ForAll;
    }

    private static bool IsReadAtStart(RegistryWrite write) => write.Key.IsBlockedClasses || FirstMenu.Decides(write.Key)
        || Enum.GetValues<MenuPolicy>().Any(policy => write.Key == policy.KeyIn(write.Key.Hive)) || KnownAppMenus.AreReadOnce(write.Key);
}

/// <summary>For whom something is turned off.</summary>
public enum ChangeReach
{
    /// <summary>It is there for nobody else, or a part of it is turned off for all.</summary>
    NotTold,

    /// <summary>Others who use the computer still have it.</summary>
    ForUser,
    ForAllUsers,
}

/// <summary>What a change needs a restart of Explorer for.</summary>
public enum RestartNeed
{
    None,

    /// <summary>The modern menu shows it at once.</summary>
    OnlyForClassicMenu,
    ForAll,
}

/// <summary>Undoes a change, or makes an undone one again.</summary>
/// <param name="Writes">What there is to write. It may be less than the change wrote: a part may be back already.</param>
/// <param name="Conflicts">The keys and files that no longer hold what the app wrote; what they hold now would be lost.</param>
/// <param name="Result">The change as the history keeps it afterwards.</param>
public sealed record Replay(Change Change, IReadOnlyList<ChangeWrite> Writes, IReadOnlyList<string> Conflicts, Change Result)
{
    /// <summary>True when a part of the change stays as it is, since Windows takes the switches of its menu from nobody else by now.</summary>
    public bool LeavesSwitches { get; init; }

    /// <summary>True when somebody else has written to what is there still, and going on would undo that too. An item that is only gone is another matter.</summary>
    public bool Overwrites { get; init; }

    /// <summary>True when nothing is left of what the change was about.</summary>
    public bool IsOfNothing { get; init; }
}
