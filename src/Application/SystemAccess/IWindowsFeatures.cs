namespace WinContextMenuEditor.Application.SystemAccess;

/// <summary>What Windows knows of itself, for everybody to read.</summary>
public interface IWindowsFeatures
{
    /// <summary>True for a part of Windows that is switched on. Windows brings many that are not, and switches them on later.</summary>
    /// <param name="feature">The number by which Windows knows it.</param>
    /// <returns>False also for one that this Windows does not know.</returns>
    bool IsOn(int feature);

    /// <summary>The two letters of a country or a region.</summary>
    /// <param name="number">The one that Windows has for it.</param>
    /// <returns>Null for a number that stands for none.</returns>
    string? LettersOfRegion(int number);
}
