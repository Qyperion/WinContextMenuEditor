using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Security;

using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>Tells for which processor a library is, from its header alone.</summary>
internal static class Processors
{
    private const int Header = 4096;

    /// <summary>Tells whether Explorer, which is of the processor of Windows itself, can load the library.</summary>
    /// <param name="ofWindows">Not that of this process: Windows runs programs for other processors too, each in a process of its own.</param>
    public static LibraryFit FitOf(string path, Architecture ofWindows) => ProcessorOf(path) switch
    {
        null => LibraryFit.Fits,
        { } processor when processor == ofWindows => LibraryFit.Fits,
        Architecture.X64 when ofWindows is Architecture.Arm64 => LibraryFit.EmulatedX64,
        Architecture.X86 when ofWindows is Architecture.Arm64 => LibraryFit.EmulatedX86,
        _ => LibraryFit.Foreign,
    };

    /// <returns>Null for what is no library, cannot be read or may be for any.</returns>
    private static Architecture? ProcessorOf(string path)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, Header);
            var headers = new PEHeaders(file);

            // One of .NET may be for any processor though it has the number of x86. Without a header of its own it is no library.
            return headers.PEHeader is null || headers is { CorHeader: not null, CoffHeader.Machine: Machine.I386 } ? null : Of(headers.CoffHeader.Machine);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException or BadImageFormatException or ArgumentException)
        {
            // The last one is for a file of more than two gigabytes.
            return null;
        }
    }

    /// <remarks>A library for ARM64 that emulated programs can load as well (ARM64X) has the number of ARM64 in its file. One that is ARM64 code for emulated programs alone
    /// (ARM64EC) has that of x64, and Explorer loads it as little as one of x64.</remarks>
    private static Architecture? Of(Machine machine) => machine switch
    {
        Machine.Amd64 => Architecture.X64,
        Machine.Arm64 => Architecture.Arm64,
        Machine.I386 => Architecture.X86,
        Machine.ArmThumb2 => Architecture.Arm,
        _ => null,
    };
}
