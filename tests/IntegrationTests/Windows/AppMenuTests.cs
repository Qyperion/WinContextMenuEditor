using AwesomeAssertions;

using Microsoft.Win32;

using System.IO.Compression;

using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>What the extension of an app really shows for the settings this app writes. It runs in a process of its own, where it finds
/// those of the test and not those of the user.</summary>
public sealed class AppMenuTests : IDisposable
{
    private const string SelfExtracting = "self.exe";

    private readonly TemporaryRegistry _registry = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("WinContextMenuEditor.Tests.").FullName;
    private readonly AppMenu _menu = KnownAppMenus.All.Single(menu => menu.App == "WinRAR");
    private readonly AppMenuSettings _settings;

    public AppMenuTests()
    {
        _settings = new AppMenuSettings(_registry, new WindowsFiles());
        _registry.Write(new RegistryLocation(Hive.CurrentUser, RegistryLocation.Classes));
        File.WriteAllText(Path.Combine(_folder, "text.txt"), "text");
        using (var archive = ZipFile.Open(Path.Combine(_folder, "one.zip"), ZipArchiveMode.Create))
            archive.CreateEntry("text.txt");
        File.Copy(Path.Combine(_folder, "one.zip"), Path.Combine(_folder, "two.zip"));
    }

    public void Dispose()
    {
        _registry.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData("Open with WinRAR (for usual archives)", "one.zip", "Open with &WinRAR")]
    [InlineData("Extract files...", "one.zip", "Extr&act files...")]
    [InlineData("Extract Here", "one.zip", "E&xtract Here")]
    [InlineData("Extract to <folder\\>", "one.zip", "&Extract to \"one\\\"")]
    [InlineData("Test archive", "one.zip", "Test arch&ive")]
    [InlineData("Convert archive...", "one.zip", "Convert archive...")]
    [InlineData("Add to archive...", "text.txt", "&Add to archive...")]
    [InlineData("Add to <archive name>", "text.txt", "Add &to \"text.rar\"")]
    [InlineData("Compress and email...", "text.txt", "Compress and email...")]
    [InlineData("Compress to <archive name> and email", "text.txt", "Compress to \"text.rar\" and email")]
    [InlineData("Extract each archive to separate folder", "one.zip|two.zip", "Extract each archive to &separate folder")]
    [InlineData("Open with WinRAR (for SFX archives)", SelfExtracting, "Open with &WinRAR")]
    public async Task EntryOfWinRar_IsInItsMenu_OnlyWhenItIsOn(string name, string files, string line)
    {
        // Arrange
        if (files is SelfExtracting)
            AddSelfExtracting();
        TurnAllOn();

        // Act
        var on = await LinesAsync(files);
        Switch(name, isOn: false);
        var off = await LinesAsync(files);

        // Assert
        on.Except(off).Should().Equal(line);
        off.Except(on).Should().BeEmpty();
    }

    [Theory]
    [InlineData("Drag and drop: display archiving items", "text.txt", "one.zip")]
    [InlineData("Drag and drop: display extraction items", "one.zip", "text.txt")]
    public async Task EntriesOfWinRarForDragging_AreInTheMenuOfADrop_OnlyWhenTheyAreOn(string name, string file, string otherFile)
    {
        // Arrange
        TurnAllOn();
        var target = Directory.CreateDirectory(Path.Combine(_folder, "target")).FullName;

        // Act
        var on = (await LinesAsync(file, target), await LinesAsync(otherFile, target));
        Switch(name, isOn: false);
        var off = (await LinesAsync(file, target), await LinesAsync(otherFile, target));

        // Assert
        on.Item1.Should().NotBeEmpty();
        off.Item1.Should().BeEmpty();
        off.Item2.Should().Equal(on.Item2);
    }

    [Fact]
    public async Task EntryOfWinRar_IsInItsModernMenu_OnlyWhenItIsOn()
    {
        // Arrange
        TurnAllOn();
        Switch(_menu.Submenu!, isOn: true);

        // Act
        var on = await ModernLinesAsync("one.zip");
        Switch("Extract to <folder\\>", isOn: false);
        var off = await ModernLinesAsync("one.zip");

        // Assert
        on.Except(off).Should().Equal("\t&Extract to \"one\\\"");
        off.Except(on).Should().BeEmpty();
        StateOfModern().HasSingleCommand.Should().BeFalse();
    }

