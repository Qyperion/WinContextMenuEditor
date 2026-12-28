using AwesomeAssertions;

using Microsoft.Win32;

using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows.Watching;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public sealed class MenuWatchTests : IDisposable
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(200);

    private readonly TemporaryRegistry _registry = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"WinContextMenuEditor.Tests.{Guid.NewGuid():N}");
    private readonly MenuWatch _watch;

    public MenuWatchTests()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "SendTo"));
        Directory.CreateDirectory(Path.Combine(_folder, "WinX", "Group1"));
        foreach (var hive in new[] { Hive.CurrentUser, Hive.LocalMachine })
        {
            _registry.Write(new RegistryLocation(hive, @"Software\Classes\*"));
            _registry.Write(new RegistryLocation(hive, @"Software\Classes\Local Settings\Shell"));
            _registry.Write(new RegistryLocation(hive, @"Software\Microsoft\Windows\CurrentVersion"));
        }

        _watch = new MenuWatch(_registry.LocationOf, folder => Path.Combine(_folder, folder.ToString()), hasPackages: false);
    }

    /// <summary>What another program does, by the place it does it in.</summary>
    public static TheoryData<string> Places => ["HKCU new class", "HKCU deep", "HKLM", "HKLM deep", "HKCU blocked", "HKLM blocked", "HKLM store", "send to", "win+x", "hidden file"];

    public void Dispose()
    {
        _watch.Dispose();
        _registry.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [MemberData(nameof(Places))]
    public void Change_IsNoticed_TheSecondTimeToo(string place)
    {
        // Arrange
        File.WriteAllText(Path.Combine(_folder, "SendTo", "old.lnk"), "");
        var first = _watch.Wait(Short);

        // Act
        Change(place, 1);
        var once = _watch.Wait(Long);
        while (_watch.Wait(Short) is WatchSignal.Changed)
        {
            // One change of a file may be told in several parts.
        }

        Change(place, 2);
        var twice = _watch.Wait(Long);

        // Assert
        (first, once, twice).Should().Be((WatchSignal.TimeIsOver, WatchSignal.Changed, WatchSignal.Changed));
    }

    [Theory]
    [MemberData(nameof(Places))]
    public void ChangeWhileNobodyWaits_IsKnownAfterwards_UntilTheMenusAreReadAnew(string place)
    {
        // Arrange
        File.WriteAllText(Path.Combine(_folder, "SendTo", "old.lnk"), "");
        _watch.Begin();
        var before = _watch.HasChanged;

        // Act
        Change(place, 1);
        for (var end = DateTime.UtcNow + Long; !_watch.HasChanged && DateTime.UtcNow < end;)
            Thread.Sleep(10);
        var (once, twice) = (_watch.HasChanged, _watch.HasChanged);

        // One change of a file may be told in several parts.
        Thread.Sleep(Short);
        _watch.Begin();

        // Assert
        (before, once, twice, _watch.HasChanged).Should().Be((false, true, true, false), "who asks may have no time for it, and asks again");
    }

    [Fact]
    public void FolderThatIsMadeAnew_IsWatchedAsTheOldOneWas()
    {
        // Arrange
        _watch.Wait(Short);

        // Act
        Directory.Delete(Path.Combine(_folder, "WinX"), recursive: true);
        Directory.CreateDirectory(Path.Combine(_folder, "WinX", "Group1"));
        while (_watch.Wait(Short) is WatchSignal.Changed)
        {
            // It is told of both.
        }

        Change("win+x", 1);

        // Assert
        _watch.Wait(Long).Should().Be(WatchSignal.Changed);
    }

    [Fact]
    public void WhatExplorerKeepsForItself_IsNotNoticed()
    {
        // Arrange
        _watch.Wait(TimeSpan.Zero);

        // Act
        _registry.Write(new RegistryLocation(Hive.CurrentUser, @"Software\Classes\Local Settings\Shell\Bags"), ("x", 1, RegistryValueKind.DWord));

        // Assert
        _watch.Wait(Short).Should().Be(WatchSignal.TimeIsOver);
    }

    [Fact]
    public void Waiting_EndsWhenSomebodyCalls()
    {
        // Arrange
        using var timer = new Timer(_ => _watch.Wake(), state: null, Short, Timeout.InfiniteTimeSpan);

        // Act and assert
        _watch.Wait(time: null).Should().Be(WatchSignal.Woken);
    }

    /// <summary>Everything the app watches for its user can be watched, and to do so takes no time worth mentioning.</summary>
    [Fact]
    public void MenusOfThisComputer_CanBeWatched()
    {
        // Arrange
        List<TimeSpan> times = [];

        // Act
        var watching = Record.Exception(() =>
        {
            for (var time = 0; time < 5; time++)
            {
                using var watch = MenuWatch.OfUser();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                watch.Wait(TimeSpan.Zero);
                times.Add(clock.Elapsed);
            }
        });

        // Assert
        watching.Should().BeNull();
        times.Min().Should().BeLessThan(TimeSpan.FromSeconds(3), "a computer that is busy with something else is slow only for a while");
    }

    private void Change(string place, int time)
    {
        switch (place)
        {
            case "HKCU new class":
                _registry.Write(new RegistryLocation(Hive.CurrentUser, $@"Software\Classes\.new{time}\shell\Tool"));
                break;
            case "HKCU deep":
                _registry.Write(new RegistryLocation(Hive.CurrentUser, @"Software\Classes\*\shell\Tool\command"), ("", $"{time}", RegistryValueKind.String));
                break;
            case "HKLM":
                _registry.Write(new RegistryLocation(Hive.LocalMachine, $@"Software\Classes\Tool{time}"));
                break;
            case "HKLM deep":
                _registry.Write(new RegistryLocation(Hive.LocalMachine, @"Software\Classes\*\shell\Tool"), ("LegacyDisable", $"{time}", RegistryValueKind.String));
                break;
            case "HKCU blocked" or "HKLM blocked":
                _registry.Write(new RegistryLocation(place.StartsWith("HKCU", StringComparison.Ordinal) ? Hive.CurrentUser : Hive.LocalMachine, RegistryLocation.BlockedClasses), ($"{{{time}}}", "", RegistryValueKind.String));
                break;
            case "HKLM store":
                _registry.Write(new RegistryLocation(Hive.LocalMachine, $@"{RegistryLocation.CommandStore}\Windows.Tool{time}"));
                break;
            case "send to":
                File.WriteAllText(Path.Combine(_folder, "SendTo", $"{time}.lnk"), "");
                break;
            case "win+x":
                File.WriteAllText(Path.Combine(_folder, "WinX", "Group1", $"{time}.lnk"), "");
                break;
            case "hidden file":
                File.SetAttributes(Path.Combine(_folder, "SendTo", "old.lnk"), time == 1 ? FileAttributes.Hidden : FileAttributes.Normal);
                break;
        }
    }
}
