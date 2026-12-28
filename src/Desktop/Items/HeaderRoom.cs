namespace WinContextMenuEditor.Desktop.Items;

/// <summary>Where the buttons of a page go, so that its title and what is said of it can be read beside them.</summary>
/// <param name="IsBelow">True for a line of their own below the title.</param>
/// <param name="HasLabels">False for icons alone.</param>
internal readonly record struct HeaderRoom(bool IsBelow, bool HasLabels)
{
    // What is said of the page goes on below its title, and needs more than a short title does.
    private const double LeastForTitle = 200;

    /// <param name="width">What the title and the buttons have to share.</param>
    /// <param name="title">The width of the title when nothing of it is left out.</param>
    /// <param name="withLabels">The width of the buttons with their labels.</param>
    public static HeaderRoom For(double width, double title, double withLabels, double withoutLabels)
    {
        var besideTitle = width - Math.Max(title, LeastForTitle);
        return besideTitle >= withLabels ? new HeaderRoom(IsBelow: false, HasLabels: true)
            : besideTitle >= withoutLabels ? new HeaderRoom(IsBelow: false, HasLabels: false)
            : new HeaderRoom(IsBelow: true, HasLabels: width >= withLabels);
    }
}
