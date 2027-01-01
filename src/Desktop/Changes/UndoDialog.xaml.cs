namespace WinContextMenuEditor.Desktop.Changes;

/// <summary>Asks before a change and all newer ones are undone.</summary>
internal sealed partial class UndoDialog
{
    public UndoDialog()
    {
        InitializeComponent();
        (Title, PrimaryButtonText, CloseButtonText) = (UiText.UndoSinceTitle, UiText.Undo, UiText.Cancel);
        Changes.PlanChanged += (_, _) => IsPrimaryButtonEnabled = Changes.Plan is { Changes.Count: > 0 };
    }

    public UndoList List => Changes;
}
