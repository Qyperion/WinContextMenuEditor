using System.Globalization;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.Export;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>Puts a list of items into the words of the user, for a file.</summary>
internal static class ListWording
{
    public static string TitleOf(ShownPage page) => page switch
    {
        SearchPage { Query: var query } => $"{page.Title} {UiText.Quoted(query.ToString())}",
        TypePage { Type: var type } => Wording.Of(type),
        ThingPage { Thing: { } thing } => thing.Name,
        _ => page.Title,
    };

    private static string[] Columns =>
    [
        UiText.ColumnName, UiText.ColumnApp, UiText.ColumnPublisher, UiText.ColumnMenu, UiText.FactPlaces, UiText.ColumnState, UiText.ColumnReason, UiText.FactScope,
        UiText.ColumnStarts, UiText.FactRights, UiText.ColumnRegisteredName, UiText.ColumnRegistered, UiText.FieldClass, UiText.ColumnProblems,
    ];

    /// <param name="origin">Where and when it is made.</param>
    public static MenuList Of(string title, List<RowGroup> groups, CopyOrigin origin) => new(
        title,
        UiText.ListNote(groups.Sum(group => group.Count), origin.Time.LocalDateTime.ToString("g", CultureInfo.CurrentCulture), origin.Windows, origin.App),
        Columns,
        groups.ConvertAll(group => new MenuListPart(group.Title, group.ConvertAll(row => CellsOf(row.Item)))));

    private static string[] CellsOf(MenuItem item)
    {
        var listed = ListedItem.Of(item);
        return
        [
            item.Name, Wording.AppOf(item), item.Owner.Publisher ?? "", Wording.Of(item.Menu), item.Menu is MenuKind.New ? Wording.SubjectOf(item) : Wording.PlacesOf(item, isWhole: true),
            Wording.Of(item.State), ReasonOf(item), Wording.ScopeOf(item), listed.Starts, item.AsAdministrator ? UiText.AsAdministrator : "", item.KnownAs is null ? "" : item.RegisteredName, listed.Registered, listed.ClassId, string.Join('\n', Wording.WarningsOf(item)),
        ];
    }

    /// <summary>What keeps the item out of the menu.</summary>
    private static string ReasonOf(MenuItem item) => item switch
    {
        SendToItem { IsFileAside: true } => UiText.MarkFileHidden,
        WinXItem { IsFileAside: true } => UiText.MarkFileRenamed,
        { State: MenuItemState.Unknown } => UiText.StateUnknownHint,
        _ => string.Join('\n', item.DisableMarks.Select(mark => $"{Wording.Of(mark.Kind)} {Wording.PlaceOf(mark)}".TrimEnd())),
    };
}
