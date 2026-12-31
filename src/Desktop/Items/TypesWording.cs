using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Desktop.Looks;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>Says for which other files an item is there.</summary>
internal static class TypesWording
{
    public static string WhereElse(SameItems same) => same.AreForFolders ? UiText.AlsoForFilesAndFolders : same.AreForAllFiles ? UiText.AlsoForAllFiles : UiText.AlsoForTypes(NamesOf(same.OtherTypes));

    /// <summary>A switch cannot take one type out of a key that several have.</summary>
    /// <returns>Empty when there is only one.</returns>
    public static string Together(SameItems same) => same.Types.Count > 1 ? UiText.SwitchedTogether(NamesOf(same.Types)) : "";

    public static string Kept(SameItems same) => same.Kept.Count > 0 ? UiText.KeptSinceItOpens(NamesOf(same.Kept)) : "";

    private static string NamesOf(IReadOnlyList<FileType> types) => LookWording.NamesOf(types.Select(Wording.Of));
}
