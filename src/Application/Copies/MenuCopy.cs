using System.Text.Json.Serialization;

using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Policies;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Copies;

/// <summary>Everything that can be changed in the menus, as it was at one time: enough to make them the same again, here or on another
/// computer.</summary>
/// <remarks>The names of the kinds and of the properties are in the files of every user: none of them may be changed.</remarks>
public sealed record MenuCopy(CopyOrigin Origin, IReadOnlyList<CopiedItem> Items)
{
    /// <summary>True when it has only what the user chose to give away or to keep: then nothing follows from what is not in it.</summary>
    /// <remarks>Only written when it is so: the seal of a file goes by what is in it, and older ones say nothing of this.</remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsPartial { get; init; }

    /// <summary>True when Windows had the modern menu that the user can arrange there. That menu lacks some commands of Windows, and so does the copy.</summary>
    /// <inheritdoc cref="IsPartial" path="/remarks"/>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool HasArrangedMenu { get; init; }

    /// <summary>True when it says of the items as well that this app leaves alone for all users whether this one has turned them off. Older copies do not,
    /// so nothing follows from that one of these is not in them.</summary>
    /// <inheritdoc cref="IsPartial" path="/remarks"/>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool HasItemsLockedForAll { get; init; }

    /// <summary>The ids of the items that were there, but could not be read whole or put back from a copy. So they are not new. Null when there were none.</summary>
    /// <inheritdoc cref="IsPartial" path="/remarks"/>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public IReadOnlyList<string>? LeftOut { get; init; }
}

/// <param name="Computer">The name of the computer; empty in a copy that is partial, which is made for others.</param>
/// <param name="Windows">The version of Windows, for the user to read.</param>
/// <param name="App">The version of this app.</param>
public sealed record CopyOrigin(DateTimeOffset Time, string Computer, string Windows, string App);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(CopiedClassic), "classic")]
[JsonDerivedType(typeof(CopiedModern), "modern")]
[JsonDerivedType(typeof(CopiedModernMenu), "modernMenu")]
[JsonDerivedType(typeof(CopiedPackaged), "packaged")]
[JsonDerivedType(typeof(CopiedStoreCommand), "storeCommand")]
[JsonDerivedType(typeof(CopiedNewFile), "newFile")]
[JsonDerivedType(typeof(CopiedFile), "file")]
[JsonDerivedType(typeof(CopiedOpenWith), "openWith")]
[JsonDerivedType(typeof(CopiedBlock), "blocked")]
[JsonDerivedType(typeof(CopiedPolicy), "policy")]
[JsonDerivedType(typeof(CopiedFirstMenu), "firstMenu")]
[JsonDerivedType(typeof(CopiedOrder), "orderOfNew")]
[JsonDerivedType(typeof(CopiedAppMenu), "appMenu")]
[JsonDerivedType(typeof(CopiedMenuSwitch), "menuSwitch")]
public abstract record CopiedItem
{
    /// <summary>Tells the item from all others, and is that of the same item as it is now: see <see cref="CopyIds"/>.</summary>
    [JsonIgnore]
    public abstract string Id { get; }
}

/// <summary>A command or an extension of the classic menu, for files of a type and for dragging as well. Windows takes it from two hives
/// at once, so both halves are one item.</summary>
/// <param name="Place">See <see cref="MenuPlace.ClassKey"/>.</param>
/// <param name="Folder">The key in the place that holds the items of this kind.</param>
/// <param name="Parts">At least one. Of an item that is locked for all users it is the key of the user with their mark, and an empty one when they have
/// none.</param>
/// <param name="Blocked">The marks of its class in the lists of blocked classes.</param>
public sealed record CopiedClassic(string Place, string Folder, string Name, IReadOnlyList<CopiedPart> Parts, IReadOnlyList<CopiedMark> Blocked) : CopiedItem
{
    public override string Id => CopyIds.OfClassic(Place, Folder, Name);

