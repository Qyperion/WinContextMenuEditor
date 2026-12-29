namespace WinContextMenuEditor.Domain;

public enum MenuItemState
{
    Enabled,
    Disabled,

    /// <summary>No mark was found, but not every place for one could be read.</summary>
    Unknown,
}

/// <summary>Why this app does not change an item.</summary>
public enum ItemLock
{
    /// <summary>It is what a double-click on the files, the folders or the drives does.</summary>
    OpensFiles,

    /// <summary>It belongs to all users, and to files that are programs or start some: whoever changes it runs code as anybody. That it is off for one
    /// user is another matter.</summary>
    RunsPrograms,

    /// <summary>It belongs to all users, in a place this app writes to for no more than the current one.</summary>
    OfAllUsers,

    /// <summary>It is a file of its own that is too large for the history, so a change could not be undone.</summary>
    TooLarge,

    /// <summary>Windows takes it from nobody but its own page of settings.</summary>
    OnlyInWindows,

    /// <summary>The app of a package brings it, and Windows has no switch for it.</summary>
    OnlyWithItsApp,

    /// <summary>The code of Windows puts it into the menu, whatever is registered, and asks nothing that a program could set.</summary>
    KeptByWindows,

    /// <summary>The same, but Windows leaves it out once the apps it is there for are all off in its settings.</summary>
    UntilItsAppsAreOff,
}

public abstract record MenuItem
{
    /// <summary>Tells the item from all others, and is the same in every reading.</summary>
    public abstract string Id { get; }

    /// <summary>What the user reads: the item's text, or the closest name there is when only the item's own code could tell the text.</summary>
    public required string Name { get; init; }

    /// <summary>What Windows knows it by. The same as <see cref="Name"/>, but for an item this app has a plainer name for: that one may be in another
    /// language tomorrow, so whatever is kept of an item is kept by this one.</summary>
    public string RegisteredName { get => field ?? Name; init; }

    /// <summary>Which of the names of this app is in <see cref="Name"/>; null when it is the one of Windows.</summary>
    public string? KnownAs { get; init; }

    /// <summary>What this app calls it in its own language, where <see cref="Name"/> is a text of Windows, which may speak another. Null when that is the same.</summary>
    public string? OtherName { get; init; }

    public required OwnerApp Owner { get; init; }

    public IconSource? Icon { get; init; }

    public abstract IReadOnlyList<MenuPlace> Places { get; }

    public IReadOnlyList<DisableMark> DisableMarks { get; init; } = [];

    public IReadOnlyList<ReadProblem> Problems { get; init; } = [];

    /// <summary>True for an item that does not work now, though what its own key names is there: the key of the same name in the other hive
    /// comes before it, or the user has a class of their own in the place of the one of all users.</summary>
    public bool WorksAlone { get; init; }

    /// <summary>False when a key that may hold a mark could not be read.</summary>
    public bool AreMarksComplete { get; init; } = true;

    /// <summary>Null when the item can be changed.</summary>
    public ItemLock? Lock { get; init; }

    /// <summary>True when Windows starts what is behind it with the rights of an administrator.</summary>
    public bool AsAdministrator { get; init; }

    /// <summary>True for a file that is turned off: it is hidden, or has a name the menu passes over.</summary>
    public bool IsFileAside { get; init; }

    public MenuItemState State =>
        DisableMarks.Count > 0 || IsFileAside ? MenuItemState.Disabled
        : AreMarksComplete ? MenuItemState.Enabled
        : MenuItemState.Unknown;
}

/// <summary>A command or a submenu whose settings are in a key, in whichever menu it is.</summary>
public interface IKeyedCommand
{
    RegistryLocation Key { get; }

    /// <summary>The command line as stored, with its variables.</summary>
    string? Command { get; }

    bool OpensSubmenu { get; }
}

/// <summary>An item of the classic menu, registered by a key of its own.</summary>
public abstract record ClassicMenuItem : MenuItem
{
    public required MenuPlace Place { get; init; }

    public required RegistryLocation Key { get; init; }

    public override string Id => Key.ToString();

    /// <summary>The key of the same name in the other hive, when that registers the item as well. Windows shows both as one item and takes each
    /// value from the current user's key first, so a mark in either key hides the item. A key of the user with nothing else in it is told by
    /// <see cref="MenuItem.DisableMarks"/> alone.</summary>
    public RegistryLocation? OtherHiveKey { get; init; }

    public override IReadOnlyList<MenuPlace> Places => [Place];
}

/// <summary>A command from a <c>shell</c> key.</summary>
public sealed record ShellVerb : ClassicMenuItem, IKeyedCommand
{
    public string? Command { get; init; }

