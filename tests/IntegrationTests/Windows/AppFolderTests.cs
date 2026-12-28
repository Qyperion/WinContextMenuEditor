using AwesomeAssertions;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Application.Settings;
using WinContextMenuEditor.Infrastructure.Windows;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>What is left in the profile of a user who removes the app.</summary>
public sealed class AppFolderTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"WinContextMenuEditor.Tests.{Guid.NewGuid():N}");

    private string AppFolder => Path.Combine(_folder, "WinContextMenuEditor");

    private ChangeLogFolder Log => new(Path.Combine(AppFolder, "history"));

    private SeenMenusFile Seen => new(Path.Combine(AppFolder, "menus.json"));

    private SettingsFile Settings => new(Path.Combine(AppFolder, "settings.json"));

    public AppFolderTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NothingIsLeft_WhicheverIsClearedFirst(bool isHistoryFirst)
    {
        // Arrange
        Settings.Save(new UserSettings { IsCompact = true });
        Log.Save(new Change(Guid.NewGuid(), DateTimeOffset.UnixEpoch, ChangeKind.Delete, "Tool", 1, ChangeState.Done, []));
        File.WriteAllText(Path.Combine(AppFolder, "history", "20260101-000000-x.json.new"), "a write that was cut short");

        Seen.Change(_ => new SeenMenus(DateTimeOffset.UnixEpoch, [], []));

        // Act
        if (isHistoryFirst)
            Log.Clear();
        Settings.Clear();
        Seen.Clear();
        Log.Clear();

        // Assert
        Directory.EnumerateFileSystemEntries(_folder).Should().BeEmpty();
        Settings.Load().Should().Be(new UserSettings());
        Log.Read().Changes.Should().BeEmpty();
    }

    [Fact]
    public void WhatTheAppDidNotMake_Stays()
    {
        // Arrange
        Settings.Save(new UserSettings());
        Directory.CreateDirectory(Path.Combine(AppFolder, "history"));
        var note = Path.Combine(AppFolder, "history", "note.txt");
        File.WriteAllText(note, "mine");

        // Act
        Settings.Clear();
        Log.Clear();

        // Assert
        Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories).Should().Equal(note);
    }

    [Fact]
    public void NothingThere_IsNoError()
    {
        // Act
        Settings.Clear();
        Log.Clear();

        // Assert
        Directory.EnumerateFileSystemEntries(_folder).Should().BeEmpty();
    }
}
