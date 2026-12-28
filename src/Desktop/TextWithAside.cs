using Microsoft.UI.Xaml.Controls;

using Windows.Foundation;

namespace WinContextMenuEditor.Desktop;

/// <summary>Lays out a text and, at its end, what belongs to it, such as a button. Texts are longer in some languages, and bigger for whoever has set
/// that in Windows: where the second would leave the first too little room, it goes below it.</summary>
internal sealed partial class TextWithAside : Panel
{
    private const double Gap = 16;
    private const double GapBelow = 8;
    private const double MostForAside = 1.0 / 3;

    private bool _isBelow;

    private double GapBeside => Children[1].DesiredSize.Width > 0 ? Gap : 0;

    protected override Size MeasureOverride(Size availableSize)
    {
        var (text, aside) = (Children[0], Children[1]);
        aside.Measure(availableSize);
        var width = aside.DesiredSize.Width;
        _isBelow = width > availableSize.Width * MostForAside;
        text.Measure(new Size(_isBelow ? availableSize.Width : Math.Max(availableSize.Width - width - GapBeside, 0), availableSize.Height));
        return _isBelow
            ? new Size(Math.Max(text.DesiredSize.Width, width), text.DesiredSize.Height + GapBelow + aside.DesiredSize.Height)
            : new Size(text.DesiredSize.Width + GapBeside + width, Math.Max(text.DesiredSize.Height, aside.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (text, aside) = (Children[0], Children[1]);
        if (_isBelow)
        {
            text.Arrange(new Rect(0, 0, finalSize.Width, text.DesiredSize.Height));
            aside.Arrange(new Rect(0, text.DesiredSize.Height + GapBelow, finalSize.Width, aside.DesiredSize.Height));
        }
        else
        {
            var width = aside.DesiredSize.Width;
            text.Arrange(new Rect(0, 0, Math.Max(finalSize.Width - width - GapBeside, 0), finalSize.Height));
            aside.Arrange(new Rect(Math.Max(finalSize.Width - width, 0), 0, width, finalSize.Height));
        }

        return finalSize;
    }
}
