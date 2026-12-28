using Microsoft.Win32;

namespace WinContextMenuEditor.Infrastructure.Windows;

public static class WindowsTheme
{
    private const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    /// <summary>The menus of Explorer follow the theme of apps, not that of the taskbar.</summary>
    public static bool IsDark
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(Personalize);
            return key?.GetValue("AppsUseLightTheme") is 0;
        }
    }
}
