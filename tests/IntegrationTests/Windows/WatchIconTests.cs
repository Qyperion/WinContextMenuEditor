using AwesomeAssertions;

using Microsoft.Win32;

using System.Xml.Linq;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows.Watching;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>What the icon in the notification area leaves with the user, in a key of the test, and how it starts and ends.</summary>
public sealed class WatchIconTests : IDisposable
{
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string Name = "WinContextMenuEditor";

    private readonly TemporaryRegistry _registry = new();
    private readonly ArgumentsProgram _program = new("З пробілом");
    private readonly string _root;

    public WatchIconTests()
    {
        var path = _registry.LocationOf(new RegistryLocation(Hive.CurrentUser, "x")).Path;
        _root = path[..^1];
        _registry.Write(new RegistryLocation(Hive.CurrentUser, Run), ("Other", "other.exe", RegistryValueKind.String));
    }

    private WatchIcon Icon => IconOf(_program.ExecutablePath);

    public void Dispose()
    {
        _registry.Dispose();
        _program.Dispose();
    }

    [Fact]
    public async Task Icon_StartsNowAndWithEverySignIn_AndLeavesNothingBehind()
    {
        // Arrange
        var before = _registry.Snapshot;

        // Act
        var off = Icon.Read();
        var starts = await _program.StartsOfAsync(1, () => Task.Run(Icon.TurnOn, TestContext.Current.CancellationToken));
        var (on, command, toasts) = (Icon.Read(), Value(Run), Value(@"Software\Classes\AppUserModelId\WinContextMenuEditor", "DisplayName"));

        // Assert
        starts.Should().ContainSingle().Which.Arguments.Should().Equal(WatchIcon.Argument);
        (off, on, toasts).Should().Be((WatchIconState.Off, WatchIconState.On, "Editor"));
        command.Should().Be($"\"{_program.ExecutablePath}\" --icon");

        Icon.TurnOff();
        Icon.Read().Should().Be(WatchIconState.Off);
        Value(Run).Should().BeNull();
        _registry.Read(new RegistryLocation(Hive.CurrentUser, @"Software\Classes\AppUserModelId\WinContextMenuEditor")).Should().BeNull();
        _registry.Read(new RegistryLocation(Hive.CurrentUser, Run))!.Values.Keys.Should().Equal("Other");
        before.Should().Contain("Other");
    }

