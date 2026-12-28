using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Desktop.Items;

namespace WinContextMenuEditor.Desktop.Arranging;

/// <summary>A switch of the modern menu itself. It is not enabled when Windows takes it from nobody but its own page of settings.</summary>
internal sealed partial class ArrangeRow(MenuSwitch option) : SwitchRow(Wording.Of(option), Wording.HintOf(option), isOn: false, isEnabled: false)
{
    public MenuSwitch Option => option;
}
