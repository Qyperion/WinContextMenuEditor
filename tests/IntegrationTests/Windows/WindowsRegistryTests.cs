using AwesomeAssertions;

using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public sealed partial class WindowsRegistryTests : IDisposable
{
    private const int WriteTimeInformation = 0; // KeyWriteTimeInformation

    private static readonly RegistryLocation Key = new(Hive.LocalMachine, @"Software\Classes\*\shell\Tool");

    private readonly TemporaryRegistry _registry = new();

    public void Dispose() => _registry.Dispose();

    [Fact]
    public void Values_AreReadAsStored()
    {
        // Arrange
        _registry.Write(
            Key,
            ("", "Open", RegistryValueKind.String),
            ("Icon", @"%SystemRoot%\tool.exe", RegistryValueKind.ExpandString),
            ("CommandFlags", 8, RegistryValueKind.DWord),
            ("Big", 5L, RegistryValueKind.QWord),
            ("LegacyDisable", Array.Empty<byte>(), RegistryValueKind.None));

        // Act
        var content = _registry.Read(Key);

        // Assert
        content!.Values.Should().BeEquivalentTo(new Dictionary<string, RegistryValue>(StringComparer.Ordinal)
        {
            [""] = RegistryValue.OfText("Open"),
            ["Icon"] = RegistryValue.OfText(@"%SystemRoot%\tool.exe", RegistryValueType.ExpandableText),
            ["CommandFlags"] = RegistryValue.OfNumber(8),
            ["Big"] = new(RegistryValueType.LargeNumber, [5, 0, 0, 0, 0, 0, 0, 0]),
            ["LegacyDisable"] = new(RegistryValueType.None, []),
        });
        content.Values["Big"].Number.Should().Be(5);
        content.Values.ContainsKey("commandflags").Should().BeTrue("Windows does not tell names apart by case");
    }

    [Fact]
    public void LongValue_IsReadWhole()
    {
        // Arrange
        var text = new string('x', 5000);
        _registry.Write(Key, ("", "short", RegistryValueKind.String), ("Long", text, RegistryValueKind.String), ("Last", 1, RegistryValueKind.DWord));

        // Act
        var content = _registry.Read(Key);

        // Assert
        content!.Values.Should().HaveCount(3);
        content.Values["Long"].Text.Should().Be(text);
    }

    [Fact]
    public void SubKeys_AreListed()
    {
        // Arrange
        _registry.Write(Key.Child("command"));
        _registry.Write(Key.Child("DropTarget"));

        // Act
        var content = _registry.Read(Key);

        // Assert
        content!.SubKeys.Should().BeEquivalentTo("command", "DropTarget");
    }

    [Fact]
    public void TimeOfAKey_ChangesWithWhatIsRightInIt_AndNotWithWhatIsDeeper()
    {
        // Arrange
        var (command, deeper) = (Key.Child("command"), Key.Child("command").Child("deeper"));
        _registry.Write(Key, ("Mark", "", RegistryValueKind.String));
        _registry.Write(command, ("", "tool.exe", RegistryValueKind.String));
        _registry.Write(deeper);

        // Act and assert
        Changed(() => _registry.DeleteValue(Key, "Mark")).Should().Be((true, false, false));
        Changed(() => _registry.Write(command, ("", "other.exe", RegistryValueKind.String))).Should().Be((false, true, false));
        Changed(() => _registry.Write(command, ("", "other.exe", RegistryValueKind.String))).Should().Be((false, false, false), "Windows does not write what is there already");
        Changed(() => _registry.DeleteKey(deeper)).Should().Match<(bool Key, bool Command, bool Deeper)>(changed => !changed.Key && changed.Deeper, "a server gives the key above it a new time, and Windows 11 does not");
        Changed(() => _registry.Write(deeper)).Should().Be((false, true, true));
        _registry.WrittenAt(Key).Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
        _registry.WrittenAt(Key.Child("none")).Should().BeNull();

        (bool Key, bool Command, bool Deeper) Changed(Action change)
        {
            var before = Times();
            Thread.Sleep(50); // the clock of the registry goes in steps
            change();
            var after = Times();
            return (before[0] != after[0], before[1] != after[1], before[2] != after[2]);
        }

        DateTimeOffset?[] Times() => [_registry.WrittenAt(Key), _registry.WrittenAt(command), _registry.WrittenAt(deeper)];
    }

    [Theory]
    [InlineData(long.MaxValue)]
    [InlineData(-1)]
    public void TimeOfAKey_ThatIsInNoCalendar_IsNotKnown(long time)
    {
        // Arrange
        _registry.Write(Key);
        using var key = Registry.CurrentUser.OpenSubKey(_registry.LocationOf(Key).Path, writable: true)!; // written just now

        // Act
        var status = NtSetInformationKey(key.Handle, WriteTimeInformation, time, sizeof(long));

        // Assert
        status.Should().Be(0);
        _registry.WrittenAt(Key).Should().BeNull("any program may give a key such a time, and a look at the menus must not end over it");
    }

    [Fact]
    public void MissingKey_IsNull()
    {
        // Act
        var content = _registry.Read(Key);

        // Assert
        content.Should().BeNull();
    }

    [Theory]
    [InlineData(256)]
    [InlineData(40000)]
    public void KeyNamedByATextThatIsNoName_IsNull(int length)
    {
        // Act
        var content = _registry.Read(Key.Child(new string('x', length)));

        // Assert
        content.Should().BeNull();
    }

    [Theory]
    [InlineData("\0hidden")]
    [InlineData("command\0hidden")]
    public void KeyWithANullCharacterInItsName_IsNotTakenForAnother(string name)
    {
        // Arrange
        _registry.Write(Key.Child("command"));

        // Act
        var read = () => _registry.Read(Key.Child(name));

        // Assert
        read.Should().Throw<UnauthorizedAccessException>("the key is there, but nobody can open it by its name");
    }

    [Fact]
    public void KeyThatMayNotBeRead_IsToldApartFromAMissingOne()
    {
        // Arrange
        _registry.DenyReading(Key);

        // Act
        var read = () => _registry.Read(Key);

        // Assert
        read.Should().Throw<UnauthorizedAccessException>();
    }

    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int NtSetInformationKey(SafeRegistryHandle key, int informationClass, in long writtenAt, int length);
}
