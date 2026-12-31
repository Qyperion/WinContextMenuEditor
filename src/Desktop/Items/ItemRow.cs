using Microsoft.UI.Text;
using Microsoft.UI.Xaml.Media;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Desktop.Looks;
using WinContextMenuEditor.Desktop.News;
using WinContextMenuEditor.Domain;

using Windows.UI.Text;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>An item as a line of the list.</summary>
internal sealed partial class ItemRow(MenuItem item, string description) : ObservableObject
{
    private const double TurnedOffOpacity = 0.55;

    private Look? _look;
    private bool _isSlowest;
    private bool _isWithTarget;

    public MenuItem Item => item;

    public string Name => item.Name;

    /// <summary>The app and the place, or what of them the group does not tell yet.</summary>
    public string Description => description;

    public string App => Wording.AppOf(item);

    public string State => Wording.Of(item.State);

    public bool IsOn => Wanted ?? item.State is not MenuItemState.Disabled;

    /// <summary>What the user has switched it to and what is not done yet; null for what the registry holds.</summary>
    public bool? Wanted
    {
        get;
        set
        {
            field = value;

            // Also when it is the same: the switch may stand where the user has put it.
            Notify(nameof(IsOn));
        }
    }

    /// <summary>False for an item this app leaves alone.</summary>
    public bool CanBeSwitched => item.CanBeSwitched;

    public bool IsLocked => !item.CanBeSwitched;

    public bool CanBePicked => PickedItems.Allows(item);

    /// <summary>True while several items are being picked. Then a word stands in the place of the switch: a press beside the mark must not
    /// change the one item.</summary>
    public bool IsPicking { get; set; }

    public bool HasSwitch => !IsPicking;

    /// <summary>Why it cannot be changed; empty when it can.</summary>
    public string LockReason => Wording.LockOf(item);

    public bool NeedsAdministrator => item.NeedsAdministrator && CanBeSwitched;

    /// <summary>A lock, or the shield of an administrator.</summary>
    public string ScopeGlyph => IsLocked ? "\uE72E" : "\uEA18";

    public bool HasScopeGlyph => IsLocked || NeedsAdministrator;

    /// <summary>What the sign beside the switch stands for.</summary>
    public string SwitchHelp => IsLocked ? LockReason : NeedsAdministrator ? UiText.NeedsAdministrator : "";

    /// <summary>The same, or for whom the switch is where there is no sign, and what it does beside that. The list has no room for it: there only a screen reader says it.</summary>
    public string SwitchNote => UiText.Sentences(HasScopeGlyph ? SwitchHelp : Wording.LimitOf(item), Wording.ExtentOf(item));

    public string SwitchNoteGlyph => HasScopeGlyph ? ScopeGlyph : "\uE77B"; // a person

    public bool HasSwitchNote => SwitchNote.Length > 0;

    public double Opacity => item.State is MenuItemState.Disabled ? TurnedOffOpacity : 1;

    public bool HasProblems => Problems.Length > 0;

    public string Problems => string.Join(
        Environment.NewLine, Wording.WarningsOf(item).Concat(item.State is MenuItemState.Unknown ? new[] { UiText.StateUnknownHint } : []));

    public string FullName => string.Join(". ", new[] { UiText.ItemName(item.Name, State, description), Wait, WaitNote }.Where(text => text.Length > 0));

    /// <summary>How long the menu waits for it; empty while nobody has measured, and for what is off, since no menu waits for that.</summary>
    public string Wait => _isSlowest ? UiText.SlowestShort(LookWording.ShortOf(_look)) : LookWording.ShortOf(_look);

    public string WaitNote => LookWording.NoteOf(_look, _isWithTarget);

    public bool HasWait => Wait.Length > 0;

    public FontWeight WaitWeight => _isSlowest ? FontWeights.SemiBold : FontWeights.Normal;

    /// <param name="totals">Null while not all of the menu was asked.</param>
    public void ShowWait(Look? look, LookTotals? totals)
    {
        _look = item.State is MenuItemState.Disabled ? null : look;
        (_isSlowest, _isWithTarget) = (totals?.Slowest?.Item.Id == item.Id, totals?.WithTarget?.Id == item.Id);
        foreach (var property in new[] { nameof(Wait), nameof(WaitNote), nameof(HasWait), nameof(WaitWeight) })
            Notify(property);
    }

    public string Glyph => GlyphOf(item);

    /// <summary>Stands in for an icon the item has not, or not yet.</summary>
    public static string GlyphOf(MenuItem item) => item switch
    {
        ShellExtension or PackagedExtension => "\uEA86", // a piece of a puzzle
        PackagedCommand => "\uECAA", // an app
        NewFileItem or PackagedNewFile => "\uE8A5", // a page
        FileItem => "\uE71B", // a link
        OpenWithItem => "\uECAA", // an app
        SwitchedCommand { Key.Name: "sendto" } => "\uE724", // a paper plane
        SwitchedCommand { Key.Name: "link" } => "\uE71B", // a link
        ActionsMenu => "\uE8FD", // a list
        _ when item.OpensSubmenu => "\uE8FD", // a list
        _ => "\uE756", // a command prompt
    };

