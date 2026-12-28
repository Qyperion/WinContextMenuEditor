using AwesomeAssertions;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Domain;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.ModernMenu;

public class StartPreviewTests
{
    [Theory]
    [InlineData("*", "", @"C:\Example\My report.txt")]
    [InlineData("*", "*.JPG png", @"C:\Example\My report.JPG")]
    [InlineData(@"SystemFileAssociations\.md", "", @"C:\Example\My report.md")]
    [InlineData(@"SystemFileAssociations\image", "", @"C:\Example\My report.txt")]
    [InlineData(@"SystemFileAssociations\Directory.Image", "", @"C:\Example\My folder")]
    [InlineData("Directory", "", @"C:\Example\My folder")]
    [InlineData(@"Directory\Background", "", @"C:\Example\My folder")]
    [InlineData("Drive", "", @"D:\")]
    public void Preview_IsForSomethingTheCommandIsShownFor(string place, string extensions, string clicked)
    {
        // Arrange
        var settings = new CommandSettings
        {
            Line = new CommandLine("tool.exe", "--in \"%V\""),
            Files = extensions.Length > 0 ? new FileFilter(FileFilterKind.Extensions, extensions) : FileFilter.None,
        };

        // Act
        var preview = StartPreview.Of(settings, [new MenuPlace(place), MenuPlace.ThisPC], CommandMenus.Both)!;

        // Assert
        preview.Clicked.Should().Equal(clicked);
        preview.Program.Should().Be("tool.exe");
        preview.Arguments.Should().Equal("--in", clicked);
    }

    [Theory]
    [InlineData(CommandMenus.Both, "*", 2)]
    [InlineData(CommandMenus.Classic, "*", 1)]
    [InlineData(CommandMenus.Both, @"Directory\Background", 1)]
    public void SeveralItems_AreShown_WhereOneProgramGetsThemAll(CommandMenus menus, string place, int count)
    {
        // Arrange
        var settings = new CommandSettings { Line = new CommandLine("tool.exe", "\"%V\""), SelectionLimit = SelectionLimit.Together };

        // Act
        var preview = StartPreview.Of(settings, [new MenuPlace(place)], menus)!;

        // Assert
        preview.Clicked.Should().HaveCount(count);
        preview.Arguments.Should().Equal(preview.Clicked);
    }

    [Theory]
    [InlineData("\"%V\" 5%", @"Directory\Background", CommandMenus.Classic, @"C:\Example\My folder\.|5%", null)]
    [InlineData("\"%V\" 5%", @"Directory\Background", CommandMenus.Modern, @"C:\Example\My folder|5%", null)]
    [InlineData("\"%V\" 5%", @"Directory\Background", CommandMenus.Both, @"C:\Example\My folder|5%", @"C:\Example\My folder\.|5%")]
    [InlineData("\"%V\"", "Drive", CommandMenus.Classic, @"D:\\.", null)]
    [InlineData("\"%W\" \"%BaseName%\" %%TEMP%%", "*", CommandMenus.Both, @"C:\Example|My report|%TEMP%", @"C:\Example\.|My report|%TEMP%")]
    [InlineData("\"%V\" \"%D0%9C\"", "*", CommandMenus.Both, @"C:\Example\My report.txt|%D0%9C", null)]
    public void PathTheClassicMenuWritesInAnotherWay_IsShownSo(string arguments, string place, CommandMenus menus, string expected, string? inClassicMenu)
    {
        // Act
        var preview = StartPreview.Of(new CommandSettings { Line = new CommandLine("tool.exe", arguments) }, [new MenuPlace(place)], menus)!;

        // Assert
        preview.Arguments.Should().Equal(expected.Split('|'));
        (preview.InClassicMenu is null ? null : string.Join('|', preview.InClassicMenu)).Should().Be(inClassicMenu);
    }

    /// <summary>cmd and the programs it starts have rules of their own for a backslash before a mark.</summary>
    [Theory]
    [InlineData("/k pushd %V")]
    [InlineData("/k tool.exe %V")]
    public void RootOfADrive_IsShownAsCmdOrTheProgramTakesIt(string arguments)
    {
        // Act
        var preview = StartPreview.Of(new CommandSettings { Line = new CommandLine("cmd.exe", arguments) }, [MenuPlace.Drive], CommandMenus.Modern)!;

        // Assert
        preview.Arguments[^1].Should().Be(@"D:\");
    }

    /// <summary>A path without marks is put between them, and what else is done for cmd is no business of the user.</summary>
    [Theory]
    [InlineData(@"C:\run.bat", "%V x", @"C:\Example\My report.txt|x")]
    [InlineData(@"C:\Windows\System32\cmd.exe", "/k type %V", @"/k|type|C:\Example\My report.txt")]
    public void WhatGoesThroughCmd_IsShownAsItArrives(string program, string arguments, string expected)
    {
        // Act
        var preview = StartPreview.Of(new CommandSettings { Line = new CommandLine(program, arguments, AsAdministrator: true) }, [MenuPlace.AllFiles], CommandMenus.Both)!;

        // Assert
        preview.Program.Should().Be(program);
        preview.Arguments.Should().Equal(expected.Split('|'));
        preview.InClassicMenu.Should().BeNull();
    }

    [Fact]
    public void WhatIsOnlyOpened_GetsNothing()
    {
        // Act & Assert
        StartPreview.Of(new CommandSettings { Line = new CommandLine("https://example.com", "\"%V\"") }, [], CommandMenus.Both)!.Arguments.Should().BeEmpty();
        StartPreview.Of(new CommandSettings(), [], CommandMenus.Both).Should().BeNull();
    }
}
