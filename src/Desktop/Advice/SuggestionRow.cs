using Microsoft.UI.Xaml.Media;

using WinContextMenuEditor.Application.Advice;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Desktop.Items;

namespace WinContextMenuEditor.Desktop.Advice;

internal sealed class SuggestedEventArgs(KnownItem known) : EventArgs
{
    public KnownItem Known => known;
}

/// <summary>A suggestion as a line of the page.</summary>
internal sealed partial class SuggestionRow(Suggestion suggestion) : ObservableObject
{
    public Suggestion Suggestion => suggestion;

    public string Name { get; } = UiText.Suggested(suggestion.Known.Id);

    /// <summary>Whose it is, and where it appears.</summary>
    public string Description { get; } = DescriptionOf(suggestion);

    /// <summary>What is lost without it, and how to do the same.</summary>
    public string Loss { get; } = UiText.SuggestedLoss(suggestion.Known.Id);

    /// <summary>Where it is on whatever the user does; empty when it can be turned off everywhere.</summary>
    public string Stays { get; } = suggestion.Staying is { Count: > 0 } staying ? UiText.StaysFor(Wording.PlacesOf(staying)) : "";

    public bool HasStays => Stays.Length > 0;

    /// <summary>What a screen reader says of the line.</summary>
    public string FullName => string.Join(' ', new[] { $"{Name}. {Description}.", Loss, Stays, NeedsAdministrator ? UiText.NeedsAdministrator : "" }.Where(text => text.Length > 0));

    public bool? IsTicked
    {
        get;
        set => Set(ref field, value);
    } = false;

    public bool NeedsAdministrator => suggestion.NeedsAdministrator;

    public string ShowItemsText => UiText.ShowItemsOf(Name);

    public string TurnOnText => UiText.TurnOnNamed(Name);

    public string Glyph => ItemRow.GlyphOf(suggestion.Items[0]);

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

    private static string DescriptionOf(Suggestion suggestion)
    {
        // The items of single file types are in the classic menu as well.
        var menus = suggestion.Items.Select(item => item.Menu is MenuKind.OfType ? MenuKind.Classic : item.Menu).Distinct().Order();
        return string.Join(" · ", new[]
        {
            UiText.Listed(suggestion.Items.Select(Wording.AppOf).Distinct(StringComparer.CurrentCultureIgnoreCase)),
            UiText.Listed(menus.Select(Wording.Of)),
            Wording.PlacesOf(suggestion.Items),
        }.Where(text => text.Length > 0));
    }
}

/// <summary>The suggestions of a kind.</summary>
internal sealed partial class SuggestionRows(AdviceGroup group, List<SuggestionRow> rows)
{
    public AdviceGroup Group => group;

    public string Title => group is AdviceGroup.HardlyMissed ? UiText.HardlyMissed : UiText.OnlyIfUnused;

    public string Hint => group is AdviceGroup.HardlyMissed ? UiText.HardlyMissedHint : UiText.OnlyIfUnusedHint;

    public string PickAllText => UiText.PickAllOf(Title);

    public string PickNoneText => UiText.PickNoneOf(Title);

    public List<SuggestionRow> Rows => rows;
}