    public ImageSource? Icon
    {
        get;
        set
        {
            Set(ref field, value);
            HasNoIcon = value is null;
        }
    }

    public bool HasNoIcon
    {
        get;
        private set => Set(ref field, value);
    } = true;
}

/// <summary>A group of the list: a menu or an app.</summary>
/// <param name="isApp">True when there is something to turn on or off as a whole.</param>
internal sealed partial class RowGroup(string title, string hint, bool isApp, IEnumerable<ItemRow> rows) : List<ItemRow>(rows)
{
    public string Title => title;

    public string Hint => hint;

    /// <summary>What Windows knows it by, where the title is another name of it; null for a group that is no key.</summary>
    public string? Key { get; init => field = value == title ? null : value; }

    public string CountText => Count.ToString(System.Globalization.CultureInfo.CurrentCulture);

    /// <summary>False for a group of which nothing can be changed.</summary>
    public bool CanTurnOff => isApp && Exists(row => row is { IsOn: true, IsPicking: false, CanBeSwitched: true });

    public bool CanTurnOn => isApp && Exists(row => row is { IsOn: false, IsPicking: false, CanBeSwitched: true });

    public bool CanBePicked => Exists(row => row is { IsPicking: true, CanBePicked: true });

    /// <summary>A screen reader takes it for the name of the group.</summary>
    public override string ToString() => title;

    /// <param name="catalog">What the group is taken from.</param>
    /// <param name="firstMenu">See <see cref="Wording.HintOf(MenuKind, MenuKind?, MenuArrangement?, bool)"/>.</param>
    public static RowGroup Of(ItemGroup group, MenuCatalog catalog, MenuKind? firstMenu)
    {
        switch (group)
        {
            case MenuGroup menu:
                return new RowGroup(Wording.Of(menu.Menu), HintOf(menu.Menu), isApp: false, menu.Items.Select(item => new ItemRow(item, JoinedWith(menu.Lines.GetValueOrDefault(item.Id), (item is OwnCommand ? Wording.KindOf(item) : Wording.AppOf(item)), item))));
            case ClickedGroup clicked:
                return new RowGroup(
                    clicked.Menu is { } of ? Wording.Of(of) : UiText.OfTarget,
                    clicked.Menu is { } opened ? HintOf(opened) : UiText.OfTargetHint,
                    isApp: false,
                    clicked.Entries.Select(entry => new ItemRow(entry.Item, Joined(Wording.AppOf(entry.Item), entry.Item, Wording.SourceOf(entry)))));
            case TypeGroup { Key: var key }:
                return new RowGroup(Wording.Of(key.Place), Wording.HintOf(key.Role), isApp: false, group.Items.Select(item => new ItemRow(item, Wording.AppOf(item)))) { Key = key.Place.ClassKey };
            case NewFileGroup { IsAboveLine: var isAbove }:
                return new RowGroup(isAbove ? UiText.AboveLine : UiText.BelowLine, "", isApp: false, group.Items.Select(item => new ItemRow(item, Joined(Wording.AppOf(item), item))));
            case WinXGroup { Folder: var folder }:
                return new RowGroup(folder, "", isApp: false, group.Items.Select(item => new ItemRow(item, Joined(Wording.AppOf(item), item))));
            case NewsGroup news:
                return new RowGroup(
                    news.Name ?? UiText.UnknownApp,
                    news.Publisher ?? "",
                    isApp: news.Items.Count > 1,
                    news.News.Select(entry => new ItemRow(entry.Item, $"{Joined(Wording.MenuOf(entry.Item), entry.Item)} · {NewsWording.Of(entry.Entry, DateTimeOffset.Now)}")));
            case LeftoverGroup leftovers:
                return new RowGroup(
                    leftovers.Name ?? UiText.UnknownFolder,
                    leftovers.Folder ?? "",
                    isApp: false,
                    leftovers.Leftovers.Select(leftover => new ItemRow(leftover.Item, $"{Wording.OfGone(leftover.Reason)} · {Joined(Wording.Of(leftover.Item.Menu), leftover.Item)}")));
            case AppGroup app:
                return new RowGroup(
                    app.Name ?? UiText.UnknownApp,
                    app.Publisher ?? "",
                    app.IsSeparateApp,
                    app.Items.Select(item => new ItemRow(item, Joined(Wording.Of(item.Menu), item))));
            default:
                throw new ArgumentException(message: null, nameof(group));
        }

        string HintOf(MenuKind menu) => Wording.HintOf(menu, firstMenu, catalog.Arrangement, isOwn: group.Items.All(item => item.IsOwn));

        // By what the item was found comes first: its name does not say it.
        string JoinedWith(FoundLine? line, string of, MenuItem item) => line is null ? Joined(of, item) : $"{UiText.InMenuAs(string.Join(" › ", line.Path))} · {Joined(of, item)}";

        // The app or the menu, and what tells the item from the others of it.
        string Joined(string of, MenuItem item, string? subject = null) =>
            string.Join(" · ", new[] { of, Wording.ArrangedIn(item, catalog), subject ?? Wording.SubjectOf(item) }.Where(text => text.Length > 0));
    }
}
