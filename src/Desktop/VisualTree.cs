using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

using Windows.Foundation;

using WinRT;

namespace WinContextMenuEditor.Desktop;

internal static class VisualTree
{
    /// <summary>How wide the element would be if it had all the room it wants.</summary>
    public static double WidthOf(UIElement element)
    {
        element.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var width = element.DesiredSize.Width;

        // It is given its real room next.
        element.InvalidateMeasure();
        return width;
    }

    /// <summary>The first of the type among what an element is made of.</summary>
    [DynamicWindowsRuntimeCast(typeof(Button))]
    [DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    [DynamicWindowsRuntimeCast(typeof(ToggleSwitch))]
    public static T? FindIn<T>(DependencyObject element)
        where T : DependencyObject =>
        element as T ?? Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(element))
            .Select(index => FindIn<T>(VisualTreeHelper.GetChild(element, index))).FirstOrDefault(found => found is not null);

    /// <summary>False for what cannot have the keyboard: it is gone from the window, hidden or out of use.</summary>
    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(Control))]
    [DynamicWindowsRuntimeCast(typeof(UIElement))]
    public static bool IsThere(DependencyObject? element)
    {
        if (element is null or FrameworkElement { IsLoaded: false } or Control { IsEnabled: false })
            return false;

        while (element is not null and not UIElement { Visibility: Visibility.Collapsed })
            element = VisualTreeHelper.GetParent(element);

        return element is null;
    }

    /// <summary>True when the keyboard is on the element or in it.</summary>
    [DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    public static bool HasFocusIn(UIElement element)
    {
        // It has no root before it is shown for the first time.
        var focused = element.XamlRoot is { } root ? FocusManager.GetFocusedElement(root) as DependencyObject : null;
        while (focused is not null && focused != element)
            focused = VisualTreeHelper.GetParent(focused);

        return focused is not null;
    }
}