    /// <summary>The class that runs the command in place of the command line.</summary>
    public Guid? HandlerClassId { get; init; }

    /// <summary>True when the code of a class has a part in it: it runs the command, or tells whether it is shown.</summary>
    public bool IsRunByCode { get; init; }

    /// <summary>True when that class also gives the text, each time the menu opens.</summary>
    public bool IsNamedByCode { get; init; }

    public bool OpensSubmenu { get; init; }

    /// <summary>The condition Windows checks before it shows the command, in its own language of queries.</summary>
    public string? Condition { get; init; }

    /// <summary>Shown only when Shift is held down.</summary>
    public bool NeedsShift { get; init; }

    /// <summary>The keys that say so. It takes only one, and it is one of the user alone where they have asked this app for it.</summary>
    public IReadOnlyList<RegistryLocation> ShiftKeys { get; init; } = [];

    /// <summary>True for what is left of a command of all users that this one had shown only with Shift, once its program is gone: Windows goes on to show the
    /// key by its name then.</summary>
    public bool IsOnlyMark { get; init; }

    public bool IsOwn => Key.Name.StartsWith(OwnCommand.KeyPrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>Its key under <c>Software\Classes</c>, the same whichever hive it is in.</summary>
    public string PathInClasses => $@"{Place.ClassKey}\shell\{Key.Name}";
}

/// <summary>A command or a submenu the user made for the modern menu. It has one key for all of its places, in a folder of this app:
/// Windows knows nothing of it, and shows it through the package of the app.</summary>
public sealed record ModernVerb : MenuItem, IKeyedCommand
{
    public required RegistryLocation Key { get; init; }

    public string? Command { get; init; }

    public bool OpensSubmenu { get; init; }

    public required IReadOnlyList<MenuPlace> ShownFor { get; init; }

    /// <summary>The only extensions its files may have; none when it is for files of any.</summary>
    public IReadOnlyList<string> Extensions { get; init; } = [];

    /// <summary>The expression that the names of its files have to match.</summary>
    public string? NamePattern { get; init; }

    /// <summary>The commands of the classic menu it was made from, each by its <see cref="ShellVerb.PathInClasses"/>.</summary>
    public IReadOnlyList<string> TakenFrom { get; init; } = [];

    public override string Id => Key.ToString();

    public override IReadOnlyList<MenuPlace> Places => ShownFor;
}

/// <summary>A command or a submenu the user made with this app. In the classic menu it has a key for each place it is shown for, in
/// the modern one a single key, all of one name; it is one item all the same.</summary>
/// <param name="Parts">At least one, those of the classic menu first. Each is an <see cref="IKeyedCommand"/>.</param>
public sealed record OwnCommand(IReadOnlyList<MenuItem> Parts) : MenuItem
{
    /// <summary>What the names of these keys start with. Nothing else tells them from those of other apps, so nothing else can be
    /// lost.</summary>
    public const string KeyPrefix = "WinContextMenuEditor.";

    /// <summary>The first of its keys.</summary>
    public RegistryLocation Key => ((IKeyedCommand)Parts[0]).Key;

    public override string Id => $@"{Key.Hive}\{Key.Name}";

    public override IReadOnlyList<MenuPlace> Places => [.. Parts.SelectMany(part => part.Places).Distinct()];

    public static OwnCommand Of(IReadOnlyList<MenuItem> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);

        return new OwnCommand(parts)
        {
            Name = parts[0].Name,
            Owner = parts[0].Owner,
            // Only the modern menu may have one for each theme, and its part comes last.
            Icon = parts[^1].Icon ?? parts[0].Icon,
            // It is on for as long as one of its places shows it.
            DisableMarks = parts.All(part => part.State is MenuItemState.Disabled) ? [.. parts.SelectMany(part => part.DisableMarks)] : [],
            Problems = [.. parts.SelectMany(part => part.Problems).DistinctBy(problem => problem.Kind)],
            AreMarksComplete = parts.All(part => part.AreMarksComplete),
            AsAdministrator = parts.Any(part => part.AsAdministrator),
        };
    }
}

/// <summary>A library from <c>shellex\ContextMenuHandlers</c> that adds its items by code, so their texts and number are unknown.</summary>
public sealed record ShellExtension : ClassicMenuItem
{
    public Guid? ClassId { get; init; }

    /// <summary>True when the name of its key is the class. Then Windows asks no value for it, so nothing that is written elsewhere hides it in this
    /// one place.</summary>
    public bool IsNamedByClass => Guid.TryParse(Key.Name, out _);

