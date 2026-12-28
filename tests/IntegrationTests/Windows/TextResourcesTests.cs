using AwesomeAssertions;

using WinContextMenuEditor.Infrastructure.Windows;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public class TextResourcesTests
{
    private readonly TextResources _texts = new();

    [Theory]
    [InlineData("@shell32.dll,-8506")]
    [InlineData(@"@%SystemRoot%\System32\shell32.dll,-8506")]
    [InlineData("@windows.storage.dll,-8496")]
    [InlineData("@windows.storage.dll,-8497")]
    [InlineData("@windows.storage.dll,-8498")]
    [InlineData("@windows.storage.dll,-8499")]
    [InlineData("@windows.storage.dll,-8502")]
    [InlineData("@windows.storage.dll,-8503")]
    [InlineData("@windows.storage.dll,-8505")]
    [InlineData("@windows.storage.dll,-8516")]
    [InlineData("@ntshrui.dll,-5168")]
    [InlineData("@ntshrui.dll,-5185")]
    [InlineData("@ntshrui.dll,-5200")]
    [InlineData("@shell32.dll,-30312")]
    [InlineData("@shell32.dll,-30328")]
    [InlineData("@shell32.dll,-37612")]
    [InlineData("@appwiz.cpl,-2200")]
    [InlineData("@shell32.dll,-5376")]
    [InlineData("@shell32.dll,-33555")]
    public void TextOfWindows_IsLoaded(string reference)
    {
        // Act
        var text = _texts.Load(reference);

        // Assert
        text.Should().NotBeNullOrWhiteSpace().And.NotStartWith("@");
    }

    [Theory]
    [InlineData("@no such library.dll,-1")]
    [InlineData("@shell32.dll,-65000")]
    [InlineData("@{NoSuchPackage_1.0.0.0_x64__abc?ms-resource://NoSuchPackage/Resources/Name}")]
    public void TextThatIsNotThere_IsNull(string reference)
    {
        // Act
        var text = _texts.Load(reference);

        // Assert
        text.Should().BeNull();
    }
}
