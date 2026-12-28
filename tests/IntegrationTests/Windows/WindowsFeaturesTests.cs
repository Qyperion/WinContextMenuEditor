using AwesomeAssertions;

using System.Runtime.InteropServices;

using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public partial class WindowsFeaturesTests
{
    private const int Now = 1;
    private const int Unknown = 12345;

    private readonly WindowsFeatures _features = new();

    /// <summary>Another call of Windows lists all of its features as they are brought by it, on and off. Only a few of them are set otherwise since.</summary>
    [Fact]
    public void State_IsTheOneOfWindows()
    {
        // Arrange
        var count = 0;
        _ = RtlQueryAllFeatureConfigurations(Now, 0, null, ref count);
        var all = new uint[count * 3];
        _ = RtlQueryAllFeatureConfigurations(Now, 0, all, ref count);
        var states = all.Chunk(3).Take(count).ToLookup(feature => (feature[1] & 0x30) == 0x20, feature => (int)feature[0]);

        // Act
        var share = new[] { true, false }.Select(isOn => states[isOn].Average(feature => _features.IsOn(feature) == isOn ? 1.0 : 0));

        // Assert
        share.Should().AllSatisfy(same => same.Should().BeGreaterThan(0.75));
        _features.IsOn(Unknown).Should().BeFalse();
    }

    [Theory]
    [InlineData(244, "US")]
    [InlineData(241, "UA")]
    [InlineData(94, "DE")]
    [InlineData(223, "CH")]
    [InlineData(999999, null)]
    [InlineData(-1, null)]
    public void Region_HasItsLetters(int number, string? letters) => _features.LettersOfRegion(number).Should().Be(letters);

    /// <summary>Whether they are there depends on the computer. What is told of them holds on each.</summary>
    [Fact]
    public void ActionsOfThisComputer_AreToldOf_OnlyWhereTheirProgramIs_AndByTheirName()
    {
        // Act
        var item = Menus.ReaderOf(new WindowsRegistry(), new UserPackages()).Read().Items.OfType<ActionsMenu>().FirstOrDefault();

        // Assert
        Assert.SkipUnless(item is not null, "This Windows has none.");
        File.Exists(Environment.ExpandEnvironmentVariables(@"%SystemRoot%\SystemApps\MicrosoftWindows.Client.CBS_cw5n1h2txyewy\AppActions.exe")).Should().BeTrue();
        item.Name.Should().NotContainAny("&", "(", "@");
        item.Lock.Should().BeOneOf(ItemLock.KeptByWindows, ItemLock.UntilItsAppsAreOff);
    }

    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RtlQueryAllFeatureConfigurations(int store, nint stamp, [Out] uint[]? configurations, ref int count);
}
