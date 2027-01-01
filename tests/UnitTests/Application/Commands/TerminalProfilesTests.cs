using AwesomeAssertions;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Commands;

public class TerminalProfilesTests
{
    private const string Family = "Microsoft.WindowsTerminal_8wekyb3d8bbwe";
    private const string Preview = "Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe";
    private const string PowerShell = "{61c54bbd-c2c6-5271-96e7-009a87ff44bf}";
    private const string GitBash = "{2ece5bfe-50ed-5f3a-ab87-5cd4baafed2b}";
    private const string InstallPath = @"C:\Program Files\WindowsApps\Terminal";

    private readonly FakeSystem _system = new();
    private readonly FakeAppIcons _icons = new();

    private TerminalProfiles Profiles => new(_system, _system);

    [Fact]
    public void WithoutATerminal_ThereIsNothingToChooseFrom()
    {
        Profiles.AreThere.Should().BeFalse();
        Profiles.Read().Should().BeEmpty();
    }

    [Fact]
    public void TerminalThatWasNeverOpened_IsToldFromOneWithBrokenSettings()
    {
        // Arrange
        AddTerminal(Family, settings: null);
        AddTerminal(Preview, "{ \"profiles\": ");

        // Act
        var editions = Profiles.Read();

        // Assert
        Profiles.AreThere.Should().BeTrue();
        editions.Select(edition => (edition.FamilyName, edition.IsPreview, edition.State)).Should().Equal((Family, false, TerminalSettingsState.NeverOpened), (Preview, true, TerminalSettingsState.Unreadable));
        editions.Should().AllSatisfy(edition => edition.Profiles.Should().BeEmpty());
    }

    /// <summary>People write into that file by hand, and the terminal takes it as they leave it.</summary>
    [Theory]
    [InlineData("{ \"list\": [ PROFILES ] }")]
    [InlineData("[ PROFILES ]")]
    public void Settings_AreReadWithCommentsAndCommas_InBothForms(string profiles)
    {
        // Arrange
        AddTerminal(Family, $$"""
            // The settings of the terminal
            {
                "defaultProfile": "{{PowerShell}}", /* the first */
                "profiles": {{profiles.Replace("PROFILES", $$"""{ "guid": "{{PowerShell}}", "name": "Windows PowerShell", "commandline": "powershell.exe", }, 7, { "guid": "{{GitBash.ToUpperInvariant()}}", "name": "R&D // 2" },""", StringComparison.Ordinal)}},
            }
            """);

        // Act
        var edition = Profiles.Read().Single();

        // Assert
        edition.State.Should().Be(TerminalSettingsState.Read);
        edition.Profiles.Select(profile => (profile.Id, profile.Name)).Should().Equal((new Guid(PowerShell), "Windows PowerShell"), (new Guid(GitBash), "R&D // 2"));
    }

    [Theory]
    [InlineData("""{ "profiles": 7 }""")]
    [InlineData("""{ "profiles": { "list": {} } }""")]
    [InlineData("""{ "profiles": [ { "guid": 7, "name": [] }, { "guid": "no number" } ] }""")]
    [InlineData("""[]""")]
    [InlineData("""7""")]
    public void WhatIsNoProfile_IsLeftOut(string settings)
    {
        // Arrange
        AddTerminal(Family, settings);

        // Act & Assert
        Profiles.Read().Single().Profiles.Should().BeEmpty();
    }

