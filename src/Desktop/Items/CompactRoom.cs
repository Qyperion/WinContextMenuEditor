namespace WinContextMenuEditor.Desktop.Items;

/// <summary>How a line of the compact list is shared. Its second column begins at the same place on every line: what only some lines have stands at
/// the end and takes its room from the text there. Only where that is not enough the name gives way, so that the switch can always be pressed.</summary>
/// <param name="Name">The width of the first column.</param>
/// <param name="Text">What is left of the second for its text.</param>
internal readonly record struct CompactRoom(double Name, double Text)
{
    public const double Gap = 12;

    /// <param name="width">That of the line.</param>
    /// <param name="end">The width of what stands at its end.</param>
    public static CompactRoom For(double width, double end)
    {
        var second = Math.Max((width - Gap) / 2, end);
        return new CompactRoom(Math.Max(width - Gap - second, 0), Math.Max(second - Gap - end, 0));
    }
}
