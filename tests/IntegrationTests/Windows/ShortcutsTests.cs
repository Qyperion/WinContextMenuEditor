using AwesomeAssertions;

using Microsoft.Win32;

using System.Text;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public class ShortcutsTests
{
    // In the case Windows gives it back in.
    private const string Notepad = @"C:\Windows\System32\notepad.exe";

    private readonly Shortcuts _shortcuts = new();

    [Fact]
    public void MarkOfWinX_FitsEveryShortcutOfWindows()
    {
        // Arrange
        var defaults = MenuFiles.OfUser.DefaultsOf(MenuFolder.WinX).Where(entry => entry.File.Name != MenuFile.Names).ToList();

        // Act
        var read = defaults.ConvertAll(entry => (entry.File.Path, Shortcut: _shortcuts.Read(entry.Content.Bytes)));

        // Assert
        read.Should().NotBeEmpty();
        read.Should().AllSatisfy(entry => entry.Shortcut!.IsForWinX.Should().BeTrue("Windows shows {0}", entry));
        read.Select(entry => entry.Shortcut!.Target).Should().Contain(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"));
        read.Should().Contain(entry => !entry.Shortcut!.IsFile, "some lead to a page of the settings");
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("\"C:\\Мої файли\" --flag", @"C:\Windows\System32\imageres.dll,-102")]
    public void Shortcut_IsWrittenAndRead(string arguments, string icon)
    {
        // Act
        var bytes = _shortcuts.Write(new ShortcutTarget(Notepad, arguments, icon), old: null, isForWinX: false);
        var marked = _shortcuts.Write(new ShortcutTarget(Notepad, arguments, icon), old: null, isForWinX: true);

        // Assert
        _shortcuts.Read(bytes).Should().Be(new Shortcut(Notepad, IsFile: true, arguments, icon, IsForWinX: false));
        _shortcuts.Read(marked).Should().Be(new Shortcut(Notepad, IsFile: true, arguments, icon, IsForWinX: true));
    }

    [Fact]
    public void ShortcutForAnAdministrator_AsksForTheRights_UntilItIsToldNotTo()
    {
        // Act
        var bytes = _shortcuts.Write(new ShortcutTarget(Notepad, "", "") { AsAdministrator = true }, old: null, isForWinX: true);
        var changed = _shortcuts.Write(new ShortcutTarget(Notepad, "a", "") { AsAdministrator = true }, bytes, isForWinX: true);
        var without = _shortcuts.Write(new ShortcutTarget(Notepad, "", ""), bytes, isForWinX: true);

        // Assert
        _shortcuts.Read(bytes).Should().Be(new Shortcut(Notepad, IsFile: true, "", "", IsForWinX: true) { AsAdministrator = true });
        _shortcuts.Read(changed)!.AsAdministrator.Should().BeTrue();
        _shortcuts.Read(without).Should().Be(new Shortcut(Notepad, IsFile: true, "", "", IsForWinX: true));
    }

    [Theory]
    [InlineData(".exe")]
    [InlineData(".bat")]
    [InlineData(".cmd")]
    [InlineData(".msc")]
    [InlineData(".cpl")]
    [InlineData(".com")]
    [InlineData(".txt")]
    [InlineData(".msi")]
    public void WhatIsOfferedAsAdministrator_IsWhatWindowsHasACommandForIt(string extension)
    {
        // Arrange
        using var type = Registry.LocalMachine.OpenSubKey($@"Software\Classes\{extension}");

        // Act
        using var command = Registry.LocalMachine.OpenSubKey($@"Software\Classes\{type!.GetValue("")}\shell\runas\command");

        // Assert
        ShortcutSettings.CanStartAsAdministrator("tool" + extension).Should().Be(command is not null);
        CommandLine.CanBeElevated("tool" + extension).Should().Be(command is not null, "a command is started the same way");
    }

    [Fact]
    public void ChangedShortcut_IsMarkedAnew()
    {
        // Arrange
        var bytes = _shortcuts.Write(new ShortcutTarget(Notepad, "a", ""), old: null, isForWinX: true);

        // Act
        var unmarked = _shortcuts.Write(new ShortcutTarget(Notepad, "b", ""), bytes, isForWinX: false);
        var marked = _shortcuts.Write(new ShortcutTarget(Notepad, "b", ""), bytes, isForWinX: true);

        // Assert
        _shortcuts.Read(unmarked)!.IsForWinX.Should().BeFalse("the mark is that of other arguments");
        _shortcuts.Read(marked)!.IsForWinX.Should().BeTrue();
    }

    [Theory]
    [InlineData(Notepad, @"C:\Windows\SysWOW64")]
    [InlineData(@"C:\Windows\explorer.exe", @"C:\Windows")]
    public void FolderToStartIn_StaysUntilTheShortcutLeadsElsewhere(string target, string expected)
    {
        // Arrange
        var bytes = Encoding.Latin1.GetString(_shortcuts.Write(new ShortcutTarget(Notepad, "", ""), old: null, isForWinX: false));
        var (start, other) = (StoredFolder(@"C:\Windows\System32"), StoredFolder(@"C:\Windows\SysWOW64"));
        bytes.Should().Contain(start);

        // Act
        var changed = _shortcuts.Write(new ShortcutTarget(target, "a", ""), Encoding.Latin1.GetBytes(bytes.Replace(start, other, StringComparison.Ordinal)), isForWinX: false);

        // Assert
        Encoding.Latin1.GetString(changed).Should().Contain(StoredFolder(expected));

        // A text in a shortcut has its length before it.
        static string StoredFolder(string folder) => Encoding.Latin1.GetString([(byte)folder.Length, 0, .. Encoding.Unicode.GetBytes(folder)]);
    }

    [Fact]
    public async Task ShortcutWithTwoTargets_StartsTheOneThatIsWritten_AsLongAsItIsThere()
    {
        // Arrange
        using var listed = new ArgumentsProgram("listed");
        using var written = new ArgumentsProgram("written");
        var bytes = WithWritten(_shortcuts.Write(new ShortcutTarget(@"%windir%\System32\where.exe", "", ""), old: null, isForWinX: false), listed.ExecutablePath, written.ExecutablePath);

        // Act
        var both = _shortcuts.Read(bytes)!;
        var first = await written.StartsOfAsync(1, () => StartAsync(bytes));
        TemporaryFolder.Delete(Path.GetDirectoryName(written.ExecutablePath)!);
        var one = _shortcuts.Read(bytes)!;
        var second = await listed.StartsOfAsync(1, () => StartAsync(bytes));

        // Assert
        (both.Target, both.OtherTarget).Should().Be((written.ExecutablePath, listed.ExecutablePath));
        first.Should().ContainSingle();
        (one.Target, one.OtherTarget).Should().Be((listed.ExecutablePath, written.ExecutablePath));
        second.Should().ContainSingle();
    }

    [Fact]
    public void ShortcutOfWhichTheWrittenTargetIsOnAServer_IsToldWithoutAskingForIt()
    {
        // Arrange: an address that nobody answers at
        const string server = @"\\192.0.2.40\share\tool.exe";
        var bytes = WithWritten(_shortcuts.Write(new ShortcutTarget(@"%windir%\System32\notepad.exe", "", ""), old: null, isForWinX: false), Notepad, server);
        var watch = System.Diagnostics.Stopwatch.StartNew();

        // Act
        var shortcut = _shortcuts.Read(bytes)!;

        // Assert
        (shortcut.Target, shortcut.OtherTarget).Should().Be((server, Notepad));
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(3));
    }

    [Fact]
    public void ShortcutWithAVariable_HasOneTarget_AndLosesTheVariableWhenItLeadsElsewhere()
    {
        // Act
        var bytes = _shortcuts.Write(new ShortcutTarget(@"%windir%\System32\notepad.exe", "", ""), old: null, isForWinX: true);
        var changed = _shortcuts.Write(new ShortcutTarget(@"C:\Windows\explorer.exe", "", ""), bytes, isForWinX: true);

        // Assert
        _shortcuts.Read(bytes).Should().Be(new Shortcut(Notepad, IsFile: true, "", "", IsForWinX: true));
        _shortcuts.Read(changed).Should().Be(new Shortcut(@"C:\Windows\explorer.exe", IsFile: true, "", "", IsForWinX: true));
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 1, 2, 3 })]
    public void OtherBytes_AreNoShortcut(byte[] bytes)
    {
        // Act & Assert
        _shortcuts.Read(bytes).Should().BeNull();
    }

    /// <summary>Makes a shortcut that leads to one file by its list of folders, and to another by the text that Windows keeps for one with a variable.</summary>
    /// <param name="bytes">One with a variable.</param>
    private byte[] WithWritten(byte[] bytes, string listed, string written)
    {
        // The list is that of a shortcut without a variable; the text is a block of its own at the end.
        const int size = 0x314; // of an EnvironmentVariableDataBlock
        const int hasText = 0x200; // SLDF_HAS_EXP_SZ
        var start = bytes.AsSpan().IndexOf((ReadOnlySpan<byte>)[0x14, 0x03, 0, 0, 0x01, 0, 0, 0xA0]);
        var block = bytes.AsSpan(start, size).ToArray();
        block.AsSpan(8).Clear();
        Encoding.Latin1.GetBytes(written).CopyTo(block, 8);
        Encoding.Unicode.GetBytes(written).CopyTo(block, 8 + 260);
        var plain = _shortcuts.Write(new ShortcutTarget(listed, "", ""), old: null, isForWinX: false);
        BitConverter.TryWriteBytes(plain.AsSpan(20), BitConverter.ToInt32(plain, 20) | hasText);

        // Four empty bytes end the blocks.
        return [.. plain[..^4], .. block, .. plain[^4..]];
    }

    /// <summary>Starts it as Explorer does.</summary>
    private static async Task StartAsync(byte[] shortcut)
    {
        using var folder = new TemporaryFolder();
        var file = folder.PathOf("Tool.lnk");
        await File.WriteAllBytesAsync(file, shortcut);
        OnHiddenDesktop.Run(() =>
        {
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file) { UseShellExecute = true });
            return true;
        });
    }
}