    [Fact]
    public async Task IconThatTheUserKeepsWindowsFromStarting_IsToldApart()
    {
        // Arrange
        await _program.StartsOfAsync(1, () => Task.Run(Icon.TurnOn, TestContext.Current.CancellationToken));

        // Act and assert
        _registry.Write(new RegistryLocation(Hive.CurrentUser, Approved), (Name, new byte[] { 3, 0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8 }, RegistryValueKind.Binary));
        Icon.Read().Should().Be(WatchIconState.NotStarted);
        _registry.Write(new RegistryLocation(Hive.CurrentUser, Approved), (Name, new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary));
        Icon.Read().Should().Be(WatchIconState.On);
        Icon.TurnOff();
        Value(Approved).Should().BeNull("it would count for the next time as well");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CopyOfTheApp_TakesTheIconOver_OnlyFromOneThatIsGone(bool isGone)
    {
        // Arrange
        var old = isGone ? @"C:\Moved\away\WinContextMenuEditor.exe" : Environment.ProcessPath!;
        _registry.Write(new RegistryLocation(Hive.CurrentUser, Run), (Name, $"\"{old}\" --icon", RegistryValueKind.String));

        // Act
        if (isGone)
            await _program.StartsOfAsync(1, () => Task.Run(Icon.Repair, TestContext.Current.CancellationToken));
        else
            Icon.Repair();

        // Assert
        Value(Run).Should().Be($"\"{(isGone ? _program.ExecutablePath : old)}\" --icon");
    }

    [Fact]
    public void IconThatIsOff_IsNotRepaired()
    {
        // Act
        Icon.Repair();

        // Assert
        Icon.Read().Should().Be(WatchIconState.Off);
    }

    [Fact]
    public void Removal_TakesWhatWindowsKeepsOfTheIcon_AndNothingOfOthers()
    {
        // Arrange
        const string icons = @"Control Panel\NotifyIconSettings";
        _registry.Write(new RegistryLocation(Hive.CurrentUser, $@"{icons}\1"), ("ExecutablePath", _program.ExecutablePath, RegistryValueKind.String));
        _registry.Write(new RegistryLocation(Hive.CurrentUser, $@"{icons}\2"), ("ExecutablePath", @"{F38BF404-1D43-42F2-9305-67DE0B28FC23}\explorer.exe", RegistryValueKind.String));
        _registry.Write(new RegistryLocation(Hive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings\WinContextMenuEditor"));
        _registry.Write(new RegistryLocation(Hive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings\Other"));

        // Act
        Icon.Remove();

        // Assert
        _registry.Read(new RegistryLocation(Hive.CurrentUser, icons))!.SubKeys.Should().Equal("2");
        _registry.Read(new RegistryLocation(Hive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings"))!.SubKeys.Should().Equal("Other");
    }

    [Fact]
    public void EntriesOfEveryUserWhoIsSignedIn_AreRemoved_ButNotThoseOfAnotherCopy()
    {
        // Arrange
        _registry.Write(new RegistryLocation(Hive.CurrentUser, Run), (Name, $"\"{_program.ExecutablePath}\" --icon", RegistryValueKind.String));

        // Act and assert
        IconOf(@"C:\other\WinContextMenuEditor.exe").RemoveForAll();
        Value(Run).Should().NotBeNull();
        Icon.RemoveForAll();
        Value(Run).Should().BeNull();
    }

    [Fact]
    public void Notification_TakesAnyText()
    {
        // Act
        var content = XElement.Parse(Toasts.ContentOf("<7-Zip> & \"others\"", "Add to 'a & b'", [new ToastButton("Turn off", "off"), new ToastButton("Show", "")]));

        // Assert
        content.Descendants("text").Select(text => text.Value).Should().Equal("<7-Zip> & \"others\"", "Add to 'a & b'");
        content.Descendants("action").Select(action => ((string?)action.Attribute("content"), (string?)action.Attribute("arguments"))).Should().Equal(("Turn off", "off"), ("Show", ""));
    }

    [Fact]
    public void Notification_LeavesOutWhatNoTextCanHold()
    {
        // Act
        var content = XElement.Parse(Toasts.ContentOf("7\b-Zip \uD800", "папка 📁", []));

        // Assert
        content.Descendants("text").Select(text => text.Value).Should().Equal("7\uFFFD-Zip \uFFFD", "папка 📁");
    }

    [Fact]
    public void Notification_OfAnAppWindowsDoesNotKnow_IsNotShown()
    {
        // Act and assert
        new Toasts(_root, @"C:\logo.png").Show("title", "text", [], _ => { }).Should().BeFalse("the icon says it then");
    }

    [Fact]
    public void Process_IsKnownByItsCommandLine()
    {
        // Arrange
        using var self = System.Diagnostics.Process.GetCurrentProcess();

        // Act and assert
        CommandLines.Of(self).Should().Contain(Environment.ProcessPath).And.EndWith(Environment.GetCommandLineArgs()[^1].Split(' ')[^1]);
        ((Action)Icon.EndOfOthers).Should().NotThrow();
    }

    [Theory]
    [InlineData("\"C:\\App\\WinContextMenuEditor.exe\" --icon", true)]
    [InlineData("\"c:\\app\\wincontextmenueditor.EXE\" --icon", true)]
    [InlineData("\"C:\\App\\WinContextMenuEditor.exe\"", false)]
    [InlineData("\"C:\\App\\WinContextMenuEditor.exe\" --news", false)]
    [InlineData("\"D:\\Other\\WinContextMenuEditor.exe\" --icon", false)]
    [InlineData(null, false)]
    public void IconOfAnotherUser_IsEndedOnlyWhenItHoldsTheFilesOfThisCopy(string? commandLine, bool isEnded) =>
        IconOf(@"C:\App\WinContextMenuEditor.exe").IsOfThisCopy(commandLine).Should().Be(isEnded);

    [Fact]
    public void Icon_WithoutATaskbar_WaitsForOne_AndEndsWhenItIsAskedTo()
    {
        // Act
        var seen = OnHiddenDesktop.Run(() =>
        {
            const string name = "WinContextMenuEditor.Tests.Icon";
            using var icon = new NotifyIcon(name, "Editor", () => []);
            var (isShown, canSay) = (icon.IsShown, icon.Say("title", "text", () => { }));
            List<string> done = [];
            icon.Post(() => done.Add("posted"));

            // The taskbar is there anew, but it is on another desktop; then an installer wants to replace the app.
            var window = MessageWindow.Find(name, hearsAll: true).Single();
            MessageWindow.Post(window, OnHiddenDesktop.MessageNamed("TaskbarCreated"));
            MessageWindow.Post(window, 0x0011, second: 1); // WM_QUERYENDSESSION, ENDSESSION_CLOSEAPP
            icon.Post(() => done.Add("still there"));
            MessageWindow.Post(window, 0x0016, first: 1, second: 1); // WM_ENDSESSION
            icon.Run();
            return (isShown, canSay, string.Join(", ", done), MessageWindow.ProcessOf(window));
        });

        // Assert
        seen.Should().Be((false, false, "posted, still there", Environment.ProcessId));
    }



    private WatchIcon IconOf(string program) => new(_root, program, "WinContextMenuEditor.Tests.NoIcon", new Toasts(_root, @"C:\logo.png"), "Editor");

    private string? Value(string key, string name = Name) => _registry.Read(new RegistryLocation(Hive.CurrentUser, key))?.Values.GetValueOrDefault(name) is { } value ? value.Text ?? value.Type.ToString() : null;
}