    /// <summary>True when it brings nothing but that the item is off for the user.</summary>
    [JsonIgnore]
    public bool IsOnlyMark => Parts is [{ IsForAll: false, IsAside: false, Key: { Values.Count: > 0 } key }] && KeyOf(isForAll: false, isAside: false) is var place
        && CopyKeys.AreMarks(place, key) && !key.Values.All(value => UserMarks.AsksForShift(place, value.Name));

    /// <summary>Where a part of it lies.</summary>
    internal RegistryLocation KeyOf(bool isForAll, bool isAside) => new(
        isForAll ? Hive.LocalMachine : Hive.CurrentUser,
        $@"{RegistryLocation.Classes}\{Place}\{(isAside && Folder.LastIndexOf('\\') is > 0 and var end ? $@"{Folder[..end]}\{HandlerFolder.Aside(Folder[(end + 1)..])}" : Folder)}\{Name}");
}

/// <param name="IsForAll">True for the hive of the machine.</param>
/// <param name="IsAside">True when it lies where Windows does not look.</param>
public sealed record CopiedPart(bool IsForAll, bool IsAside, CopiedKey Key);

/// <summary>A value that turns something off, or adds to what does.</summary>
public sealed record CopiedMark(bool IsForAll, CopiedValue Value);

/// <summary>A command of the user in the modern menu.</summary>
public sealed record CopiedModern(string Name, CopiedKey Key) : CopiedItem
{
    public override string Id => CopyIds.OfModern(Name);
}

/// <summary>The name and the icon of the submenu that holds the commands of the user in the modern menu.</summary>
public sealed record CopiedModernMenu(IReadOnlyList<CopiedValue> Values) : CopiedItem
{
    public override string Id => CopyIds.OfModern("");
}

/// <summary>An item of a package. The package itself is no part of a copy: only whether its item is turned off.</summary>
/// <param name="Item">See <see cref="MenuItem.Id"/>.</param>
/// <param name="Name">What it was called, for when the package is gone.</param>
public sealed record CopiedPackaged(string Item, Guid ClassId, string Name, string? App, IReadOnlyList<CopiedMark> Blocked) : CopiedItem
{
    public override string Id => CopyIds.OfPackaged(Item);
}

/// <summary>A command Windows itself puts into the modern menu.</summary>
/// <param name="Hidden">The mark that says it was off. Windows wants more than that to leave the command out, which is not told: whoever restores the copy knows it.</param>
public sealed record CopiedStoreCommand(string Name, IReadOnlyList<CopiedMark> Hidden) : CopiedItem
{
    public override string Id => CopyIds.OfStoreCommand(Name);

    /// <summary>For all users: Windows does not look at what a single one has there.</summary>
    internal bool IsOff => Hidden.Any(mark => mark.IsForAll && VerbMarks.Hides(mark.Value.Name, new RegistryValue(mark.Value.Type, mark.Value.Bytes ?? [])));
}

/// <summary>An item of "New".</summary>
/// <param name="Class">The class of the extension.</param>
/// <param name="Name">What the user calls the type, when that is not what it is called for all.</param>
public sealed record CopiedNewFile(string Extension, string Class, CopiedValue? Name, IReadOnlyList<CopiedTemplate> Parts) : CopiedItem
{
    public override string Id => CopyIds.OfNewFile(Extension);
}

/// <param name="IsInClass">True when it lies in the key of the extension under the name of its class.</param>
/// <inheritdoc cref="CopiedPart"/>
public sealed record CopiedTemplate(bool IsForAll, bool IsInClass, bool IsAside, CopiedKey Key);

/// <summary>An item of "Send to" or of the menu under Win+X.</summary>
/// <param name="Path">The path from the folder of the menu.</param>
/// <param name="Title">What the menu calls it when that is not the name of the file.</param>
/// <param name="Bytes">Null when the shortcut is told in words: its bytes would name the user.</param>
public sealed record CopiedFile(MenuFolder Folder, string Path, FileAttributes Attributes, string? Title, byte[]? Bytes, CopiedShortcut? Shortcut) : CopiedItem
{
    public override string Id => CopyIds.OfFile(Folder, Path);
}

/// <param name="Icon">See <see cref="ShortcutTarget.Icon"/>.</param>
public sealed record CopiedShortcut(string File, string Arguments, string Icon, bool AsAdministrator);

