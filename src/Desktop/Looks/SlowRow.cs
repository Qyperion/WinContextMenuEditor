using Microsoft.UI.Xaml.Media;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Looks;

/// <summary>How long the menus of one thing wait.</summary>
internal sealed partial class SurveyRow(SurveyedMenu menu)
{
    public string Name { get; } = LookWording.Of(menu.Thing);

    /// <summary>A line for each of the two menus.</summary>
    public string Waits { get; } = string.Join(Environment.NewLine, new[]
    {
        menu.Modern is { } modern ? UiText.ModernMenuWaits(LookWording.Of(modern.Again), LookWording.Of(modern.First)) : "",
        menu.Classic is { } classic ? UiText.ClassicMenuWaits(LookWording.Of(classic.Again), LookWording.Of(classic.First)) : "",
    }.Where(text => text.Length > 0));

    public string FullName => $"{Name}. {Waits.ReplaceLineEndings(". ")}";
}

/// <summary>What the menus wait for, to be turned off with others.</summary>
internal sealed partial class SlowRow(SurveyedItem slow) : ObservableObject
{
    public IReadOnlyList<MenuItem> Items { get; } = slow.Items.Where(PickedItems.Allows).ToList();

    /// <summary>What it is known by while the page is there, whatever is read anew.</summary>
    public string Id => slow.Items[0].Id;

    public string Name => slow.Items[0].Name;

    public string Description { get; } = string.Join(" · ", Wording.AppOf(slow.Items[0]), UiText.Listed(slow.Things.Select(LookWording.Of)));

    public string Wait { get; } = UiText.SlowItemWaits(LookWording.Of(slow.Wait.Again), LookWording.Of(slow.Wait.First));

    /// <summary>Why it cannot be turned off; empty when it can.</summary>
    public string Lock => Items.Count > 0 ? "" : Wording.LockOf(slow.Items[0]);

    public bool HasLock => Lock.Length > 0;

    public bool CanBeTicked => Items.Count > 0;

    public bool NeedsAdministrator => Items.Any(item => item.NeedsAdministrator);

    public string FullName => string.Join(' ', new[] { $"{Name}. {Description}.", Wait, Lock, NeedsAdministrator ? UiText.NeedsAdministrator : "" }.Where(text => text.Length > 0));

    public bool? IsTicked
    {
        get;
        set => Set(ref field, value);
    } = false;

    public string Glyph => ItemRow.GlyphOf(slow.Items[0]);

    public IconSource? Source => slow.Items.Select(item => item.Icon).FirstOrDefault(icon => icon is not null);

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
