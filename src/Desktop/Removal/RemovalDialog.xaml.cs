namespace WinContextMenuEditor.Desktop.Removal;

/// <summary>Asks before everything the app keeps is removed. The answer is no until the user gives another.</summary>
internal sealed partial class RemovalDialog
{
    public RemovalDialog(RemovalList list)
    {
        InitializeComponent();
        (Title, PrimaryButtonText, CloseButtonText) = (UiText.RemovalTitle, UiText.RemoveData, UiText.Cancel);
        ListPlace.Content = list;
        Back.ReadyChanged += (_, _) => IsPrimaryButtonEnabled = Back.IsReady;
    }

    public BringBackPart BringBack => Back;
}
