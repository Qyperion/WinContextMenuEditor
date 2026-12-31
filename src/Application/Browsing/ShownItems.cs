using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Browsing;

/// <summary>Which of the items of a page are listed.</summary>
public enum ShownItems
{
    All,

    /// <summary>Those as well of which nobody can tell.</summary>
    On,
    Off,
}

public static class ShownItemsFacts
{
    public static bool Has(this ShownItems shown, MenuItem item) => shown is ShownItems.All || item.State is MenuItemState.Disabled == shown is ShownItems.Off;
}
