using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using Windows.Foundation;

namespace WinContextMenuEditor.Desktop;

/// <summary>Lays out buttons one after another, and begins a new line where the next one has no room: how wide they are depends on the language and
/// on the size of texts.</summary>
internal sealed partial class WrapPanel : Panel
{
    private const double Gap = 8;

    /// <summary>By how much the room it is given may be less than what it has asked for: both are rounded to the pixels of the screen.</summary>
    private const double Rounding = 1;

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
            child.Measure(availableSize);
        return Place(availableSize.Width, static (_, _) => { });
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Place(finalSize.Width, static (child, place) => child.Arrange(place));
        return finalSize;
    }

    /// <returns>The room it takes.</returns>
    private Size Place(double width, Action<UIElement, Rect> place)
    {
        var (left, top, height, widest) = (0d, 0d, 0d, 0d);
        foreach (var child in Children)
        {
            var size = child.DesiredSize;
            if (left > 0 && left + size.Width > width + Rounding)
                (left, top, height) = (0, top + height + Gap, 0);

            place(child, new Rect(left, top, size.Width, size.Height));
            widest = Math.Max(widest, left + size.Width);
            height = Math.Max(height, size.Height);
            left += size.Width > 0 ? size.Width + Gap : 0;
        }

        return new Size(widest, top + height);
    }
}
