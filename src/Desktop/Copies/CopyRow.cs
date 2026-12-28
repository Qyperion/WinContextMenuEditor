using Microsoft.UI.Xaml.Media;

using System.Collections.ObjectModel;
using System.Globalization;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Copies;

/// <summary>One thing that is different as a line of the list, wherever in the menus it is.</summary>
/// <param name="thing">See <see cref="CopyComparison.Things"/>.</param>
/// <param name="isPart">True for a line below that of the whole thing: it only tells which one it is.</param>
internal sealed partial class CopyRow(IReadOnlyList<CopyDifference> thing, bool isPart = false) : ObservableObject
{
    private const double UnavailableOpacity = 0.55;

    private readonly string _name = CopyWording.NameOf(thing[0]);

    public IReadOnlyList<CopyDifference> Thing => thing;

    public string Id => HasParts ? $"All {thing[0].Id}" : thing[0].Id;

    public string Name => HasParts ? UiText.SeveralOfName(_name, thing.Count) : Place.Length > 0 ? Place : _name;

    public string Description => string.Join(" · ", new[]
    {
        Place.Length > 0 ? Wording.Of(thing[0].Item!.Menu) : CopyWording.DescriptionOf(thing),
        CopyWording.ReasonOf(thing[0]),
        PickedCount > 0 && PickedCount < thing.Count ? UiText.PickedCount(PickedCount, thing.Count) : "",
    }.Where(text => text.Length > 0));

    /// <summary>The commands and the classes that come with it.</summary>
    public string Starts { get; } = isPart ? "" : CopyWording.StartsOf(thing);

    public bool HasStarts => Starts.Length > 0;

    /// <summary>Each of what it stands for; none when that is a single one.</summary>
    public List<CopyRow> Parts { get; } = thing.Count > 1 ? [.. thing.Select(part => new CopyRow(new[] { part }, isPart: true)).OrderBy(part => part.Name, StringComparer.CurrentCultureIgnoreCase)] : [];

    public bool HasParts => Parts.Count > 0;

    /// <summary>True while its parts are listed below it.</summary>
    public bool IsOpen
    {
        get;
        set
        {
            field = value;
            Notify(nameof(OpenGlyph));
            Notify(nameof(OpenText));
        }
    }

    public string OpenGlyph => IsOpen ? "\uE70E" : "\uE70D"; // an arrow up or down

    public string OpenText => IsOpen ? UiText.ShowInOneLine(_name) : UiText.ShowOneByOne(_name);

    public int PickedCount
    {
        get;
        set
        {
            field = value;
            Notify(nameof(Description));
        }
    }

    public bool CanBePicked => thing[0].CanBeRestored;

    public double Opacity => CanBePicked ? 1 : UnavailableOpacity;

    public bool NeedsAdministrator => thing.Any(difference => difference.NeedsAdministrator) && CanBePicked;

    public string Glyph => thing[0] switch
    {
        _ when isPart => "",
        { Item: ShellExtension or PackagedExtension } => "\uEA86", // a piece of a puzzle
        { Item: PackagedCommand } or { Copied: CopiedPackaged } => "\uECAA", // an app
        { Item: SwitchedCommand command } => ItemRow.GlyphOf(command),
        { Item: null } => "\uE713", // a setting
        _ => "\uE756", // a command prompt
    };

    /// <summary>What a screen reader says of the line.</summary>
    public string FullName => string.Join(", ", new[] { isPart ? _name : "", Name, Description, Starts, NeedsAdministrator ? UiText.NeedsAdministrator : "" }.Where(text => text.Length > 0));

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

    /// <summary>Where the part is; empty for the whole thing, and for a part that does not tell.</summary>
    private string Place { get; } = isPart ? Wording.SubjectOf(thing[0].Item!) : "";
}

/// <summary>What has become of some items since the copy was made.</summary>
internal sealed partial class CopyGroup : ObservableCollection<CopyRow>
{
    private readonly List<CopyRow> _rows;

    public CopyGroup(DifferenceKind kind, bool isPartial, IEnumerable<CopyRow> rows)
    {
        _rows = [.. rows];
        (Title, var hint) = CopyWording.Of(kind, isPartial);
        HintWithCount = $"{All.Count().ToString(CultureInfo.CurrentCulture)} · {hint}";
        ShowLines();
    }

    public string Title { get; }

    public string HintWithCount { get; }

    public bool CanBePicked => _rows.Exists(row => row.CanBePicked);

    public IEnumerable<CopyDifference> All => _rows.SelectMany(row => row.Thing);

    /// <summary>Lists the parts of the lines that are open, and no others.</summary>
    public void ShowLines() => this.Renew(_rows.SelectMany(row => row.IsOpen ? row.Parts.Prepend(row) : new[] { row }).ToList());

    /// <summary>A screen reader takes it for the name of the group.</summary>
    public override string ToString() => Title;
}
