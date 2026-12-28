using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

using WinContextMenuEditor.Application.Looks;

namespace WinContextMenuEditor.MenuCaller;

/// <summary>Stands for the code of somebody else that writes to the standard output, and starts a program that would keep it open.</summary>
internal static partial class Noise
{
    private const int StandardOutput = -11;
    private const int StandardError = -12;

    public static int Make(Action<LookAnswer> tell)
    {
        Write();
        using var other = Process.Start(new ProcessStartInfo("ping.exe", "-n 20 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!;
        tell(new LookAnswer(1, 1, Error: null, []));
        Write();
        return 0;
    }

    private static void Write()
    {
        Console.WriteLine("noise");
        var noise = Encoding.UTF8.GetBytes("noise\n");
        foreach (var which in new[] { StandardOutput, StandardError })
            WriteFile(GetStdHandle(which), noise, noise.Length, out _, 0);
    }

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetStdHandle(int which);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WriteFile(nint file, byte[] bytes, int count, out int written, nint overlapped);
}
