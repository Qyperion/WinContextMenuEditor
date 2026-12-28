using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;

namespace WinContextMenuEditor.Infrastructure.Windows.Watching;

public enum WindowCall
{
    /// <summary>The user wants to see the window.</summary>
    Show = 0x8001, // WM_APP + 1

    /// <summary>The user wants to see what is new.</summary>
    ShowNews,

    /// <summary>There is something new to list, or an item was turned off or on without the window.</summary>
    MenusChanged,
}

/// <summary>What the icon and a second start of the app tell the window that is open, which is in a process of its own. Each user has one window, and so
/// has each folder that the app keeps its data in.</summary>
public sealed partial class WindowCalls : IDisposable
{
    private const nint Heard = 1;
    private const uint UnlessItHangs = 0x2; // SMTO_ABORTIFHUNG

    private static readonly TimeSpan TimeToHear = TimeSpan.FromSeconds(10);

    private readonly MessageWindow _window;
    private readonly List<WindowCall> _waiting = [];
    private Action<WindowCall>? _onCall;

    /// <summary>To be called from the thread of the window, which also gets the calls.</summary>
    /// <param name="name">What others find the window by.</param>
    private WindowCalls(string name)
    {
        _window = new MessageWindow(name, hearsAll: false, (message, _, _) =>
        {
            if (!Enum.IsDefined((WindowCall)message))
                return null;

            // Whoever has called waits to be heard, not for what comes of it.
            MessageWindow.Answer(Heard);
            Take((WindowCall)message);
            return Heard;
        });

        // A window that somebody has started as administrator does not hear others otherwise.
        foreach (var call in Enum.GetValues<WindowCall>())
            _window.HearFromAll((uint)call);
    }

    private static string NameOfUser { get; } = NameFor(UserId(), AppFolder.OfUser);

    /// <summary>For a new window. One that is there already is told what this start is for.</summary>
    /// <returns>Null when it has heard: then there is nothing left to do here.</returns>
    public static WindowCalls? Open(WindowCall call) => Open(NameOfUser, call);

    internal static WindowCalls? Open(string name, WindowCall call)
    {
        // Of two starts at the same moment neither would find the window of the other.
        using var turn = new Turn(name);
        return Tell(name, call) ? null : new WindowCalls(name);
    }

    /// <summary>For a window that goes on after it was not called any more.</summary>
    public static WindowCalls Again() => new(NameOfUser);

    /// <returns>False when no window is open, or it hangs.</returns>
    public static bool Tell(WindowCall call) => Tell(NameOfUser, call);

    internal static bool Tell(string name, WindowCall call)
    {
        var windows = MessageWindow.Find(name, hearsAll: false);
        if (call is WindowCall.MenusChanged)
        {
            foreach (var window in windows)
                MessageWindow.Post(window, (uint)call);
            return windows.Count > 0;
        }

        return windows.Any(window =>
        {
            // The user has just started or pressed something here, so this process may let another one come to the front.
            AllowSetForegroundWindow(MessageWindow.ProcessOf(window));
            return SendMessageTimeoutW(window, (uint)call, 0, 0, UnlessItHangs, (uint)TimeToHear.TotalMilliseconds, out var answer) != 0 && answer == Heard;
        });
    }

    /// <summary>Takes the calls from now on, first of all those that have come before the window was there to be shown.</summary>
    public void Listen(Action<WindowCall> onCall)
    {
        ArgumentNullException.ThrowIfNull(onCall);

        _onCall = onCall;
        foreach (var call in _waiting)
            onCall(call);
        _waiting.Clear();
    }

    /// <summary>Is not called any more. The next start opens a window of its own.</summary>
    public void Dispose() => _window.Dispose();

    /// <summary>The name of a window may not be as long as that of a folder.</summary>
    internal static string NameFor(string user, string folder) =>
        $"WinContextMenuEditor.Window.{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{user}|{Path.TrimEndingDirectorySeparator(folder).ToUpperInvariant()}")))}";

    private static string UserId()
    {
        using var user = WindowsIdentity.GetCurrent();
        return user.User?.Value ?? user.Name;
    }

    private void Take(WindowCall call)
    {
        if (_onCall is null)
            _waiting.Add(call);
        else
            _onCall(call);
    }

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(int process);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint SendMessageTimeoutW(nint window, uint message, nint first, nint second, uint flags, uint time, out nint answer);

    /// <summary>One start at a time looks for the window and makes its own. Nobody waits for long: rather two windows than none.</summary>
    private readonly struct Turn : IDisposable
    {
        private readonly Mutex? _mutex;

        public Turn(string name)
        {
            try
            {
                var mutex = new Mutex(initiallyOwned: false, $@"Local\{name}");
                if (HasTurn(mutex))
                    _mutex = mutex;
                else
                    mutex.Dispose();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
            {
                // It is of a start with other rights.
            }
        }

        public void Dispose()
        {
            _mutex?.ReleaseMutex();
            _mutex?.Dispose();
        }

        private static bool HasTurn(Mutex mutex)
        {
            try
            {
                return mutex.WaitOne(TimeToHear);
            }
            catch (AbandonedMutexException)
            {
                // The one before has ended in the middle.
                return true;
            }
        }
    }
}
