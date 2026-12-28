using WinContextMenuEditor.Application.AppMenus;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>A switch in the settings of an app. It is not enabled when it makes no difference to the item whose details are shown.</summary>
internal sealed partial class EntryRow(AppSwitch option, string name, string hint, bool isOn, bool isEnabled) : SwitchRow(name, hint, isOn, isEnabled)
{
    public AppSwitch Option => option;

    /// <summary>Brings the rows up to date. They stay the same as long as they are for the same switches: the keyboard may be on one of them.</summary>
    public static List<EntryRow> Renew(List<EntryRow> rows, List<EntryRow> now)
    {
        if (!rows.Select(row => row.Option).SequenceEqual(now.Select(row => row.Option)))
            return now;

        foreach (var (row, current) in rows.Zip(now))
            (row.IsOn, row.IsEnabled) = (current.IsOn, current.IsEnabled);
        return rows;
    }
}
