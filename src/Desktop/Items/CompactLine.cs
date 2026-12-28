using Microsoft.UI.Xaml.Controls;

using Windows.Foundation;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>Lays out a name, what is said of it, and what stands at the end of the line. See <see cref="CompactRoom"/>.</summary>
internal sealed partial class CompactLine : Panel
{
    protected override Size MeasureOverride(Size availableSize)
    {
        var (name, text, end) = (Children[0], Children[1], Children[2]);
        end.Measure(availableSize);
        var room = CompactRoom.For(availableSize.Width, end.DesiredSize.Width);
        name.Measure(new Size(room.Name, availableSize.Height));
        text.Measure(new Size(room.Text, availableSize.Height));
        return new Size(availableSize.Width, Children.Max(child => child.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var end = Children[2].DesiredSize.Width;
        var room = CompactRoom.For(finalSize.Width, end);
        Children[0].Arrange(new Rect(0, 0, room.Name, finalSize.Height));
        Children[1].Arrange(new Rect(room.Name + CompactRoom.Gap, 0, room.Text, finalSize.Height));
        Children[2].Arrange(new Rect(Math.Max(finalSize.Width - end, 0), 0, end, finalSize.Height));
        return finalSize;
    }
}
