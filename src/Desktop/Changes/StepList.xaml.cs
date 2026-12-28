namespace WinContextMenuEditor.Desktop.Changes;

/// <summary>The steps of a change, one under another.</summary>
internal sealed partial class StepList
{
    public StepList() => InitializeComponent();

    public List<StepLine> Lines
    {
        get;
        set
        {
            field = value;
            Bindings.Update();
        }
    } = [];
}
