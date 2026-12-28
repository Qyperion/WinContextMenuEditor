using System.ComponentModel;
using System.Runtime.InteropServices;

namespace WinContextMenuEditor.Infrastructure.Windows.Watching;

/// <param name="Text">Null for a line between the others.</param>
/// <param name="IsDefault">True for what a click on the icon does as well.</param>
public sealed record IconCommand(string? Text, Action? Run, bool IsChecked = false, bool IsDefault = false);

/// <summary>An icon in the notification area of the taskbar, with a menu. It needs no window that somebody sees, and lives on the thread that made
/// it.</summary>
public sealed unsafe partial class NotifyIcon : IDisposable
{
    private const nint OfProgram = 32512; // the number the compiler gives the icon of the program

    private const uint Id = 1;
    private const uint FromIcon = 0x8001; // WM_APP + 1
    private const uint RunActions = 0x8002;
    private const uint Close = 0x0010; // WM_CLOSE
    private const uint AskToEnd = 0x0011; // WM_QUERYENDSESSION
    private const uint End = 0x0016; // WM_ENDSESSION
    private const uint TimeIsOver = 0x0113; // WM_TIMER
    private const uint Nothing = 0x0000; // WM_NULL
    private const uint MenuAsked = 0x007B; // WM_CONTEXTMENU
    private const uint Selected = 0x0400; // NIN_SELECT
    private const uint SelectedByKey = 0x0401; // NIN_KEYSELECT
    private const uint BalloonClicked = 0x0405; // NIN_BALLOONUSERCLICK

    private const uint Add = 0, Modify = 1, Delete = 2, SetFocus = 3, SetVersion = 4;
    private const uint HasMessage = 0x1, HasIcon = 0x2, HasTip = 0x4, HasBalloon = 0x10, ShowsTip = 0x80;
    private const uint OwnBalloonIcon = 0x4, LargeIcon = 0x20, KeepsQuiet = 0x80, WithoutSound = 0x10;
    private const uint Version = 4;

    private const int LongestTip = 127, LongestTitle = 63, LongestText = 255;

    /// <summary>A busy taskbar may take a while to answer, above all when the user has just signed in.</summary>
    private const int MostTries = 30;
    private const uint TimeBetweenTries = 2000;

    private readonly MessageWindow _window;
    private readonly Func<IReadOnlyList<IconCommand>> _commands;
    private readonly Queue<Action> _actions = [];
    private readonly uint _taskbarIsThere;
    private readonly nint _icon;
    private readonly nint _largeIcon;

    private string _tip;
    private Action? _onBalloonClick;
    private int _tries;
    private bool _isEnding;

    /// <param name="name">What others find the window of the icon by.</param>
    /// <param name="commands">Gives the menu each time it opens.</param>
    /// <exception cref="Win32Exception"/>
    public NotifyIcon(string name, string tip, Func<IReadOnlyList<IconCommand>> commands)
    {
        (_tip, _commands) = (tip, commands);
        _taskbarIsThere = RegisterWindowMessageW("TaskbarCreated");
        _icon = Load(width: 49); // SM_CXSMICON
        _largeIcon = Load(width: 11); // SM_CXICON
        _window = new MessageWindow(name, hearsAll: true, OnMessage);

        // An app that runs with more rights than Explorer would not hear of a new taskbar.
        _window.HearFromAll(_taskbarIsThere);
        Show();
    }

    /// <summary>True when the icon is in the taskbar. Without a taskbar it waits for one.</summary>
    public bool IsShown { get; private set; }

    /// <summary>What it says when the mouse is over it.</summary>
    public string Tip
    {
        get => _tip;
        set
        {
            if (_tip == value)
                return;

            _tip = value;
            if (IsShown)
                Notify(Modify, HasTip | ShowsTip);
        }
    }

    /// <summary>Takes the messages of the thread until the icon is closed.</summary>
    public void Run()
    {
        while (GetMessageW(out var message, 0, 0, 0) > 0)
        {
            TranslateMessage(in message);
            DispatchMessageW(in message);
        }
    }

    /// <summary>Has something done on the thread of the icon. It may be called from any thread.</summary>
    public void Post(Action action)
    {
        lock (_actions)
            _actions.Enqueue(action);
        MessageWindow.Post(_window.Handle, RunActions);
    }

    /// <summary>Takes the icon away and ends <see cref="Run"/>.</summary>
    public void Quit()
    {
        if (_isEnding)
            return;

        _isEnding = true;
        Remove();
        PostQuitMessage(0);
    }

    /// <summary>Says something beside the icon, in the way Windows shows it for icons: without a button. Nothing is registered for it.</summary>
    /// <returns>False when there is no icon to say it.</returns>
    public bool Say(string title, string text, Action onClick)
    {
        if (!IsShown)
            return false;

        _onBalloonClick = onClick;
        var data = NewData(HasBalloon);
        data.BalloonFlags = OwnBalloonIcon | LargeIcon | KeepsQuiet | WithoutSound;
        data.BalloonIcon = _largeIcon;
        Copy(title, data.BalloonTitle, LongestTitle);
        Copy(text, data.Balloon, LongestText);
        return Shell_NotifyIconW(Modify, ref data);
    }

    public void Dispose()
    {
        Remove();
        _window.Dispose();
        DestroyIcon(_icon);
        DestroyIcon(_largeIcon);
    }

