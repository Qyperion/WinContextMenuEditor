using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace WinContextMenuEditor.Infrastructure.Windows.Watching;

/// <summary>A window nobody sees, for what Windows and other parts of the app have to say. It belongs to the thread that made it, whose loop of
/// messages brings them.</summary>
public sealed unsafe partial class MessageWindow : IDisposable
{
    private const int CreateWindow = 0x81; // WM_NCCREATE
    private const int ClassExists = 1410;
    private const nint MessageOnly = -3; // HWND_MESSAGE
    private const uint Allow = 1; // MSGFLT_ALLOW

    private static readonly ConcurrentDictionary<nint, MessageWindow> Windows = [];

    [ThreadStatic]
    private static MessageWindow? _beingMade;

    private readonly Func<uint, nint, nint, nint?> _handle;

    /// <param name="name">What others find the window by.</param>
    /// <param name="hearsAll">True for one that also gets what Windows tells all windows, such as that the taskbar is there anew.</param>
    /// <param name="handle">Takes a message and its two parameters; null leaves it to Windows.</param>
    /// <exception cref="Win32Exception"/>
    public MessageWindow(string name, bool hearsAll, Func<uint, nint, nint, nint?> handle)
    {
        ArgumentNullException.ThrowIfNull(name);

        _handle = handle;
        fixed (char* className = name)
        {
            var description = new WindowClass { Size = sizeof(WindowClass), Procedure = &OnMessage, Module = GetModuleHandleW(0), Name = className };
            if (RegisterClassExW(in description) == 0 && Marshal.GetLastPInvokeError() is not ClassExists and var error)
                throw new Win32Exception(error);
        }

        _beingMade = this;
        Handle = CreateWindowExW(0, name, name, 0, 0, 0, 0, 0, hearsAll ? 0 : MessageOnly, 0, GetModuleHandleW(0), 0);
        _beingMade = null;
        if (Handle == 0)
            throw new Win32Exception();
    }

    public nint Handle { get; private set; }

    /// <summary>Finds the windows of this name on the same desktop, of whichever process.</summary>
    /// <param name="hearsAll">See the constructor.</param>
    public static IReadOnlyList<nint> Find(string name, bool hearsAll)
    {
        List<nint> found = [];
        for (nint window = 0; (window = FindWindowExW(hearsAll ? 0 : MessageOnly, window, name, null)) != 0;)
            found.Add(window);
        return found;
    }

    /// <summary>Lets the sender of the message that is being handled go on. To anybody else it does nothing.</summary>
    public static void Answer(nint answer) => ReplyMessage(answer);

    /// <summary>Lets the message in also from a process with fewer rights than this one.</summary>
    public void HearFromAll(uint message) => ChangeWindowMessageFilterEx(Handle, message, Allow, 0);

    /// <returns>False when the window is gone.</returns>
    public static bool Post(nint window, uint message, nint first = 0, nint second = 0) => PostMessageW(window, message, first, second);

    public static int ProcessOf(nint window)
    {
        _ = GetWindowThreadProcessId(window, out var process);
        return (int)process;
    }

    public void Dispose()
    {
        if (Handle == 0)
            return;

        var window = Handle;
        Handle = 0;
        DestroyWindow(window);
        Windows.TryRemove(window, out _);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint OnMessage(nint window, uint message, nint first, nint second)
    {
        // It gets its first messages before anybody knows its handle.
        if (message is CreateWindow && _beingMade is { } made)
            Windows[window] = made;

        try
        {
            if (Windows.GetValueOrDefault(window)?._handle(message, first, second) is { } answer)
                return answer;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception)
        {
            // Nothing may get out into the code of Windows, and there is nobody here to tell.
        }

        return DefWindowProcW(window, message, first, second);
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial ushort RegisterClassExW(in WindowClass description);

    [LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint CreateWindowExW(uint extendedStyle, string className, string title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint module, nint parameter);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(nint window);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint DefWindowProcW(nint window, uint message, nint first, nint second);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint FindWindowExW(nint parent, nint after, string className, string? title);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(nint window, uint message, nint first, nint second);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReplyMessage(nint answer);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ChangeWindowMessageFilterEx(nint window, uint message, uint action, nint result);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetWindowThreadProcessId(nint window, out uint process);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetModuleHandleW(nint name);

    /// <summary>WNDCLASSEXW</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct WindowClass
    {
        public int Size;
        public uint Style;
        public delegate* unmanaged[Stdcall]<nint, uint, nint, nint, nint> Procedure;
        public int ClassExtra;
        public int WindowExtra;
        public nint Module;
        public nint Icon;
        public nint Cursor;
        public nint Background;
        public char* MenuName;
        public char* Name;
        public nint SmallIcon;
    }
}
