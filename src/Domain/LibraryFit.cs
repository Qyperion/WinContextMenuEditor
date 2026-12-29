namespace WinContextMenuEditor.Domain;

/// <summary>Whether Explorer can load a library. It is of the processor of Windows itself, and loads those of no other.</summary>
public enum LibraryFit
{
    /// <summary>It can, or nothing is known of the file.</summary>
    Fits,

    /// <summary>The library is for x64, and this Windows is for ARM64. What extends the classic menu Windows loads into a process that is emulated, and the menu shows it.</summary>
    EmulatedX64,

    /// <summary>The library is for 32-bit programs, and this Windows is for ARM64. It may be as with x64, but nobody has seen it.</summary>
    EmulatedX86,

    /// <summary>Nothing of this Windows loads it for a menu.</summary>
    Foreign,
}
