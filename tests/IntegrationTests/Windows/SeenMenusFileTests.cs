using AwesomeAssertions;

using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Infrastructure.Windows;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public sealed class SeenMenusFileTests : IDisposable
{
    private static readonly DateTimeOffset Time = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);

    private static readonly string Version = RuntimeInformation.OSArchitecture is Architecture.Arm64 ? "1003" : "3";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"WinContextMenuEditor.Tests.{Guid.NewGuid():N}");

    private string FilePath => Path.Combine(_folder, "app", "menus.json");

    private SeenMenusFile Seen => new(FilePath);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void WhatIsKept_IsReadAsItWas()
    {
        // Arrange
        var menus = new SeenMenus(
            Time,
            [new SeenItem(@"Classic\*\shell\7-Zip", "7-Zip", "7-Zip", IsOff: true), new SeenItem(@"SendTo\Пошта.lnk", "Пошта", App: null, IsOff: false, Time)],
            [new NewsEntry(@"New\.7z", NewsKind.TurnedOn, "7-Zip", "7-Zip", Time, Time.AddDays(1), IsTold: true), new NewsEntry("x", NewsKind.Added, "", App: null, Time, Time)]);

        // Act
        Seen.Change(_ => menus);
        var read = Seen.Read()!;

        // Assert
        read.Time.Should().Be(Time);
        read.Items.Should().Equal(menus.Items);
        read.News.Should().Equal(menus.News);
        Directory.GetFiles(Path.GetDirectoryName(FilePath)!).Should().Equal(FilePath);
    }

    [Fact]
    public void WhatIsKeptOfItemsTurnedOnAgain_IsReadAsItWas_AndUnknownWhereNothingIsSaidOfIt()
    {
        // Arrange
        var item = new SeenItem("x", "Tool", App: null, IsOff: true) { IsOffByUser = false, TurnedOn = [Time, Time.AddHours(1)], SeenAt = Time };
        var entry = new NewsEntry("x", NewsKind.TurnedOn, "Tool", App: null, Time, Time) { KnownAs = "Defender", WasOffByUser = true, IsRegisteredAnew = true, TimesInADay = 2 };

        // Act
        Seen.Change(_ => new SeenMenus(Time, [item], [entry]));
        var read = Seen.Read()!;
        File.WriteAllText(FilePath, $$$"""{"Version":{{{Version}}},"Menus":{"Time":"2026-03-02T09:00:00+00:00","Items":[{"Id":"x","Name":"Tool","IsOff":true}],"News":[{"Id":"x","Kind":"TurnedOn","Name":"Tool","Since":"2026-03-02T09:00:00+00:00","Found":"2026-03-02T09:00:00+00:00"}]}}""");
        var older = Seen.Read()!;

        // Assert
        read.Items.Should().ContainSingle().Which.Should().BeEquivalentTo(item);
        read.News.Should().Equal(entry);
        older.Items.Should().Equal(new SeenItem("x", "Tool", App: null, IsOff: true));
        older.News.Should().Equal(new NewsEntry("x", NewsKind.TurnedOn, "Tool", App: null, Time, Time));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"Version":3}""")]
    [InlineData("""{"Version":3,"Menus":{"Time":"2026-03-02T09:00:00+00:00","Items":null,"News":[]}}""")]
    [InlineData("""{"Version":3,"Menus":{"Time":"2026-03-02T09:00:00+00:00","Items":[],"News":[{"Id":"x","Kind":"Dropped"}]}}""")]
    [InlineData("""{"Version":2,"Menus":{"Time":"2026-03-02T09:00:00+00:00","Items":[],"News":[]}}""")]
    [InlineData("""{"Version":4,"Menus":{"Time":"2026-03-02T09:00:00+00:00","Items":[],"News":[]}}""")]
    [InlineData("""{"Version":3,"Menus":{"Time":"2026-03-02T09:00:00+00:00","Items":[{"Id":"Classic""")]
    public void DamagedOlderNewerOrHalfAFile_CountsAsNothing_AndIsReplaced(string content)
    {
        // Arrange
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, content.Replace("\"Version\":3", $"\"Version\":{Version}", StringComparison.Ordinal));
        File.WriteAllText(FilePath + ".new", "a write that was cut short");
        SeenMenus? handed = new(Time, [], []);

        // Act
        var read = Seen.Read();
        Seen.Change(kept =>
        {
            handed = kept;
            return new SeenMenus(Time, [], []);
        });

        // Assert
        read.Should().BeNull();
        handed.Should().BeNull();
        Seen.Read()!.Time.Should().Be(Time);
    }

    [Fact]
    public async Task SeveralCopiesOfTheApp_LoseNothingOfEachOther()
    {
        // Arrange
        const int copies = 4, changes = 8;
        Seen.Change(_ => new SeenMenus(Time, [], []));

        // Act
        await Task.WhenAll(Enumerable.Range(0, copies).Select(copy => Task.Run(() =>
        {
            foreach (var change in Enumerable.Range(0, changes))
            {
                Seen.Change(kept => kept! with { Items = [.. kept.Items, new SeenItem($"{copy}-{change}", "", App: null, IsOff: false)] });
                Seen.Read().Should().NotBeNull("nobody sees it half written");
            }
        }, TestContext.Current.CancellationToken)));

        // Assert
        Seen.Read()!.Items.Should().HaveCount(copies * changes).And.OnlyHaveUniqueItems();
        Directory.GetFiles(Path.GetDirectoryName(FilePath)!).Should().Equal(FilePath);
    }

    [Fact]
    public void Clear_LeavesNothing()
    {
        // Arrange
        Seen.Change(_ => new SeenMenus(Time, [], []));

        // Act
        Seen.Clear();
        Seen.Clear();

        // Assert
        Directory.Exists(Path.GetDirectoryName(FilePath)).Should().BeFalse();
        Seen.Read().Should().BeNull();
    }

    [Fact]
    public void History_TellsWhatWasRecordedSince_AlsoWhenAnOldChangeIsUndone()
    {
        // Arrange
        var log = new ChangeLogFolder(Path.Combine(_folder, "history"));
        var (old, undone, made) = (ChangeOf("old", days: -30), ChangeOf("undone", days: -20), ChangeOf("made", days: 0));
        log.Save(old);
        log.Save(undone);
        foreach (var file in Directory.GetFiles(Path.Combine(_folder, "history")))
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-20));
        File.WriteAllText(Path.Combine(_folder, "history", "20260101-000000-x.json"), "damaged");
        var since = DateTimeOffset.UtcNow.AddMinutes(-1);

        // Act
        log.Save(made);
        File.SetLastWriteTimeUtc(Directory.GetFiles(Path.Combine(_folder, "history"), $"*-{made.Id:N}.json").Single(), DateTime.UtcNow.AddSeconds(-5));
        log.Save(undone with { State = ChangeState.Undone });

        // Assert
        log.ReadSavedSince(since).Select(change => (change.Subject, change.State)).Should().Equal(("made", ChangeState.Done), ("undone", ChangeState.Undone));

        static Change ChangeOf(string subject, int days) => new(Guid.NewGuid(), DateTimeOffset.UtcNow.AddDays(days), ChangeKind.TurnOff, subject, ItemCount: 1, ChangeState.Done, []);
    }
}
