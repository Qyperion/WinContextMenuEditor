using Microsoft.Win32.SafeHandles;

using System.ComponentModel;
using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Infrastructure.Windows;

public sealed partial class Starter : IStarter
{
    private const int Cancelled = 1223; // ERROR_CANCELLED

    private static readonly TimeSpan TimeBetweenLooks = TimeSpan.FromMilliseconds(50);

    public async Task<StartOutcome> StartAsync(IReadOnlyList<Launch> launches, nint window, TimeSpan patience)
    {
        ArgumentNullException.ThrowIfNull(launches);

        SafeProcessHandle? last = null;
        try
        {
            foreach (var launch in launches)
            {
                var (error, process) = await Task.Run(() => ShellThread.Run(() => (ShellStart.Quietly(launch, window, out var started), started))).ConfigureAwait(false);
                last?.Dispose();
                last = process == 0 ? null : new SafeProcessHandle(process, ownsHandle: true);
                if (error == Cancelled)
                    return new StartOutcome(IsRefused: true, ExitCode: null);
                if (error != 0)
                    throw new IOException(message: null, new Win32Exception(error));
            }

            return new StartOutcome(IsRefused: false, last is null ? null : await EndOfAsync(last, patience).ConfigureAwait(false));
        }
        finally
        {
            last?.Dispose();
        }
    }

    /// <returns>Null when it still runs.</returns>
    private static async Task<int?> EndOfAsync(SafeProcessHandle process, TimeSpan patience)
    {
        for (var end = TimeProvider.System.GetTimestamp(); TimeProvider.System.GetElapsedTime(end) < patience; await Task.Delay(TimeBetweenLooks).ConfigureAwait(false))
        {
            if (WaitForSingleObject(process, milliseconds: 0) == 0)
                return GetExitCodeProcess(process, out var code) ? code : null;
        }

        return null;
    }

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint WaitForSingleObject(SafeProcessHandle process, uint milliseconds);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetExitCodeProcess(SafeProcessHandle process, out int code);
}
