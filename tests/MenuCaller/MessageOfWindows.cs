using System.ComponentModel;
using System.Runtime.InteropServices;

namespace WinContextMenuEditor.MenuCaller;

/// <summary>Catches the message Windows shows when it cannot start something.</summary>
internal static partial class MessageOfWindows
{
    private const uint All = 0x10000000; // GENERIC_ALL
    private const uint Close = 0x10; // WM_CLOSE
    private const uint OwnerWindow = 4; // GW_OWNER

    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(20);

    /// <summary>The window of the menu.</summary>
    public static nint Owner { get; private set; }

    public static void Run(Action action)
    {
        // A thread for objects of COM that have a window gets one at once, and no other desktop from then on.
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                OnHiddenDesktop(action);
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.Start();
        thread.Join();
        if (failure is not null)
            throw new InvalidOperationException(failure.Message, failure);
    }

    private static void OnHiddenDesktop(Action action)
    {
        var desktop = CreateDesktopW($"WinContextMenuEditor.Tests.{Guid.NewGuid():N}", 0, 0, 0, All, 0);
        if (desktop == 0 || !SetThreadDesktop(desktop))
            throw new Win32Exception();

        Owner = CreateWindowExW(0, "Static", "The menu", 0, 0, 0, 0, 0, 0, 0, 0, 0);
        var watch = Task.Factory.StartNew(() => Watch(desktop), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        action();
        Console.WriteLine($"message of {watch.GetAwaiter().GetResult()}");
    }

    private static string Watch(nint desktop)
    {
        SetThreadDesktop(desktop);
        for (var clock = System.Diagnostics.Stopwatch.StartNew(); clock.Elapsed < LongestWait; Thread.Sleep(20))
        {
            var found = FindWindowW("#32770", null);
            if (found == 0)
                continue;

            var title = new char[64];
            var owner = GetWindow(found, OwnerWindow);
            var length = owner == 0 ? 0 : GetWindowTextW(owner, title, title.Length);
            PostMessageW(found, Close, 0, 0);
            return owner == 0 ? "nobody" : new string(title, 0, length);
        }

        return "nothing";
    }

    [LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint CreateDesktopW(string name, nint device, nint mode, uint flags, uint access, nint rights);

    [LibraryImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetThreadDesktop(nint desktop);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint CreateWindowExW(
        uint extendedStyle, string className, string title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint FindWindowW(string className, string? title);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetWindow(nint window, uint which);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetWindowTextW(nint window, [Out] char[] text, int length);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(nint window, uint message, nint first, nint second);
}
