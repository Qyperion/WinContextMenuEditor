namespace WinContextMenuEditor.Desktop.Items;

/// <summary>A switch in a list of them, with its name.</summary>
internal abstract partial class SwitchRow(string name, string hint, bool isOn, bool isEnabled) : ObservableObject
{
    public string Name => name;

    public string Hint => hint;

    public bool HasHint => hint.Length > 0;

    public bool IsOn
    {
        get;
        set
        {
            field = value;

            // Also when it is the same: the switch may stand where the user has put it.
            Notify(nameof(IsOn));
        }
    } = isOn;

    /// <summary>False when it is only there to be seen.</summary>
    public bool IsEnabled
    {
        get;
        set => Set(ref field, value);
    } = isEnabled;
}
