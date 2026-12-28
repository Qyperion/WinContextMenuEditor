using AwesomeAssertions;

using Microsoft.Win32;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Application.Settings;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public sealed class NewsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"WinContextMenuEditor.Tests.{Guid.NewGuid():N}");

    private SeenMenusFile Seen => new(Path.Combine(_folder, "menus.json"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    /// <summary>Nothing is added to the menus of this computer: they are only read.</summary>
    [Fact]
    public void MenusOfThisComputer_HaveNothingNew_WhenNobodyTouchesThem()
    {
        // Arrange
        var registry = new WindowsRegistry();
        var news = new MenuNews(Menus.ReaderOf(registry, new UserPackages(), new FileTypes(), MenuFiles.OfUser), registry, MenuFiles.OfUser, new ChangeLogFolder(Path.Combine(_folder, "history")), Seen, TimeProvider.System);

        // Act
        var first = news.Look(waitsForPrograms: false);
        var second = news.Look(waitsForPrograms: false);

        // Assert
        first.News.Should().BeEmpty();
        second.News.Should().BeEmpty();
        Seen.Read()!.Items.Should().HaveCount(MenuNews.ById(second.Catalog).Count).And.NotContain(item => item.GoneSince != null);
        MenuNews.ById(second.Catalog).Keys.Should().Contain(id => id.StartsWith(@"SendTo\", StringComparison.Ordinal)).And.Contain(id => id.StartsWith(@"WinX\", StringComparison.Ordinal));
    }

    [Fact]
    public void ItemInARealKey_IsNoticed_AndIsNoNewsWhenItIsGone()
    {
        // Arrange
        using var registry = new TemporaryRegistry();
        var key = new RegistryLocation(Hive.CurrentUser, @"Software\Classes\SystemFileAssociations\.wcmetest\shell\Tool");
        // The only command of a type would be what a double-click does.
        registry.Write(new RegistryLocation(Hive.LocalMachine, @"Software\Classes\.wcmetest\shell\open\command"), ("", @"C:\tool.exe", RegistryValueKind.String));
        var news = new MenuNews(Menus.ReaderOf(registry), registry, Menus.NoFiles, new ChangeLogFolder(Path.Combine(_folder, "history")), Seen, TimeProvider.System);
        news.Look(waitsForPrograms: false);

        // Act
        registry.Write(key, ("", "Tool", RegistryValueKind.String));
        registry.Write(key.Child("command"), ("", @"%SystemRoot%\notepad.exe ""%1""", RegistryValueKind.ExpandString));
        var added = news.Look(waitsForPrograms: true);
        registry.DeleteKey(key.Child("command"));
        registry.DeleteKey(key);
        var gone = news.Look(waitsForPrograms: false);

        // Assert
        added.Untold.Select(entry => (entry.Kind, entry.Name, entry.App)).Should().Equal((NewsKind.Added, "Tool", OwnerApp.Windows));
        gone.Untold.Should().BeEmpty();
        news.Read().Should().BeEmpty();
    }

    /// <summary>What an editor of the menus does and what an installer does look the same in the end. The registry tells them apart.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CommandInARealKey_ThatIsOnAgain_TellsWhetherItsProgramHasRegisteredIt(bool isRegisteredAnew)
    {
        // Arrange
        using var registry = new TemporaryRegistry();
        var key = new RegistryLocation(Hive.CurrentUser, @"Software\Classes\*\shell\Tool");
        Register();
        var log = new ChangeLogFolder(Path.Combine(_folder, "history"));
        var reader = Menus.ReaderOf(registry);
        var news = new MenuNews(reader, registry, Menus.NoFiles, log, Seen, TimeProvider.System);
        news.Look(waitsForPrograms: false);
        var writer = new ChangeWriter(registry);
        var catalog = reader.Read();
        new ChangeRunner(registry, Menus.NoFiles, writer, writer, log, TimeProvider.System).Make(Menus.PlannerOf(registry, catalog).TurnOff([catalog.Items.Single(item => item.Name == "Tool")], "Tool"));
        var off = news.Look(waitsForPrograms: false);
        Thread.Sleep(50); // the clock of the registry goes in steps

        // Act
        if (isRegisteredAnew)
        {
            registry.DeleteKey(key.Child("command"));
            registry.DeleteKey(key);
            Register();
        }
        else
        {
            registry.DeleteValue(key, "ProgrammaticAccessOnly");
        }

        var on = news.Look(waitsForPrograms: true);

        // Assert
        off.Untold.Should().BeEmpty();
        var entry = on.Untold.Should().ContainSingle().Subject;
        (entry.Kind, entry.WasOffByUser, entry.IsRegisteredAnew).Should().Be((NewsKind.TurnedOn, true, isRegisteredAnew));
        news.Decide(on, new UserSettings { TurnsOffAgain = true }).Again.Count.Should().Be(isRegisteredAnew ? 1 : 0);

        void Register()
        {
            registry.Write(key, ("", "Tool", RegistryValueKind.String));
            registry.Write(key.Child("command"), ("", @"%SystemRoot%\notepad.exe ""%1""", RegistryValueKind.ExpandString));
        }
    }
}
