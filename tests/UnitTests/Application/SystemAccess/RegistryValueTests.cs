using AwesomeAssertions;

using WinContextMenuEditor.Application.SystemAccess;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.SystemAccess;

public class RegistryValueTests
{
    [Theory]
    [InlineData(RegistryValueType.Text, new byte[] { 0x41, 0, 0, 0 }, "A")]
    [InlineData(RegistryValueType.ExpandableText, new byte[] { 0x41, 0, 0, 0, 0x42, 0 }, "A")]
    [InlineData(RegistryValueType.Text, new byte[] { 0x41, 0, 0x42 }, "A")]
    [InlineData(RegistryValueType.Text, new byte[0], "")]
    [InlineData(RegistryValueType.Binary, new byte[] { 0x41, 0, 0, 0 }, null)]
    public void Text_EndsAtItsMark(RegistryValueType type, byte[] bytes, string? expected) => new RegistryValue(type, bytes).Text.Should().Be(expected);

    [Theory]
    [InlineData(RegistryValueType.Number, new byte[] { 8, 0, 0, 0 }, 8)]
    [InlineData(RegistryValueType.LargeNumber, new byte[] { 8, 0, 0, 0, 0, 0, 0, 0 }, 8)]
    [InlineData(RegistryValueType.LargeNumber, new byte[] { 0, 0, 0, 0, 1, 0, 0, 0 }, null)]
    [InlineData(RegistryValueType.Number, new byte[] { 8 }, null)]
    [InlineData(RegistryValueType.Text, new byte[] { 0x38, 0, 0, 0 }, null)]
    public void Number_IsReadFromBothSizes(RegistryValueType type, byte[] bytes, int? expected) => new RegistryValue(type, bytes).Number.Should().Be(expected);
}
