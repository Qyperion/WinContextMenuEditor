using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.SystemAccess;

public interface IModuleIcons
{
    /// <summary>Loads an icon without running code of the file that holds it.</summary>
    /// <param name="size">The width and height wanted, in pixels.</param>
    /// <returns>Null when the file has no such icon.</returns>
    IconPixels? Load(ModuleIcon icon, int size);
}

/// <param name="Bgra">Rows from the top, four bytes a pixel, colors multiplied by their opacity.</param>
public sealed record IconPixels(int Width, int Height, byte[] Bgra);
