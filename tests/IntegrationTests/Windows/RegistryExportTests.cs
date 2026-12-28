using AwesomeAssertions;

using Microsoft.Win32;

using System.Diagnostics;

using WinContextMenuEditor.Application.Export;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public sealed class RegistryExportTests : IDisposable
{
    private static readonly RegistryLocation Key = new(Hive.CurrentUser, @"Software\Classes\*\shell\Інструмент");

    private readonly TemporaryRegistry _registry = new();

    public void Dispose() => _registry.Dispose();

    [Fact]
    public void Text_IsWhatWindowsExports()
    {
        // Arrange
        _registry.Write(
            Key,
            ("", "Відкрити \"тут\"", RegistryValueKind.String),
            ("Icon", @"%SystemRoot%\System32\a rather long name of a library.dll,-105", RegistryValueKind.ExpandString),
            (@"back\slash", 0x20, RegistryValueKind.DWord),
            ("Big", 5L, RegistryValueKind.QWord),
            ("Lines", new[] { "one", "two" }, RegistryValueKind.MultiString),
            ("Bytes", new byte[] { 1, 2, 3 }, RegistryValueKind.Binary),
            ("LegacyDisable", Array.Empty<byte>(), RegistryValueKind.None));
        _registry.Write(Key.Child("command"), ("", "\"C:\\Tools\\tool.exe\" \"%1\"", RegistryValueKind.String));
        _registry.Write(Key.Child("empty"));
        var location = _registry.LocationOf(Key);

        // Act
        var text = new RegistryExport(new WindowsRegistry()).TextOf(location);

        // Assert
        Unwrapped(text!).Should().Be(Unwrapped(ExportOfWindows(location)));
    }

    /// <summary>Long data is broken into lines at another place, which means nothing to whoever reads the file.</summary>
    private static string Unwrapped(string text) => text.Replace("\\\r\n  ", "", StringComparison.Ordinal);

    private static string ExportOfWindows(RegistryLocation location)
    {
        var file = Path.GetTempFileName();
        try
        {
            using var export = Process.Start(new ProcessStartInfo("reg.exe", ["export", location.FullName, file, "/y"]) { CreateNoWindow = true, RedirectStandardOutput = true, UseShellExecute = false })!;
            export.WaitForExit();
            export.ExitCode.Should().Be(0);
            return File.ReadAllText(file);
        }
        finally
        {
            File.Delete(file);
        }
    }
}
