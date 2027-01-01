using WinContextMenuEditor.Application.Catalog;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>Asks whether an item is meant for the types of files that are looked at, or for all that have it. The first is what the switch has always done.</summary>
internal sealed partial class TypesDialog
{
    public TypesDialog(SameItems same)
    {
        InitializeComponent();
        Title = UiText.SameElsewhere(same.Item.Name);
        AboutText.Text = string.Join(Environment.NewLine + Environment.NewLine, new[] { TypesWording.WhereElse(same), TypesWording.Together(same), TypesWording.Kept(same) }.Where(text => text.Length > 0));
        PrimaryButtonText = same.AreForFolders ? UiText.AllFilesAndFolders : same.AreForAllFiles ? UiText.AllFiles : UiText.AllTypes(same.TypeCount);
        SecondaryButtonText = same.Types is [var only] ? UiText.OnlyType(only.IsExtension ? only.Key : Wording.Of(only)) : UiText.OnlyTheseTypes(same.Types.Count);
        CloseButtonText = UiText.Cancel;
    }
}
