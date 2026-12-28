using Microsoft.Win32;

using System.ComponentModel;
using System.Diagnostics;
using System.Security;

using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Infrastructure.Windows.Watching;

/// <param name="root">The key under <c>HKEY_CURRENT_USER</c> that all of it lies in: empty, but for a test.</param>
/// <param name="program">The app that is started.</param>
/// <param name="window">What the icon is found by while it is there.</param>
/// <param name="toasts">The notifications it shows.</param>
/// <param name="name">What the notifications call the app.</param>
public sealed class WatchIcon(string root, string program, string window, Toasts toasts, string name) : IWatchIcon
{
    /// <summary>What the app is started with to be the icon.</summary>
    public const string Argument = "--icon";

    /// <summary>What it is started with to end the icon.</summary>
    public const string EndArgument = "--end-icon";

    /// <summary>The installer looks for a window of this name too: it starts the icon again after an update.</summary>
    public const string WindowName = "WinContextMenuEditor.Icon";

    private const string Entry = "WinContextMenuEditor";
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>Where Windows keeps what the user has turned off under "Startup apps".</summary>
    private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    /// <summary>Where Windows keeps which icons are always to be seen.</summary>
    private const string Icons = @"Control Panel\NotifyIconSettings";

    private const uint Close = 0x0010; // WM_CLOSE
    private const int AccessDenied = 5;

    private static readonly TimeSpan TimeToEnd = TimeSpan.FromSeconds(10);

    public static WatchIcon OfThisApp { get; } = new("", Environment.ProcessPath ?? "", WindowName, Toasts.OfThisApp, Entry);

    /// <summary>True while an icon is there, of whichever copy of the app.</summary>
    public static bool IsThere => MessageWindow.Find(WindowName, hearsAll: true).Count > 0;

    private string Command => $"\"{program}\" {Argument}";

    public WatchIconState Read()
    {
        try
        {
            using var run = Registry.CurrentUser.OpenSubKey(root + Run);
            using var approved = Registry.CurrentUser.OpenSubKey(root + Approved);

            // An odd first byte is how Windows notes what is turned off.
            return run?.GetValue(Entry) is not string ? WatchIconState.Off
                : approved?.GetValue(Entry) is byte[] { Length: > 0 } mark && (mark[0] & 1) != 0 ? WatchIconState.NotStarted
                : WatchIconState.On;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            return WatchIconState.Off;
        }
    }

    public void TurnOn() => Try(() =>
    {
        // One of another copy of the app would go on in the place of this one.
        End();
        toasts.Register(name);
        using (var run = Registry.CurrentUser.CreateSubKey(root + Run))
            run.SetValue(Entry, Command);

        try
        {
            Process.Start(new ProcessStartInfo(program, Argument) { UseShellExecute = false, WorkingDirectory = Environment.SystemDirectory })?.Dispose();
        }
        catch (Win32Exception exception)
        {
            throw new IOException(exception.Message, exception);
        }
    });

    public void TurnOff() => Try(() =>
    {
        End();
        foreach (var path in new[] { Run, Approved })
        {
            using var key = Registry.CurrentUser.OpenSubKey(root + path, writable: true);
            key?.DeleteValue(Entry, throwOnMissingValue: false);
        }

        toasts.Unregister();
    });

    public void Repair()
    {
        using var run = Registry.CurrentUser.OpenSubKey(root + Run);
        if (run?.GetValue(Entry) is string command && command.Split('"') is ["", var file, ..] && !File.Exists(file))
            TurnOn();
    }

    public void Remove()
    {
        TurnOff();
        Try(() =>
        {
            using var icons = Registry.CurrentUser.OpenSubKey(root + Icons, writable: true);
            if (icons is null)
                return;

            foreach (var key in icons.GetSubKeyNames())
            {
                using var icon = icons.OpenSubKey(key);
                if ((icon?.GetValue("ExecutablePath") as string)?.EndsWith($@"\{Path.GetFileName(program)}", StringComparison.OrdinalIgnoreCase) is true)
                    icons.DeleteSubKeyTree(key, throwOnMissingSubKey: false);
            }
        });
    }

    public void RemoveForAll()
    {
        foreach (var user in Registry.Users.GetSubKeyNames())
        {
            try
            {
                using var run = Registry.Users.OpenSubKey($@"{user}\{root}{Run}", writable: true);
                if (run?.GetValue(Entry) is string command && command.StartsWith($"\"{program}\"", StringComparison.OrdinalIgnoreCase))
                    run.DeleteValue(Entry, throwOnMissingValue: false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
            {
                // It is one of Windows' own accounts, or the rights are missing.
            }
        }
    }

    /// <summary>Ends the icon and waits until its process is gone: then nobody holds the files of the app.</summary>
    /// <exception cref="IOException">It did not end: it runs with more rights than this process.</exception>
    public void End()
    {
        foreach (var found in MessageWindow.Find(window, hearsAll: true))
        {
            try
            {
                using var process = Process.GetProcessById(MessageWindow.ProcessOf(found));
                MessageWindow.Post(found, Close);
                if (!process.WaitForExit(TimeToEnd))
                    throw new IOException(new Win32Exception(AccessDenied).Message);
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception)
            {
                // It has just ended.
            }
        }
    }

    /// <summary>Ends the icons of this copy of the app of others who are signed in at the same time: no message reaches them, and they would hold
    /// its files. It takes administrator rights. Nothing is lost with an icon; it is back when they sign in the next time.</summary>
    public void EndOfOthers()
    {
        Privileges.Enable("SeDebugPrivilege");
        using var self = Process.GetCurrentProcess();
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(program)))
        {
            using (process)
            {
                try
                {
                    if (process.SessionId == self.SessionId || !IsOfThisCopy(CommandLines.Of(process)))
                        continue;

                    process.Kill();
                    process.WaitForExit(TimeToEnd);
                }
                catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
                {
                    // It has just ended.
                }
            }
        }
    }

    /// <summary>True for the icon of this copy of the app, but not for its window.</summary>
    internal bool IsOfThisCopy(string? commandLine) => commandLine is not null
        && commandLine.Contains(program, StringComparison.OrdinalIgnoreCase) && commandLine.EndsWith($" {Argument}", StringComparison.Ordinal);

    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or SecurityException)
        {
            throw new IOException(exception.Message, exception);
        }
    }
}