    [Theory]
    [InlineData("one.zip", "&Extract to \"one\\\"")]
    [InlineData("text.txt", "Add &to \"text.rar\"")]
    public async Task ModernMenuOfWinRar_WithoutASubmenu_IsTheSameCommand_WhateverEntriesAreOn(string file, string command)
    {
        // Arrange
        TurnAllOn();
        Switch(_menu.Submenu!, isOn: false);

        // Act
        var on = await ModernLinesAsync(file);
        foreach (var entry in _menu.Entries)
            Switch(entry, isOn: false);
        var off = await ModernLinesAsync(file);

        // Assert
        on.Should().Equal(command);
        off.Should().Equal(command);
        StateOfModern().HasSingleCommand.Should().BeTrue();
    }

    [Fact]
    public async Task WinRar_WithoutSettings_ShowsTheEntriesThatAreSaidToBeOn()
    {
        // Act
        var lines = await LinesAsync("one.zip");

        // Assert
        lines.Should().Equal("Open with &WinRAR", "Extr&act files...", "E&xtract Here", "&Extract to \"one\\\"");
        _menu.Entries.Where(option => _settings.IsOn(option) is false).Select(option => option.Name).Should().Equal("Test archive", "Convert archive...");
    }

    [Fact]
    public async Task EntriesOfWinRar_AreInASubmenu_WhenThatIsOn()
    {
        // Arrange
        var flat = await LinesAsync("one.zip");

        // Act
        Switch(_menu.Submenu!, isOn: true);
        var lines = await LinesAsync("one.zip");

        // Assert
        lines[0].Should().Be("&WinRAR");
        lines[1..].Where(line => line != "\t").Should().Equal(flat.Select(line => $"\t{line}"));
    }

    /// <summary>Begins with a program of WinRAR that takes out what comes after it in the file. It is only looked at.</summary>
    private void AddSelfExtracting()
    {
        var program = Path.Combine(Path.GetDirectoryName(Library)!, "Zip.SFX");
        Assert.SkipUnless(File.Exists(program), "WinRAR has no program for files that extract themselves.");
        File.WriteAllBytes(Path.Combine(_folder, SelfExtracting), [.. File.ReadAllBytes(program), .. File.ReadAllBytes(Path.Combine(_folder, "one.zip"))]);
    }

    private void TurnAllOn()
    {
        foreach (var option in _menu.Entries)
            Switch(option, isOn: true);
    }

    private void Switch(string name, bool isOn) => Switch(_menu.Entries.Single(option => option.Name == name), isOn);

    private void Switch(AppSwitch option, bool isOn) => new ChangeWriter(_registry, Menus.NoFiles).Write(_settings.Switch(_menu, option, isOn).Writes);

    private AppMenuState StateOfModern() => _settings.Read(new PackagedCommand
    {
        Name = "WinRAR",
        Owner = new OwnerApp("WinRAR", Publisher: null, Library),
        ClassId = _menu.Classes[0],
        Package = new InstalledPackage { FullName = "WinRAR", FamilyName = "WinRAR", DisplayName = "WinRAR" },
        Verbs = [],
    })!;

    private string Library
    {
        get
        {
            var library = Registry.GetValue($@"HKEY_LOCAL_MACHINE\{RegistryLocation.Classes}\CLSID\{_menu.Classes[0]:B}\InprocServer32", valueName: null, defaultValue: null) as string;
            Assert.SkipUnless(File.Exists(library), "WinRAR is not installed.");
            Assert.SkipUnless(new WindowsFiles().FitOf(library!) is LibraryFit.Fits, "WinRAR is for another processor, and only a program for that one can load it.");
            return library!;
        }
    }

    /// <param name="files">With a bar between them.</param>
    /// <param name="target">See <see cref="OpenedMenu.OfExtensionAsync"/>.</param>
    private Task<string[]> LinesAsync(string files, string? target = null) =>
        OpenedMenu.OfExtensionAsync(_registry, Library, _menu.Classes[0], target, [.. files.Split('|').Select(file => Path.Combine(_folder, file))]);

    private Task<string[]> ModernLinesAsync(string file) => OpenedMenu.OfCommandAsync(_registry, Library, _menu.Classes[0], Path.Combine(_folder, file));
}
