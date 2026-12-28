using AwesomeAssertions;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Export;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Export;

public class RegistryExportTests
{
    private const string Header = "Windows Registry Editor Version 5.00\r\n\r\n";

    private static readonly RegistryLocation Key = new(Hive.CurrentUser, @"Software\Classes\*\shell\Tool");

    private readonly FakeRegistry _registry = new();

    [Fact]
    public void Key_IsWrittenWithItsSubKeys()
    {
        // Arrange
        _registry.Add(Key.ToString(), ("", "Open \"it\""), (@"A\B", @"C:\Tools"), ("CommandFlags", 0x20))
            .Add(Key.Child("command").ToString(), ("", "tool.exe"))
            .Add(Key.Child("empty").ToString());

        // Act
        var text = new RegistryExport(_registry).TextOf(Key);

        // Assert
        text.Should().Be(Header
            + "[HKEY_CURRENT_USER\\Software\\Classes\\*\\shell\\Tool]\r\n@=\"Open \\\"it\\\"\"\r\n\"A\\\\B\"=\"C:\\\\Tools\"\r\n\"CommandFlags\"=dword:00000020\r\n\r\n"
            + "[HKEY_CURRENT_USER\\Software\\Classes\\*\\shell\\Tool\\command]\r\n@=\"tool.exe\"\r\n\r\n"
            + "[HKEY_CURRENT_USER\\Software\\Classes\\*\\shell\\Tool\\empty]\r\n\r\n");
    }

    [Theory]
    [InlineData(RegistryValueType.None, new byte[0], "hex(0):")]
    [InlineData(RegistryValueType.ExpandableText, new byte[] { 0x25, 0, 0, 0 }, "hex(2):25,00,00,00")]
    [InlineData(RegistryValueType.Binary, new byte[] { 1, 0xAB }, "hex:01,ab")]
    [InlineData(RegistryValueType.Number, new byte[] { 1 }, "hex(4):01")]
    [InlineData(RegistryValueType.LargeNumber, new byte[] { 1, 0, 0, 0, 0, 0, 0, 0 }, "hex(b):01,00,00,00,00,00,00,00")]
    [InlineData((RegistryValueType)0x7fff0001, new byte[] { 1 }, "hex(7fff0001):01")]
    // A text without its end mark, and one of two lines: quotation marks would change both.
    [InlineData(RegistryValueType.Text, new byte[] { 0x41, 0 }, "hex(1):41,00")]
    [InlineData(RegistryValueType.Text, new byte[] { 0x41, 0, 0x0A, 0, 0, 0 }, "hex(1):41,00,0a,00,00,00")]
    public void Value_KeepsItsTypeAndBytes(RegistryValueType type, byte[] bytes, string expected)
    {
        // Arrange
        _registry.Add(Key.ToString(), ("Value", new RegistryValue(type, bytes)));

        // Act
        var text = new RegistryExport(_registry).TextOf(Key);

        // Assert
        text.Should().Contain($"\r\n\"Value\"={expected}\r\n");
    }

    [Fact]
    public void ItemOfSeveralKeys_IsWrittenWhole_OrNotAtAll()
    {
        // Arrange
        var system = new FakeSystem();
        CommandActions.Prepare("command in both menus", system.Registry);
        var item = system.ReadCatalog().OwnCommands.Single(own => own.Name == "Tool");

        // Act
        var text = new RegistryExport(system.Registry).TextOf(item.AllKeys);

        // Assert
        text!.Split("\r\n").Where(line => line.StartsWith('[') && line.EndsWith(".Tool.0123abcd]", StringComparison.Ordinal)).Should().Equal(
            @"[HKEY_CURRENT_USER\Software\Classes\*\shell\WinContextMenuEditor.Tool.0123abcd]",
            @"[HKEY_CURRENT_USER\Software\Classes\Directory\shell\WinContextMenuEditor.Tool.0123abcd]",
            @"[HKEY_CURRENT_USER\Software\WinContextMenuEditor\ModernMenu\shell\WinContextMenuEditor.Tool.0123abcd]");
        text.Split("Windows Registry Editor").Should().HaveCount(2, "the file has one heading");
        new RegistryExport(system.Registry).TextOf([.. item.AllKeys, Key]).Should().BeNull("a part of it is gone");
    }

    [Fact]
    public void LongData_GoesOnInTheNextLine()
    {
        // Arrange
        _registry.Add(Key.ToString(), ("Value", new RegistryValue(RegistryValueType.Binary, new byte[26])));

        // Act
        var text = new RegistryExport(_registry).TextOf(Key);

        // Assert
        text.Should().Contain("00,\\\r\n  00\r\n");
    }

    [Fact]
    public void KeyThatIsGone_HasNoText() => new RegistryExport(_registry).TextOf(Key).Should().BeNull();

    [Fact]
    public void KeyWithAPartThatMayNotBeRead_IsNotExported()
    {
        // Arrange
        _registry.Add(Key.ToString()).Deny(Key.Child("command").ToString());

        // Act
        var export = () => new RegistryExport(_registry).TextOf(Key);

        // Assert
        export.Should().Throw<UnauthorizedAccessException>();
    }
}
