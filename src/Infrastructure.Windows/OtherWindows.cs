using System.ComponentModel;
using System.Diagnostics;

using WinContextMenuEditor.Infrastructure.Windows.Watching;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>Finds other windows of the same copy of this app, of whichever user. The icon in the notification area of this user is none: it
/// ends when it is asked to.</summary>
public static class OtherWindows
{
    public static bool AreOpen()
    {
        using var self = Process.GetCurrentProcess();
        var isOpen = false;
        var icons = MessageWindow.Find(WatchIcon.WindowName, hearsAll: true).Select(MessageWindow.ProcessOf).ToHashSet();
        foreach (var process in Process.GetProcessesByName(self.ProcessName))
        {
            using (process)
                isOpen |= process.Id != self.Id && !icons.Contains(process.Id) && IsSameFile(process);
        }

        return isOpen;

        bool IsSameFile(Process other)
        {
            try
            {
                return string.Equals(other.MainModule?.FileName, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
            {
                // It has just ended, or it is of somebody else: then the uninstaller waits for it, and tells of it.
                return false;
            }
        }
    }
}
