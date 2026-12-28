using System.ComponentModel;
using System.Runtime.InteropServices;

namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>A desktop without a taskbar that nobody sees: the person at the computer notices nothing of the windows and icons of a test.</summary>
internal static partial class OnHiddenDesktop
{
    private const uint All = 0x10000000; // GENERIC_ALL
    private const int SizeOfMessage = 48; // MSG

    public static T Run<T>(Func<T> action) => RunAll(1, action)[0];

    /// <summary>Does the same on several threads at once, all of them on one desktop.</summary>
    public static T[] RunAll<T>(int count, Func<T> action)
    {
        var desktop = CreateDesktopW($"WinContextMenuEditor.Tests.{Guid.NewGuid():N}", 0, 0, 0, All, 0);
        if (desktop == 0)
            throw new Win32Exception();

        try
        {
            return Task.WhenAll(Enumerable.Range(0, count).Select(_ => Start()).ToList()).WaitAsync(TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();
        }
        finally
        {
            CloseDesktop(desktop);
        }

        Task<T> Start()
        {
            var result = new TaskCompletionSource<T>();
            var thread = new Thread(() =>
            {
                try
                {
                    // Only a thread without windows may change its desktop, and one for COM objects of a window gets one at once.
                    result.SetResult(SetThreadDesktop(desktop) ? action() : throw new Win32Exception());
                }
                catch (Exception exception)
                {
                    result.SetException(exception);
                }
            });
            thread.Start();
            return result.Task;
        }
    }

    /// <summary>Has the windows of this thread get the messages that have come to them.</summary>
    public static unsafe void TakeMessages()
    {
        var message = stackalloc byte[SizeOfMessage];
        while (PeekMessageW(message, 0, 0, 0, remove: 1))
            DispatchMessageW(message);
    }

    public static uint MessageNamed(string name) => RegisterWindowMessageW(name);

    [LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint CreateDesktopW(string name, nint device, nint mode, uint flags, uint access, nint rights);

    [LibraryImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetThreadDesktop(nint desktop);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseDesktop(nint desktop);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint RegisterWindowMessageW(string name);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool PeekMessageW(void* message, nint window, uint first, uint last, uint remove);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static unsafe partial nint DispatchMessageW(void* message);
}