    /// <summary>True for one from <c>shellex\DragDropHandlers</c>, which adds to the menu that opens where something is dropped that was
    /// dragged with the right button.</summary>
    public bool IsForDragging { get; init; }

    public LibraryFit Fit { get; init; }
}

/// <summary>An item that comes with a package, so that its app is the way to it.</summary>
public interface IOfPackage
{
    InstalledPackage Package { get; }
}

/// <summary>An item a package declares in its manifest. A package may register one class for many places; it is one item, since
/// Windows turns off the class as a whole.</summary>
public abstract record PackagedItem : MenuItem, IOfPackage
{
    public required InstalledPackage Package { get; init; }

    public required Guid ClassId { get; init; }
}

/// <summary>A command of the modern menu.</summary>
public sealed record PackagedCommand : PackagedItem
{
    public override string Id => $"{Package.FamilyName}\\{ClassId:B}";

    public required IReadOnlyList<PackagedVerb> Verbs { get; init; }

    public override IReadOnlyList<MenuPlace> Places => [.. Verbs.Select(verb => verb.Place).Distinct()];

    /// <summary>Where the classic menu does not show the command, though it is on.</summary>
    public IReadOnlyList<LeftOutPlace> LeftOut { get; init; } = [];

    /// <summary>Where the menu that the user can arrange has the command as long as it is on; null where Windows has no such menu.</summary>
    public ArrangedPlace? ArrangedIn { get; init; }
}

/// <summary>Where the menu that the user can arrange has the commands of a package.</summary>
public enum ArrangedPlace
{
    MainMenu,

    /// <summary>One level down, under "App extensions".</summary>
    Submenu,

    /// <summary>It would be in the submenu, but that is switched off: Windows shows the command nowhere, though nobody has turned it off.</summary>
    Nowhere,
}

public sealed record PackagedVerb(MenuPlace Place, string Id);

/// <param name="Because">The name of the turned-off command that keeps Windows from getting to this one.</param>
public sealed record LeftOutPlace(MenuPlace Place, string Because);

/// <summary>A library that adds its items to the classic menu by code, as <see cref="ShellExtension"/> does, but is registered by
/// its package and not by a key.</summary>
public sealed record PackagedExtension : PackagedItem
{
    // The same class may stand behind a command of the modern menu, which is another item.
    public override string Id => $"{Package.FamilyName}\\{(IsForDragging ? "Dragging" : "Classic")}\\{ClassId:B}";

    public required IReadOnlyList<MenuPlace> HandledPlaces { get; init; }

    /// <summary>See <see cref="ShellExtension.IsForDragging"/>.</summary>
    public bool IsForDragging { get; init; }

    public LibraryFit Fit { get; init; }

    public override IReadOnlyList<MenuPlace> Places => HandledPlaces;
}

/// <summary>A command Windows itself puts into the modern menu, kept in its store of commands.</summary>
public sealed record SystemCommand : MenuItem
{
    public required RegistryLocation Key { get; init; }

    /// <summary>The extension of the classic menu that brings the command into the modern one too: whatever turns that off turns this off, and nothing else does. Null for
    /// a command that its key in the store is all there is of.</summary>
    public ShellExtension? MadeBy { get; init; }

    public override string Id => Key.ToString();

    public Guid? HandlerClassId { get; init; }

    public override IReadOnlyList<MenuPlace> Places => [MenuPlace.AllFiles];
}

/// <summary>A command of Windows that the menu which the user can arrange shows or leaves out, by a switch that is in the settings of Windows as
/// well.</summary>
public sealed record SwitchedCommand : MenuItem
{
    /// <summary>The key of the switch. It is there only once the user has moved it.</summary>
    public required RegistryLocation Key { get; init; }

    public override string Id => Key.ToString();

    public required IReadOnlyList<MenuPlace> ShownFor { get; init; }

    /// <summary>Which of the files there have it.</summary>
    public SwitchedFor Files { get; init; }

    public override IReadOnlyList<MenuPlace> Places => ShownFor;
}

/// <summary>The submenu "AI actions" of the modern menu. The code of Windows makes it for these files and asks its apps what to put into it: there is no key of it, and nothing
/// to switch.</summary>
public sealed record ActionsMenu : MenuItem
{
    private static readonly MenuPlace[] Pictures = [new(".jpg"), new(".jpeg"), new(".png")];

    public override string Id => "Windows.Actions";

    public override IReadOnlyList<MenuPlace> Places => Pictures;
}

public enum SwitchedFor
{
    AllFiles,

    /// <summary>Those of a type that has a command to print them.</summary>
    Printable,
    Pictures,
}
