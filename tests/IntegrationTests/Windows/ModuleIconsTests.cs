using AwesomeAssertions;

using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public class ModuleIconsTests
{
    private static readonly string Shell32 = Path.Combine(Environment.SystemDirectory, "shell32.dll");

    private readonly ModuleIcons _icons = new();

    [Theory]
    [InlineData(3, 16)]
    [InlineData(-4, 32)]
    public void Icon_IsLoaded_ByPositionAndById(int index, int size)
    {
        // Act
        var pixels = _icons.Load(new ModuleIcon(Shell32, index), size);

        // Assert
        pixels.Should().NotBeNull();
        (pixels.Width, pixels.Height, pixels.Bgra.Length).Should().Be((size, size, size * size * 4));

        var opacities = pixels.Bgra.Where((_, i) => i % 4 == 3).ToList();
        opacities.Should().Contain(opacity => opacity > 0).And.Contain(opacity => opacity < byte.MaxValue, "a folder does not fill the square");
        pixels.Bgra.Select((value, i) => value <= pixels.Bgra[(i / 4 * 4) + 3]).Should().NotContain(false, "colors are multiplied by the opacity");
    }

    [Fact]
    public void MissingIcon_IsNull()
    {
        // Act
        var icons = new[] { new ModuleIcon(Shell32, -64999), new ModuleIcon(@"C:\no such file.dll", 0) }.Select(icon => _icons.Load(icon, 16));

        // Assert
        icons.Should().AllSatisfy(icon => icon.Should().BeNull());
    }
}
