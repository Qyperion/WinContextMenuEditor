using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Arranging;

/// <summary>Reads and moves the switches of the modern menu that the user can arrange. The menu heeds a change the next time it opens.</summary>
/// <remarks>Each method fails with an <see cref="UnauthorizedAccessException"/> when one of the keys may not be read.</remarks>
public sealed class ArrangedMenu(IRegistry registry)
{
    internal const string Value = "Enabled";
    private const string ValueForAll = "DefaultEnabled";

    /// <summary>What a group of switches has once Windows has taken it over to where it protects it.</summary>
    private const string TakenOver = "IntegrityInitialized";

    /// <summary>What Windows puts beside a protected value. This app only looks whether it is there.</summary>
    private const string Hash = "Enabled_Hash";

    internal static readonly RegistryLocation Key = new(Hive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\ContextMenu");

    private static readonly RegistryLocation Preferences = Key.Child("Preferences");

    private static readonly RegistryLocation ProtectedPreferences = Key.Child("Preferences2");

    /// <summary>What Windows itself puts into the main menu. The menu writes it anew, so it is only read.</summary>
    private static readonly RegistryLocation OfWindows = Key.Child("DefaultState");

    /// <summary>True once the menu has opened for this user: it writes one of these then. The version of Windows does not tell, since the menu is
    /// switched on for one computer after another.</summary>
    public bool IsLive => registry.Read(OfWindows) is not null || registry.Read(Preferences)?.Values.ContainsKey("CustomizeMenuTipSessionCount") is true;

    /// <summary>True when what another program writes has no effect any more.</summary>
    public bool IsProtected => registry.Read(ProtectedPreferences) is not null;

    /// <param name="ownFamilyName">That of the registered package of this app; null for none.</param>
    /// <returns>Null where Windows has no such menu.</returns>
    public MenuArrangement? Read(string? ownFamilyName) => !IsLive ? null : new MenuArrangement(
        [.. MenuSwitch.OfMenu.Select(StateOf)],
        IsProtected,
        ownFamilyName is null ? null : PlaceOfOwn(StateOf(MenuSwitch.OfExtensions(ownFamilyName))))
    {
        Others = [.. MenuSwitch.OfCommands.Concat(Extensions(ProtectedPreferences, Preferences, OfWindows)).Select(StateOf)],
    };

    /// <summary>Where the own commands of the user will be once they are let in.</summary>
    /// <returns>Null when somebody has said that before: there they go again.</returns>
    public ArrangedPlace? PlaceOfOwnFirst =>
        Extensions(ProtectedPreferences, Preferences).Any(option => OwnPackage.IsFamily(option.FamilyName!) && StateOf(option).IsSet) ? null
        : IsProtected ? ArrangedPlace.Submenu
        : ArrangedPlace.MainMenu;

    public MenuSwitchState StateOf(MenuSwitch option)
    {
        ArgumentNullException.ThrowIfNull(option);

        var (key, stored) = Stored(option);
        if (IsNumber(stored))
            return new MenuSwitchState(option, stored!.Number is not 0, key, IsSet: true, IsBroken: false);

        var (forAll, pinned) = (Preferences.In(Hive.LocalMachine).Child(option.Name), option.FamilyName is null ? null : registry.Read(OfWindows.Child(option.Name))?.Values.GetValueOrDefault(Value));
        var byDefault = IsNumber(pinned) ? pinned : registry.Read(forAll)?.Values.GetValueOrDefault(ValueForAll);
        return new MenuSwitchState(option, IsNumber(byDefault) ? byDefault!.Number is not 0 : option.IsOnByDefault, forAll, IsSet: false, IsBroken: stored is not null && !IsProtected);
    }

    /// <summary>Where the menu has the commands of a package.</summary>
    public ArrangedPlace PlaceOf(string familyName) => PlaceOf(StateOf(MenuSwitch.OfExtensions(familyName)));

    private OwnCommandsPlace PlaceOfOwn(MenuSwitchState state) => new(state.Switch.FamilyName!, PlaceOf(state), state.IsSet) { Problem = state.Problem };

    private ArrangedPlace PlaceOf(MenuSwitchState extensions) =>
        extensions.IsOn ? ArrangedPlace.MainMenu
        : StateOf(MenuSwitch.ShowExtensions).IsOn ? ArrangedPlace.Submenu
        : ArrangedPlace.Nowhere;

    /// <summary>What the user has set. Where the own commands of the user are is not among it.</summary>
    internal IEnumerable<MenuSwitchState> SetByUser() => MenuSwitch.OfMenu.Concat(MenuSwitch.OfCommands)
        .Concat(Extensions(ProtectedPreferences, Preferences).Where(option => !OwnPackage.IsFamily(option.FamilyName!)))
        .Select(StateOf).Where(state => state.IsSet);

    /// <summary>Moves one of the switches of the menu itself.</summary>
    /// <exception cref="ProtectedMenuException"/>
    public ChangePlan Switch(MenuSwitch option, bool isOn)
    {
        ArgumentNullException.ThrowIfNull(option);

        var writes = new WriteList(registry);
        Set(writes, option, isOn);
        return new ChangePlan(isOn ? ChangeKind.SwitchOn : ChangeKind.SwitchOff, option.Name, Items: [], writes.Writes, AlsoAffected: []) { ItemCount = 1 };
    }

    /// <summary>Takes away a value that keeps the modern menu from opening. It says nothing, so the same counts without it.</summary>
    /// <param name="subject">See <see cref="Place"/>. For a switch of the menu itself its name.</param>
    /// <exception cref="ProtectedMenuException"/>
    internal ChangePlan PutRight(MenuSwitch option, string subject, IReadOnlyList<MenuItem> items)
    {
        if (IsProtected)
            throw new ProtectedMenuException();

        var writes = new WriteList(registry);
        if (StateOf(option).IsBroken)
            Forget(writes, option);
        return new ChangePlan(ChangeKind.PutRight, subject, items, writes.Writes, AlsoAffected: []) { ItemCount = 1 };
    }

    /// <summary>Puts all commands of a package into the main menu, or under "App extensions".</summary>
    /// <param name="subject">What the history calls them; empty for the own commands of the user.</param>
    /// <exception cref="ProtectedMenuException"/>
    internal ChangePlan Place(string familyName, bool isInMainMenu, string subject, IReadOnlyList<MenuItem> items)
    {
        var writes = new WriteList(registry);
        Set(writes, MenuSwitch.OfExtensions(familyName), isInMainMenu);
        return PlacePlan(writes, isInMainMenu, subject, items);
    }

    /// <summary>Puts the own commands of the user into the main menu, unless somebody has said before where they are to be. Windows may bring this menu on
    /// any day, so they are put there also where it is not live yet.</summary>
    internal ChangePlan PlaceOwnFirst(string familyName)
    {
        var (writes, option) = (new WriteList(registry), MenuSwitch.OfExtensions(familyName));
        if (!IsProtected && !StateOf(option).IsSet)
            Write(writes, option, isOn: true);
        return PlacePlan(writes, isInMainMenu: true, subject: "", items: []);
    }

    /// <summary>Has a package with another family name take the place of one that was there before.</summary>
    /// <param name="isGone">False as long as that one may still be in the menu.</param>
    internal ChangePlan CarryOwn(string from, string to, bool isGone)
    {
        var (writes, before) = (new WriteList(registry), StateOf(MenuSwitch.OfExtensions(from)));
        if (!IsProtected && before.IsSet)
        {
            if (isGone)
                Forget(writes, before.Switch);
            Write(writes, MenuSwitch.OfExtensions(to), before.IsOn);
        }

        return PlacePlan(writes, before.IsOn, subject: "", items: []);
    }

    /// <summary>Takes away what says where the own commands of the user are.</summary>
    internal ChangePlan ForgetOwn()
    {
        var writes = new WriteList(registry);
        ForgetOwn(writes);
        return PlacePlan(writes, isInMainMenu: false, subject: "", items: []);
    }

    /// <inheritdoc cref="ForgetOwn()"/>
    /// <remarks>For whichever package of this app: with a certificate it has another family name than without, and it may be gone already.</remarks>
    internal static void ForgetOwn(WriteList writes)
    {
        var menu = new ArrangedMenu(writes.Registry);
        if (menu.IsProtected)
            return;

        foreach (var family in menu.FamiliesIn(Preferences).Where(OwnPackage.IsFamily).ToList())
            Forget(writes, MenuSwitch.OfExtensions(family));
    }

    /// <summary>Writes nothing when it is so already, or where Windows has no such menu.</summary>
    /// <exception cref="ProtectedMenuException"/>
    internal static void Set(WriteList writes, MenuSwitch option, bool isOn)
    {
        var menu = new ArrangedMenu(writes.Registry);
        if (!menu.IsLive || menu.StateOf(option) is { IsBroken: false } state && state.IsOn == isOn)
            return;

        if (menu.IsProtected)
            throw new ProtectedMenuException();
        Write(writes, option, isOn);
    }

    /// <summary>The key a switch is moved by, whether it is there or not.</summary>
    internal static RegistryLocation KeyOfUser(MenuSwitch option) => Preferences.Child(option.Name);

    /// <summary>The switch that a key of the user belongs to.</summary>
    /// <returns>Null for any other key, that of a protected switch as well: nobody but Windows writes there.</returns>
    internal static MenuSwitch? SwitchAt(RegistryLocation key) =>
        key.Hive == Preferences.Hive && key.Path.StartsWith($@"{Preferences.Path}\", StringComparison.OrdinalIgnoreCase) ? MenuSwitch.Of(key.Path[(Preferences.Path.Length + 1)..]) : null;

    /// <summary>True for a write that moves a switch as the page of Windows does, and not that of the user's own commands: a copy knows nothing of these.</summary>
    internal static bool IsSwitched(ValueWrite write) =>
        SwitchAt(write.Key) is { } option && (option.FamilyName is not { } family || !OwnPackage.IsFamily(family)) && string.Equals(write.Name, Value, StringComparison.OrdinalIgnoreCase) && IsNumber(write.After) && write.After!.Number is 0 or 1;

    /// <summary>True for a write that only the switches need, the keys on the way to them included.</summary>
    internal static bool IsOfSwitches(ChangeWrite write) => write is RegistryWrite { Key: var key } && key.Hive == Key.Hive && MenuKeys.IsAtOrIn(key, Key);

    /// <summary>True for one that has an effect: a key with nothing in it has none.</summary>
    internal static bool MovesSwitch(ChangeWrite write) => IsOfSwitches(write) && write is not KeyWrite { Before: null or { IsEmpty: true }, After: null or { IsEmpty: true } };

    /// <summary>The same write, but nothing is put back that would keep the modern menu from opening: without it the same counts.</summary>
    internal static ChangeWrite WithoutBreaking(ChangeWrite write) =>
        write is ValueWrite { After: { } after } value && !IsNumber(after) && SwitchAt(value.Key) is not null ? value with { After = null } : write;

    private static ChangePlan PlacePlan(WriteList writes, bool isInMainMenu, string subject, IReadOnlyList<MenuItem> items) =>
        new(isInMainMenu ? ChangeKind.PutIntoMainMenu : ChangeKind.PutUnderExtensions, subject, items, writes.Writes, AlsoAffected: []) { ItemCount = Math.Max(items.Count, 1) };

    /// <summary>A value of any other type would keep the modern menu from opening.</summary>
    private static void Write(WriteList writes, MenuSwitch option, bool isOn) => writes.Set(Preferences.Child(option.Name), Value, RegistryValue.OfNumber(isOn ? 1 : 0));

    /// <summary>Leaves no empty keys behind: they were made for the value.</summary>
    private static void Forget(WriteList writes, MenuSwitch option)
    {
        var key = KeyOfUser(option);
        writes.Set(key, Value, value: null);
        for (var empty = key; empty != Key.Parent && RegistryTree.Read(writes.Registry, empty) is { IsEmpty: true }; empty = empty.Parent!)
            writes.Delete(empty);
    }

    /// <summary>What is stored for the user, in the key whose value counts, or would if there were one.</summary>
    private (RegistryLocation Key, RegistryValue? Value) Stored(MenuSwitch option)
    {
        if (IsProtected)
        {
            var key = ProtectedPreferences.Child(option.Name);
            var values = registry.Read(key)?.Values;

            // Without a hash Windows takes it for that of another program. The switches of the menu itself have none.
            if (values?.GetValueOrDefault(Value) is { } value && (option.Group is null || values.ContainsKey(Hash)))
                return (key, value);

            // Of a group that was taken over Windows no longer looks at the old place.
            if (option.Group is { } group && registry.Read(ProtectedPreferences.Child(group))?.Values.ContainsKey(TakenOver) is true)
                return (key, null);
        }

        return (KeyOfUser(option), registry.Read(KeyOfUser(option))?.Values.GetValueOrDefault(Value));
    }

    /// <summary>The switches of the packages there is a key for, each once.</summary>
    private IEnumerable<MenuSwitch> Extensions(params RegistryLocation[] places) => places.SelectMany(FamiliesIn).Distinct(StringComparer.OrdinalIgnoreCase)
        .Select(family => MenuSwitch.Of($@"{MenuSwitch.Extensions}\{family}")).OfType<MenuSwitch>();

    private IReadOnlyList<string> FamiliesIn(RegistryLocation preferences) => registry.Read(preferences.Child(MenuSwitch.Extensions))?.SubKeys ?? [];

    /// <summary>Windows takes nothing else: neither a text nor a longer number.</summary>
    private static bool IsNumber(RegistryValue? value) => value is { Type: RegistryValueType.Number, Number: not null };
}