    [Fact]
    public void ProfileThatTheTerminalDoesNotOffer_IsNotOfferedHereEither()
    {
        // Arrange
        AddFragment("Git", "git-bash.json", $$"""{ "profiles": [ { "guid": "{{GitBash}}", "name": "Git Bash", "icon": "%ProgramFiles%\\Git\\git.ico" } ] }""");
        _system.WithPackage(new InstalledPackage { FullName = "Tool_1", FamilyName = "Tool_abc", DisplayName = "Tool" }, "");
        AddTerminal(Family, """
            {
                "disabledProfileSources": [ "Windows.Terminal.Azure" ],
                "profiles": { "list": [
                    { "guid": "{00000000-0000-0000-0000-000000000001}", "name": "Hidden", "hidden": true },
                    { "guid": "{00000000-0000-0000-0000-000000000002}", "name": "Azure", "source": "Windows.Terminal.Azure" },
                    { "guid": "{00000000-0000-0000-0000-000000000003}", "name": "Ubuntu", "source": "Windows.Terminal.Wsl", "hidden": false },
                    { "guid": "{00000000-0000-0000-0000-000000000004}", "name": "Uninstalled", "source": "Gone" },
                    { "guid": "{00000000-0000-0000-0000-000000000005}", "name": "Outside", "source": "..\\..\\Gone" },
                    { "guid": "{2ece5bfe-50ed-5f3a-ab87-5cd4baafed2b}", "name": "Git Bash", "source": "Git" },
                    { "guid": "{00000000-0000-0000-0000-000000000006}", "name": "Of a package", "source": "Tool_abc" }
                ] }
            }
            """);

        // Act
        var names = Profiles.Read().Single().Profiles.Select(profile => profile.Name);

        // Assert
        names.Should().Equal("Ubuntu", "Git Bash", "Of a package");
    }

    /// <summary>The number of Git Bash is the one the terminal has given it; it is not in the file of Git for Windows.</summary>
    [Fact]
    public void ProfileWithoutANumber_GetsTheOneTheTerminalGivesIt()
    {
        TerminalProfiles.IdOf("Git Bash", "Git").Should().Be(new Guid(GitBash));
        TerminalProfiles.IdOf("Git Bash", "").Should().NotBe(new Guid(GitBash));
    }

    [Fact]
    public void Icon_ComesFromTheProfile_FromItsProgram_OrFromTheTerminal()
    {
        // Arrange
        const string pictures = InstallPath + @"\ProfileIcons\";
        const string ico = @"C:\Program Files\Git\git.ico";
        _system.WithFile(ico).WithFile(@"C:\own.png").WithFile(@"C:\own.jpg").WithFile(@"\\server\own.ico").WithFile(InstallPath + @"\\\server\own.png").WithFile(InstallPath + @"\C:\own.png");
        foreach (var name in new[] { PowerShell, "{9acb9455-ca41-5af7-950f-6bca1bc9722f}", "pwsh", "vs-cmd", "vs-powershell" })
            _system.WithFile($"{pictures}{name}.png");
        AddFragment("Git", "git-bash.json", $$"""{ "profiles": [ { "name": "Git Bash", "icon": "{{ico.Replace('\\', '/')}}" } ] }""");
        AddTerminal(Family, $$"""
            { "profiles": { "list": [
                { "guid": "{{PowerShell}}", "name": "PowerShell" },
                { "guid": "{{GitBash}}", "name": "Git Bash", "source": "Git" },
                { "name": "Ubuntu", "source": "Windows.Terminal.Wsl" },
                { "name": "PowerShell 7", "source": "Windows.Terminal.PowershellCore" },
                { "name": "Developer PowerShell", "source": "Windows.Terminal.VisualStudio" },
                { "name": "Developer Command Prompt", "source": "Windows.Terminal.VisualStudio" },
                { "name": "Own picture", "icon": "C:\\own.png" },
                { "name": "Own program", "icon": "C:\\Program Files\\Git\\git.ico,0" },
                { "name": "Of the terminal", "icon": "ms-appx:///ProfileIcons/pwsh.png" },
                { "name": "Photo", "icon": "C:\\own.jpg" },
                { "name": "Emoji", "icon": "\uD83D\uDE80" },
                { "name": "Web", "icon": "https://example.com/a.ico" },
                { "name": "Server", "icon": "\\\\server\\own.ico" },
                { "name": "Outside", "icon": "ms-appx:///../../own.png" },
                { "name": "Server of the package", "icon": "ms-appx://///server/own.png" },
                { "name": "Drive of the package", "icon": "ms-appx:///C%3A/own.png" },
                { "name": "None" }
            ] } }
            """);
        _system.Asked.Clear();

        // Act
        var icons = Profiles.Read().Single().Profiles.ToDictionary(profile => profile.Name, profile => profile.Icon.Length > 0 ? profile.Icon : profile.Picture?.Image.File);

        // Assert
        icons.Should().BeEquivalentTo(new Dictionary<string, string?>
        {
            ["PowerShell"] = $"{pictures}{PowerShell}.png",
            ["Git Bash"] = ico,
            ["Ubuntu"] = pictures + "{9acb9455-ca41-5af7-950f-6bca1bc9722f}.png",
            ["PowerShell 7"] = pictures + "pwsh.png",
            ["Developer PowerShell"] = pictures + "vs-powershell.png",
            ["Developer Command Prompt"] = pictures + "vs-cmd.png",
            ["Own picture"] = @"C:\own.png",
            ["Own program"] = ico + ",0",
            ["Of the terminal"] = pictures + "pwsh.png",
            ["Photo"] = null,
            ["Emoji"] = null,
            ["Web"] = null,
            ["Server"] = null,
            ["Outside"] = null,
            ["Server of the package"] = null,
            ["Drive of the package"] = null,
            ["None"] = null,
        });
        _system.Asked.Should().NotContain(asked => asked.StartsWith(@"\\", StringComparison.Ordinal), "asking a server for a file signs in to it");
    }