/// <summary>A program that is offered to open files with.</summary>
/// <param name="Name">The name of its key, which is that of its file.</param>
/// <param name="Key">Null unless the user added it: for all users only programs register themselves.</param>
/// <param name="Hidden">What keeps it from being offered.</param>
public sealed record CopiedOpenWith(string Name, CopiedKey? Key, IReadOnlyList<CopiedMark> Hidden) : CopiedItem
{
    public override string Id => CopyIds.OfOpenWith(Name);
}

/// <summary>A blocked class that stands behind no item that was there.</summary>
public sealed record CopiedBlock(IReadOnlyList<CopiedMark> Blocked) : CopiedItem
{
    public override string Id => CopyIds.OfBlock(Blocked.Count > 0 ? Blocked[0].Value.Name : "");

    internal Guid ClassId => ClassIds.Parse(Blocked[0].Value.Name)!.Value;
}

public sealed record CopiedPolicy(MenuPolicy Policy, bool IsSet) : CopiedItem
{
    public override string Id => CopyIds.OfPolicy(Policy);
}

/// <summary>The menu a right-click opens, as far as this app sets it.</summary>
public sealed record CopiedFirstMenu(MenuKind Menu) : CopiedItem
{
    public override string Id => CopyIds.FirstMenu;
}

/// <summary>The order of "New", which matters only as long as it is kept.</summary>
public sealed record CopiedOrder(IReadOnlyList<string> Extensions, bool IsKept) : CopiedItem
{
    public override string Id => CopyIds.Order;
}

/// <summary>What the user has chosen in the settings of an app whose extension goes by them.</summary>
/// <param name="App">See <see cref="AppMenu.App"/>.</param>
public sealed record CopiedAppMenu(string App, IReadOnlyList<CopiedSwitch> Switches) : CopiedItem
{
    public override string Id => CopyIds.OfAppMenu(App);

    /// <summary>The app, as far as this version knows it.</summary>
    internal AppMenu? Menu => KnownAppMenus.All.FirstOrDefault(menu => menu.App == App);
}

/// <param name="Value">The name of the value that says it: see <see cref="AppSwitch.Value"/>.</param>
/// <param name="Bits">See <see cref="AppSwitch.Bits"/>.</param>
public sealed record CopiedSwitch(string Value, uint Bits, bool IsOn)
{
    /// <returns>Null when the app has no such switch.</returns>
    internal AppSwitch? In(AppMenu menu) => menu.Switches.FirstOrDefault(option => option.Value == Value && option.Bits == Bits);
}

/// <summary>A switch of the menu that the user can arrange, when they have moved it. What is not in a copy was as Windows has it, or came later: nothing
/// follows from that.</summary>
/// <remarks>Where the own commands of the user are is not in a copy: that goes by the package of this app, which is no part of one either. It has another
/// name for each who signs it, and gets its place when it is let into the menu.</remarks>
/// <param name="Switch">See <see cref="MenuSwitch.Name"/>.</param>
/// <param name="Name">What the command or the package was called, for when it is not there; null for a switch of the menu itself.</param>
public sealed record CopiedMenuSwitch(string Switch, bool IsOn, string? Name) : CopiedItem
{
    public override string Id => CopyIds.OfSwitch(Switch);

    /// <summary>The switch, as far as this version knows it.</summary>
    internal MenuSwitch? Option => MenuSwitch.Of(Switch);
}

/// <summary>A key with everything in it but its rights: those name the user, and are right for this computer only.</summary>
/// <param name="Name">Empty for the key of an item itself, whose name the item tells.</param>
public sealed record CopiedKey(string Name, IReadOnlyList<CopiedValue> Values, IReadOnlyList<CopiedKey> Keys);

/// <param name="Name">Empty for the default value.</param>
/// <param name="Text">The text, with a sign in the place of the folder of the user; null when the value is no plain text.</param>
/// <param name="Bytes">Null when there is a text.</param>
public sealed record CopiedValue(string Name, RegistryValueType Type, string? Text, byte[]? Bytes);
