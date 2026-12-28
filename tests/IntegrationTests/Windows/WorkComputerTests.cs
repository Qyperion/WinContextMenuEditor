using AwesomeAssertions;

using System.Diagnostics;

using WinContextMenuEditor.Infrastructure.Windows;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public class WorkComputerTests
{
    [Fact]
    public async Task ThisComputer_IsOfACompany_WhenWindowsSaysThatItIsJoined()
    {
        // Arrange
        using var program = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "dsregcmd.exe"), "/status") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true })!;
        var lines = (await program.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken)).Split('\n').Select(line => string.Concat(line.Where(letter => !char.IsWhiteSpace(letter)))).ToList();

        // Act
        var isOfWork = WorkComputer.IsThis;

        // Assert
        lines.Should().Contain(line => line.StartsWith("DomainJoined:", StringComparison.Ordinal));
        isOfWork.Should().Be(lines.Contains("DomainJoined:YES") || lines.Contains("AzureAdJoined:YES"));
    }
}
