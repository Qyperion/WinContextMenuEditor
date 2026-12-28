using AwesomeAssertions;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Infrastructure.Windows;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public class InstalledAppsTests
{
    [Fact]
    public void Apps_AreThoseOfTheStartMenu()
    {
        // Act
        var apps = new InstalledApps().OfCurrentUser();

        // Assert
        apps.Should().NotBeEmpty().And.OnlyHaveUniqueItems();
        apps.Should().AllSatisfy(app => app.Name.Should().NotBeEmpty());
        apps.Should().AllSatisfy(app => (app.Program.StartsWith(InstalledApp.ById, StringComparison.Ordinal) || File.Exists(app.Program)).Should().BeTrue("{0} has to lead somewhere", app));
        apps.Should().Contain(app => app.Program.EndsWith(@"\regedit.exe", StringComparison.OrdinalIgnoreCase), "Windows has it in the Start menu of every computer");
    }

    /// <summary>Which of them have such a name is not the same on two computers.</summary>
    [Fact]
    public void AppsOfTheStore_AreProgramsWhereWindowsStartsThemByAName()
    {
        // Arrange
        var (apps, files) = (new InstalledApps(), new WindowsFiles());

        // Act
        var (all, found) = (apps.OfCurrentUser(), new StoreApps(apps, new UserPackages(), files).OfCurrentUser());

        // Assert
        found.Select(app => app.Name).Should().Equal(all.Select(app => app.Name));
        found.Where(app => app.IsStoreProgram).Should().AllSatisfy(app =>
        {
            app.IsProgram.Should().BeTrue();
            files.Find(app.Program).Should().NotBeNull();
            new CommandRules(files).Stored(app.Program).Should().Be(app.Program, "it is the same for every user");
            new Signatures().Of(Environment.ExpandEnvironmentVariables(app.Program)).Should().BeNull("there is nothing in the file, so nothing is said of it");
        });
    }
}
