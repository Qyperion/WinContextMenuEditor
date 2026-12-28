namespace WinContextMenuEditor.Desktop.Changes;

/// <summary>Asks before something is changed, and shows what.</summary>
internal sealed partial class ChangeDialog
{
    /// <param name="note">A smaller text under the rest; null for none.</param>
    /// <param name="warning">What the user may not expect; null for none.</param>
    public ChangeDialog(string title, string hint, string answer, IReadOnlyList<StepLine> lines, string? note = null, (string Title, string Text)? warning = null)
    {
        (Hint, Note, Lines) = (hint, note ?? "", [.. lines]);
        InitializeComponent();

        Title = title;
        PrimaryButtonText = answer;
        CloseButtonText = UiText.Cancel;
        WarningBar.IsOpen = warning is not null;
        (WarningBar.Title, WarningText.Text) = warning ?? ("", "");
    }

    /// <summary>The items it is about, when there are several. Then the steps are folded away, for those who want to see them.</summary>
    public List<StepLine> ItemLines { get; set; } = [];

    /// <summary>How many steps there are: not all of very many are among the lines.</summary>
    public int StepCount { get; set; }

    /// <summary>What is not changed though it was asked for; empty when there is nothing.</summary>
    public string WhatStays { get; set; } = "";

    private string Hint { get; }

    private string Note { get; }

    private bool HasNote => Note.Length > 0;

    private List<StepLine> Lines { get; }

    private bool HasLines => Lines.Count > 0;

    private bool HasItems => ItemLines.Count > 0;

    private bool HasSteps => HasLines && !HasItems;

    private List<StepLine> ShownLines => HasItems ? [] : Lines;

    private List<StepLine> FoldedLines => HasItems ? Lines : [];

    private bool HasWhatStays => WhatStays.Length > 0;

    private string WhatChanges => UiText.WhatChanges(StepCount);
}
