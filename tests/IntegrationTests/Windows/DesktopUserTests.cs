using AwesomeAssertions;

using System.Security.Principal;

using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public sealed class DesktopUserTests : IDisposable
{
    private readonly ArgumentsProgram _program = new("my tools");

    public void Dispose() => _program.Dispose();

    [Fact]
    public async Task ProgramOfAnAdministrator_GetsNeitherTheRights_NorTheVariables()
    {
        // Arrange
        Assert.SkipUnless(Environment.IsPrivilegedProcess, "Only an administrator can start a program as somebody else.");
        Environment.SetEnvironmentVariable("WINCONTEXTMENUEDITOR_TEST", "1");
        using var user = LesserToken.OfThisUser(LesserToken.MediumIntegrity);

        // Act
        var isStarted = DesktopUser.Start(user, _program.ExecutablePath, "--as-user --rights");

        // Assert
        isStarted.Should().BeTrue();
        (await _program.ReadAsync(_program.ExecutablePath)).Should().Equal("--as-user", "--rights", "False", "");
    }

    [Fact]
    public void UserWithTheSameRights_IsNoWayToBeRidOfThem()
    {
        // Arrange
        using var self = WindowsIdentity.GetCurrent(TokenAccessLevels.Query | TokenAccessLevels.Duplicate);

        // Act & Assert
        DesktopUser.Start(self.AccessToken, _program.ExecutablePath, "").Should().BeFalse();
    }
}
