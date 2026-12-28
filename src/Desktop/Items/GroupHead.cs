using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using Windows.Foundation;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>Lays out the head of a group in one line: its title, what belongs to it, a hint, and its links at the end. When there is not enough
/// room, the hint gives way first and the title after it, so that the links can always be pressed. A hint of which only a letter or two would be left
/// is left out.</summary>
internal sealed partial class GroupHead : Panel
{
    private const double Gap = 8;
    private const double LeastForHint = 60;
    private const int Title = 0;
    private const int Hint = 2;

    protected override Size MeasureOverride(Size availableSize)
    {
        var (left, height) = (availableSize.Width, 0d);
        foreach (var child in Children.Where((_, index) => index is not (Title or Hint)).Append(Children[Title]))
            Measure(child, left);

        var hint = Children[Hint];
        hint.Measure(new Size(double.PositiveInfinity, availableSize.Height));
        Measure(hint, left < Math.Min(hint.DesiredSize.Width, LeastForHint) ? 0 : left);
        return new Size(double.IsInfinity(left) ? Children.Sum(WidthOf) : availableSize.Width, height);

        void Measure(UIElement child, double room)
        {
            child.Measure(new Size(Math.Max(room, 0), availableSize.Height));
            left -= WidthOf(child);
            height = Math.Max(height, child.DesiredSize.Height);
        }
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (start, end) = (0d, finalSize.Width);
        foreach (var child in Children.Take(Hint + 1))
        {
            child.Arrange(new Rect(start, 0, child.DesiredSize.Width, finalSize.Height));
            start += WidthOf(child);
        }

        foreach (var child in Children.Skip(Hint + 1).Reverse())
        {
            end -= child.DesiredSize.Width;
            child.Arrange(new Rect(Math.Max(end, 0), 0, child.DesiredSize.Width, finalSize.Height));
            end -= child.DesiredSize.Width > 0 ? Gap : 0;
        }

        return finalSize;
    }

    /// <summary>What is not shown takes no gap either.</summary>
    private static double WidthOf(UIElement child) => child.DesiredSize.Width > 0 ? child.DesiredSize.Width + Gap : 0;
}