    /// <summary>Nothing looks at the letters of a text before it is asked for.</summary>
    [Fact]
    public void TextWithHalfOfALetter_TakesNoOtherProfileWithIt()
    {
        // Arrange
        AddTerminal(Family, """{ "disabledProfileSources": [ "\ud83d" ], "profiles": [ { "name": "\ud83d" }, { "name": "Good", "icon": "\ud83d", "source": "\ud83d" } ] }""");

        // Act & Assert
        Profiles.Read().Single().Profiles.Should().ContainSingle().Which.Name.Should().Be("Good");
    }

    [Theory]
    [InlineData("@work", "work")]
    [InlineData(@"@\\server\share\x.dll,-1", @"\\server\share\x.dll,-1")]
    [InlineData("@", GitBash)]
    public void NameThatWindowsWouldLookUpSomewhere_IsATextInTheMenu(string name, string expected)
    {
        // Act
        var draft = TerminalProfiles.ToDraft([(EditionOf(Family), new TerminalProfile(new Guid(GitBash), name)), (EditionOf(Family), new TerminalProfile(new Guid(PowerShell), "Other"))], asAdministrator: false, "Several", text => text, _icons);

        // Assert
        draft.Should().BeOfType<SubmenuDraft>().Which.Entries[0].Subject.Should().Be(expected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OneProfile_IsACommandOfItsOwn_AndItsNameIsNoPartOfTheLine(bool asAdministrator)
    {
        // Arrange
        var chosen = (EditionOf(Family), new TerminalProfile(new Guid(GitBash), "R&D' ; calc.exe", Picture: new AppPicture("terminal-x", new ImageIcon("x.png"))));

        // Act
        var draft = TerminalProfiles.ToDraft([chosen], asAdministrator, "Several", name => $"Open here: {name}", _icons);

        // Assert
        var settings = draft.Should().BeOfType<CommandDraft>().Which.Settings;
        draft.Subject.Should().Be("Open here: R&D' ; calc.exe");
        settings.Line.Arguments.Should().Contain($@"$env:LOCALAPPDATA\Microsoft\WindowsApps\{Family}\wt.exe ('-p {GitBash} -d '").And.NotContain("calc").And.Contain("Start-Sleep").And.EndWith("\"%V\"");
        settings.Line.Arguments.Contains("-Verb RunAs", StringComparison.Ordinal).Should().Be(asAdministrator);
        (settings.HasShield, settings.IsNeverDefault, settings.Line.AsAdministrator).Should().Be((asAdministrator, true, false), "the script asks for the rights by itself");
        settings.Icon.Should().Be(_icons.Keep(chosen.Item2.Picture!)!.File);
    }

    [Fact]
    public void SeveralProfiles_AreASubmenu_InWhichEachHasItsPlainName()
    {
        // Act
        var draft = TerminalProfiles.ToDraft(
            [(EditionOf(Family), new TerminalProfile(new Guid(PowerShell), "PowerShell")), (EditionOf(Preview), new TerminalProfile(new Guid(GitBash), new string('x', 90), Icon: @"C:\git.ico"))],
            asAdministrator: false, "Terminal with a profile", name => $"Open here: {name}", _icons);

        // Assert
        var submenu = draft.Should().BeOfType<SubmenuDraft>().Subject;
        submenu.Settings.Name.Should().Be("Terminal with a profile");
        var entries = submenu.Entries.Cast<CommandDraft>().Select(entry => entry.Settings).ToList();
        entries.Select(entry => entry.Name).Should().Equal("PowerShell", new string('x', MenuText.Longest));
        entries[0].Icon.Should().Be(ReadyMade.TerminalProfile.Command.Settings.Icon);
        entries[1].Icon.Should().Be(@"C:\git.ico");
        entries[1].Line.Arguments.Should().Contain(Preview);
    }

    [Theory]
    [InlineData(CommandMenus.Classic)]
    [InlineData(CommandMenus.Modern)]
    public void ProfileThatACommandOpens_IsKnown_AlsoFromASubmenu(CommandMenus menus)
    {
        // Arrange
        _system.Registry.Add(@"HKCU\Software\Classes");
        var (first, second, third) = (new TerminalProfile(new Guid(PowerShell), "One"), new TerminalProfile(new Guid(GitBash), "Two"), new TerminalProfile(Guid.NewGuid(), "Three"));
        Add([(EditionOf(Family), first)]);
        Add([(EditionOf(Family), second), (EditionOf(Preview), third)]);

        // Act
        var isAdded = TerminalProfiles.AddedIn(_system.Registry, _system.ReadCatalog().OwnCommands);

        // Assert
        new[] { first, second, third }.Select(profile => (isAdded(EditionOf(Family), profile), isAdded(EditionOf(Preview), profile))).Should().Equal((true, false), (true, false), (false, true));

        void Add((TerminalEdition, TerminalProfile)[] chosen)
        {
            var draft = TerminalProfiles.ToDraft(chosen, asAdministrator: false, "Several", name => name, _icons);
            var plan = new CommandPlanner(_system.Registry).Add(draft, ReadyMade.TerminalProfile.Places, Hive.CurrentUser, CommandPlanner.NewKeyName(draft), menus);
            new WinContextMenuEditor.Application.Changes.ChangeWriter(_system.Registry).Write(plan.Writes);
        }
    }

    private static TerminalEdition EditionOf(string family) => new(family, family == Preview, TerminalSettingsState.Read, []);

    private void AddTerminal(string family, string? settings)
    {
        _system.WithFile($@"%LOCALAPPDATA%\Microsoft\WindowsApps\{family}\wt.exe").WithPackage(new InstalledPackage { FullName = family, FamilyName = family, DisplayName = "Terminal", InstallPath = InstallPath }, "");
        if (settings is not null)
            _system.WithOnDisk(Environment.ExpandEnvironmentVariables($@"%LOCALAPPDATA%\Packages\{family}\LocalState\settings.json"), text: settings);
    }

    private void AddFragment(string source, string file, string content) => _system.WithOnDisk(Environment.ExpandEnvironmentVariables($@"%ProgramData%\Microsoft\Windows Terminal\Fragments\{source}\{file}"), text: content);
}
