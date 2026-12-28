using Microsoft.Win32;

using WinContextMenuEditor.Application.Copies;

namespace WinContextMenuEditor.Infrastructure.Windows.Copies;

/// <summary>Says where a copy is from.</summary>
public static class ThisComputer
{
    /// <summary>The folder of the user, whose name a copy leaves out.</summary>
    public static string Profile { get; } = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd('\\');

    public static CopyOrigin Origin(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        return new CopyOrigin(clock.GetLocalNow(), Environment.MachineName, WindowsName(), typeof(ThisComputer).Assembly.GetName().Version?.ToString(3) ?? "");
    }

    private static string WindowsName()
    {
        using var key = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion");
        var version = Environment.OSVersion.Version;

        // The name in the registry is still that of Windows 10.
        return $"Windows {(version.Build >= 22000 ? "11" : "10")} {key?.GetValue("DisplayVersion")} ({version.Build}.{key?.GetValue("UBR")})";
    }
}