    private nint? OnMessage(uint message, nint first, nint second)
    {
        switch (message)
        {
            case FromIcon:
                OnIcon((uint)second & 0xFFFF, (short)(first & 0xFFFF), (short)((first >> 16) & 0xFFFF));
                return 0;
            case RunActions:
                RunPosted();
                return 0;
            case TimeIsOver:
                KillTimer(_window.Handle, Id);
                Show();
                return 0;
            // Whoever installs a newer version asks first, and the user when they sign out.
            case AskToEnd:
                return 1;
            case End when first != 0:
            case Close:
                Quit();
                return 0;
            case var other when other == _taskbarIsThere && other != 0:
                IsShown = false;
                _tries = 0;
                Show();
                return 0;
            default:
                return null;
        }
    }

    private void OnIcon(uint what, int x, int y)
    {
        switch (what)
        {
            case Selected or SelectedByKey:
                _commands().FirstOrDefault(command => command.IsDefault)?.Run?.Invoke();
                break;
            case MenuAsked:
                OpenMenu(x, y);
                break;
            case BalloonClicked:
                _onBalloonClick?.Invoke();
                break;
        }
    }

    private void OpenMenu(int x, int y)
    {
        var commands = _commands();
        var menu = CreatePopupMenu();
        for (var index = 0; index < commands.Count; index++)
        {
            var command = commands[index];
            AppendMenuW(menu, command.Text is null ? 0x800u : command.IsChecked ? 0x8u : 0, index + 1, command.Text);
            if (command.IsDefault)
                SetMenuDefaultItem(menu, (uint)index, isPosition: 1);
        }

        // Without these two the menu would stay open when the user clicks beside it.
        SetForegroundWindow(_window.Handle);
        var chosen = TrackPopupMenuEx(menu, 0x100 | 0x2, x, y, _window.Handle, 0); // TPM_RETURNCMD | TPM_RIGHTBUTTON
        MessageWindow.Post(_window.Handle, Nothing);
        DestroyMenu(menu);
        if (chosen == 0)
        {
            Notify(SetFocus, 0);
            return;
        }

        commands[chosen - 1].Run?.Invoke();
    }

    private void RunPosted()
    {
        while (true)
        {
            Action? action;
            lock (_actions)
            {
                if (!_actions.TryDequeue(out action))
                    return;
            }

            action();
        }
    }

    private void Show()
    {
        if (IsShown || _isEnding)
            return;

        // One that was too slow to answer may have taken the icon all the same.
        IsShown = Notify(Add, HasMessage | HasIcon | HasTip | ShowsTip) || Notify(Modify, HasMessage | HasIcon | HasTip | ShowsTip);
        if (IsShown)
            Notify(SetVersion, 0);
        else if (FindWindowW("Shell_TrayWnd", null) != 0 && ++_tries < MostTries)
            SetTimer(_window.Handle, Id, TimeBetweenTries, 0);
    }

    private void Remove()
    {
        if (IsShown)
            Notify(Delete, 0);
        IsShown = false;
    }

    private bool Notify(uint what, uint flags)
    {
        var data = NewData(flags);
        return Shell_NotifyIconW(what, ref data);
    }

    private IconData NewData(uint flags)
    {
        var data = new IconData { Size = sizeof(IconData), Window = _window.Handle, Id = Id, Flags = flags, Message = FromIcon, Icon = _icon, Version = Version };
        Copy(_tip, data.Tip, LongestTip);
        return data;
    }

    private static nint Load(int width)
    {
        const uint icon = 1; // IMAGE_ICON

        var size = GetSystemMetrics(width);
        return LoadImageW(GetModuleHandleW(0), OfProgram, icon, size, size, 0);
    }

    private static void Copy(string text, char* to, int longest)
    {
        var length = Math.Min(text.Length, longest);
        text.AsSpan(0, length).CopyTo(new Span<char>(to, length));
        to[length] = '\0';
    }

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool Shell_NotifyIconW(uint what, ref IconData data);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint LoadImageW(nint module, nint name, uint type, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetSystemMetrics(int index);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint RegisterWindowMessageW(string name);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint FindWindowW(string className, string? title);



    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetMessageW(out Message message, nint window, uint first, uint last);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TranslateMessage(in Message message);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint DispatchMessageW(in Message message);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial void PostQuitMessage(int exitCode);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nuint SetTimer(nint window, nuint id, uint milliseconds, nint procedure);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool KillTimer(nint window, nuint id);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint CreatePopupMenu();

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AppendMenuW(nint menu, uint flags, nint id, string? text);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetMenuDefaultItem(nint menu, uint item, uint isPosition);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint window, nint parameters);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyMenu(nint menu);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint icon);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetModuleHandleW(nint name);

    /// <summary>NOTIFYICONDATAW</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct IconData
    {
        public int Size;
        public nint Window;
        public uint Id;
        public uint Flags;
        public uint Message;
        public nint Icon;
        public fixed char Tip[LongestTip + 1];
        public uint State;
        public uint StateMask;
        public fixed char Balloon[LongestText + 1];
        public uint Version;
        public fixed char BalloonTitle[LongestTitle + 1];
        public uint BalloonFlags;
        public Guid Item;
        public nint BalloonIcon;
    }

    /// <summary>MSG</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Number;
        public nint First;
        public nint Second;
        public uint Time;
        public int X;
        public int Y;
        public uint Private;
    }
}
