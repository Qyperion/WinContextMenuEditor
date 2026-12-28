using System.Drawing;

namespace WinContextMenuEditor.Application.Settings;

/// <summary>Where the window was when it was closed.</summary>
/// <param name="Left">In pixels, as all screens together count them, and so is the top.</param>
/// <param name="Width">In units of 96 to the inch, and so is the height: the window keeps its size on a screen of another scale.</param>
/// <param name="IsMaximized">True when it filled the screen. The rest is then what it goes back to.</param>
public sealed record WindowPlace(int Left, int Top, int Width, int Height, bool IsMaximized)
{
    /// <summary>What Windows draws nothing on around a window, though it counts as a part of it: one that is snapped to an edge lies that far beyond it.</summary>
    private const int Frame = 8;

    /// <param name="bounds">In pixels.</param>
    /// <param name="scale">Of the screen it is on.</param>
    public static WindowPlace Of(Rectangle bounds, double scale, bool isMaximized) =>
        new(bounds.Left, bounds.Top, (int)Math.Round(bounds.Width / scale), (int)Math.Round(bounds.Height / scale), isMaximized);

    /// <summary>Finds the place for the window now. The screens may be others by now, or have another scale.</summary>
    /// <param name="screens">The one that Windows opens a window on comes first: it is for one whose own screen is gone.</param>
    /// <param name="smallest">In units, as the size is.</param>
    /// <returns>All of it is on one screen, in pixels.</returns>
    public Rectangle On(IReadOnlyList<Screen> screens, Size smallest)
    {
        ArgumentNullException.ThrowIfNull(screens);

        var screen = screens.MaxBy(screen => Shared(screen))!; // the first of those that are alike
        var isGone = Shared(screen) <= 0;
        var (room, scale, frame) = (screen.Room, screen.Scale, (int)(Frame * screen.Scale));
        var (width, height) = (Between(smallest.Width * scale, Width * scale, room.Width + (2 * frame)), Between(smallest.Height * scale, Height * scale, room.Height + frame));
        return isGone
            ? new Rectangle(room.Left + ((room.Width - width) / 2), room.Top + ((room.Height - height) / 2), width, height)
            : new Rectangle(Between(room.Left - frame, Left, room.Right + frame - width), Between(room.Top, Top, room.Bottom + frame - height), width, height);
    }

    /// <summary>How much of the screen the window would have. What is in a file may be any number.</summary>
    private double Shared(Screen screen)
    {
        var width = Math.Min(screen.Room.Right, Left + (Width * screen.Scale)) - Math.Max(screen.Room.Left, Left);
        var height = Math.Min(screen.Room.Bottom, Top + (Height * screen.Scale)) - Math.Max(screen.Room.Top, Top);
        return Math.Max(width, 0) * Math.Max(height, 0);
    }

    /// <summary>The most comes first: where there is not enough room for the least, the window is as large as the room.</summary>
    private static int Between(double least, double wanted, double most) => (int)Math.Round(Math.Min(Math.Max(wanted, least), most));
}

/// <param name="Room">In pixels, without the taskbar.</param>
/// <param name="Scale">How many pixels make a unit.</param>
public sealed record Screen(Rectangle Room, double Scale);
