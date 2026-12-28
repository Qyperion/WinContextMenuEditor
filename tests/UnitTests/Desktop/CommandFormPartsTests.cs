using AwesomeAssertions;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Desktop.Commands;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Desktop;

/// <summary>What the form of a command works out by itself.</summary>
public class CommandFormPartsTests
{
    [Theory]
    [InlineData("|\"%V\"", "\"%FileName%\"| \"%V\"")]
    [InlineData("\"%V\"|", "\"%V\" \"%FileName%\"|")]
    [InlineData("a |b", "a \"%FileName%\"| b")]
    [InlineData("--out=| x", "--out=\"%FileName%\"| x")]
    [InlineData("\"in |.zip\"", "\"in %FileName%|.zip\"")]
    [InlineData("|", "\"%FileName%\"|")]
    public void InsertedName_StandsApartFromTheOtherArguments(string before, string after)
    {
        // Arrange
        var cursor = before.IndexOf('|', StringComparison.Ordinal);

        // Act
        var (text, end) = ArgumentsText.Insert(before.Remove(cursor, 1), cursor, 0, "%FileName%");

        // Assert
        text.Insert(end, "|").Should().Be(after);
    }

    [Fact]
    public void InsertedName_TakesThePlaceOfWhatIsSelected() => ArgumentsText.Insert("a bc d", 2, 2, "%V").Should().Be(("a \"%V\" d", 6));

    [Fact]
    public void WhatTheLastChoicePutThere_GoesWithTheNext_ButNothingOfTheUser()
    {
        // Arrange
        var chosen = new ChosenStart();
        var arguments = "\"%V\"";

        // Act
        arguments = Choose("-File \"C:\\a.ps1\"", "A");
        arguments = Choose("-File \"C:\\b.ps1\"", "");
        var both = arguments;
        arguments = Choose("", "");

        // Assert
        both.Should().Be("-File \"C:\\b.ps1\" \"%V\"");
        arguments.Should().Be("\"%V\"");

        string Choose(string start, string name)
        {
            var own = chosen.OwnOf(arguments);
            chosen.Set(start, name);
            return $"{start} {own}".Trim();
        }
    }

    [Fact]
    public void WhatTheUserHasChanged_IsTheirs()
    {
        // Arrange
        var chosen = new ChosenStart();
        chosen.Set("--app x", "Lua");

        // Act & Assert
        chosen.OwnOf("--app x").Should().BeEmpty();
        chosen.OwnOf("--app xy \"%V\"").Should().Be("--app xy \"%V\"");
        chosen.OwnOf("--other --app x").Should().Be("--other --app x");
        chosen.OwnNameOf("Lua").Should().BeEmpty();
        chosen.OwnNameOf("My Lua").Should().Be("My Lua");
    }

    /// <summary>The file by whose name an app of the Store starts has no icon in it: Windows would show the one of any program.</summary>
    [Fact]
    public void AppOfTheStore_HasTheIconThatIsKeptForIt_ButNotForOtherUsers()
    {
        // Arrange
        var chosen = new ChosenStart();
        var kept = new KeptIcon(@"C:\icons\Paint.ico", @"C:\icons\Paint-dark.ico");
        var (paint, none) = (new InstalledApp("Paint", @"%LOCALAPPDATA%\Microsoft\WindowsApps\Paint_abc\mspaint.exe", "") { IsStoreProgram = true }, new KeptIcon("", ""));

        // Act & Assert
        chosen.Set(paint, kept);
        chosen.IconFor(paint.Program, isForAllUsers: false).Should().Be(kept);
        chosen.IconFor(paint.Program, isForAllUsers: true).Should().Be(none, "nobody else can read it");
        chosen.IconFor(@"C:\tool.exe", isForAllUsers: true).Should().Be(new KeptIcon(@"C:\tool.exe", ""), "the user has typed another program since");

        chosen.Set(paint, icon: null);
        chosen.IconFor(paint.Program, isForAllUsers: false).Should().Be(none);

        chosen.Set(new InstalledApp("Tool", @"C:\tool.exe", "/a"), icon: null);
        chosen.IconFor(@"C:\tool.exe", isForAllUsers: true).Should().Be(new KeptIcon(@"C:\tool.exe", ""));
    }

    /// <summary>Some apps have a black picture for the light theme and a white one for the dark.</summary>
    [Fact]
    public void ClassicMenu_HasTheIconThatCanBeSeenNow_AndTheModernOneBoth()
    {
        // Arrange
        var (two, one) = (new KeptIcon("black.ico", "white.ico"), new KeptIcon("any.ico", ""));

        // Act & Assert
        two.For(CommandMenus.Classic, isDark: true).Should().Be(new KeptIcon("white.ico", ""));
        two.For(CommandMenus.Classic | CommandMenus.Modern, isDark: true).Should().Be(two with { InClassic = "white.ico" });
        two.For(CommandMenus.Modern, isDark: true).Should().Be(two);
        two.For(CommandMenus.Classic | CommandMenus.Modern, isDark: false).Should().Be(two);
        one.For(CommandMenus.Classic | CommandMenus.Modern, isDark: true).Should().Be(one);
    }

    /// <summary>To ask for a file on a server that is gone takes many seconds, and the window has to go on taking letters.</summary>
    [Fact]
    public void ProgramThatIsTyped_IsShownWithoutAskingTheDisk()
    {
        // Arrange
        var system = new FakeSystem().WithFile(@"C:\Windows\System32\cmd.exe");
        var program = new TypedProgram(new CommandRules(system), start: "old.exe");

        // Act
        var before = program.StoredFor(" cmd.exe ");
        var asked = system.Asked.Count;
        var stored = program.Ask(" cmd.exe ");
        program.Learn(" cmd.exe ", stored);

        // Assert
        before.Should().Be("cmd.exe");
        asked.Should().Be(0);
        stored.Should().Be(@"C:\Windows\System32\cmd.exe");
        program.StoredFor("cmd.exe").Should().Be(stored);
        program.StoredFor("cmd.ex").Should().Be("cmd.ex", "the answer was for something else");
        program.StoredFor("old.exe").Should().Be("old.exe");
        program.Ask("old.exe").Should().Be("old.exe", "what the user did not change stays as it is");
    }
}
