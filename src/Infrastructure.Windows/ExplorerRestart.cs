using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>Restarts Explorer the way installers do: it is asked to end and saves what it has to, and Windows starts it again
/// as this user.</summary>
internal static partial class ExplorerRestart
{
    private const int KeyLength = 33;
    private const uint EndIfItHangs = 1; // RmForceShutdown

    private static readonly TimeSpan TimeToReturn = TimeSpan.FromSeconds(10);

    /// <exception cref="IOException"/>
    public static void Run()
    {
        try
        {
            if (RunningNow() is { Length: > 0 } processes)
                Restart(processes);
        }
        finally
        {
            // Without it there is no desktop and no taskbar, so its return is not left to chance.
            BringBack();
        }
    }

    private static void Restart(UniqueProcess[] processes)
    {
        ThrowOnError(RmStartSession(out var session, 0, new char[KeyLength]));
        try
        {
            ThrowOnError(RmRegisterResources(session, 0, 0, (uint)processes.Length, processes, 0, 0));

            // Of several processes some may have ended when another does not.
            var error = RmShutdown(session, EndIfItHangs, 0);
            _ = RmRestart(session, 0, 0);
            ThrowOnError(error);
        }
        finally
        {
            _ = RmEndSession(session);
        }
    }

    private static void BringBack()
    {
        for (var waited = Stopwatch.StartNew(); waited.Elapsed < TimeToReturn; Thread.Sleep(100))
        {
            if (GetShellWindow() != 0)
                return;
        }

        try
        {
            Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")).Dispose();
        }
        catch (Win32Exception exception)
        {
            throw new IOException(exception.Message, exception);
        }
    }

    private static UniqueProcess[] RunningNow()
    {
        using var self = Process.GetCurrentProcess();
        List<UniqueProcess> found = [];
        foreach (var process in Process.GetProcessesByName("explorer"))
        {
            using (process)
            {
                try
                {
                    if (process.SessionId == self.SessionId)
                        found.Add(new UniqueProcess { Id = process.Id, StartTime = process.StartTime.ToFileTimeUtc() });
                }
                catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
                {
                    // It has ended on its own.
                }
            }
        }

        return [.. found];
    }

    private static void ThrowOnError(int error)
    {
        if (error != 0)
            throw new IOException(new Win32Exception(error).Message);
    }

    [LibraryImport("rstrtmgr.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RmStartSession(out uint session, int flags, [Out] char[] key);

    [LibraryImport("rstrtmgr.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RmRegisterResources(
        uint session, uint fileCount, nint files, uint processCount, [In] UniqueProcess[] processes, uint serviceCount, nint services);

    [LibraryImport("rstrtmgr.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RmShutdown(uint session, uint flags, nint progress);

    [LibraryImport("rstrtmgr.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RmRestart(uint session, int flags, nint progress);

    [LibraryImport("rstrtmgr.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RmEndSession(uint session);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetShellWindow();

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct UniqueProcess
    {
        public int Id;
        public long StartTime;
    }
}
