using AwesomeAssertions;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Commands;

/// <summary>Each single setting on its way into the registry and back.</summary>
public class CommandSettingsTests
{
    private const string Name = OwnCommand.KeyPrefix + "Tool";

    /// <summary>A command with a value of its own for everything there is to set.</summary>
    private static readonly CommandSettings Full = new()
    {
        Name = "My &tool",
        Line = new CommandLine(@"C:\Tools\tool.exe", "--open \"%1\"", Window: CommandWindow.Minimized),
        Icon = @"C:\Tools\tool.ico,2",
        Position = CommandPosition.Bottom,
        NeedsShift = true,
        SelectionLimit = SelectionLimit.One,
        HasShield = true,
        IsOnlyInExplorer = true,
        KeepsWorkingFolder = true,
        IsNeverDefault = true,
        IsGrayWhenUnavailable = true,
        Files = new FileFilter(FileFilterKind.Extensions, ".jpg, .png"),
        Modern = new ModernSettings { IconOnDark = @"C:\Tools\dark.ico", WorkingFolder = @"C:\Work", ArgumentsForSeveral = "--all \"%V\"", Separator = ";" },
    };

    private static readonly Dictionary<string, Func<CommandSettings, CommandSettings>> Edits = new(StringComparer.Ordinal)
    {
        ["name"] = settings => settings with { Name = "&Renamed && more" },
        ["program"] = settings => settings with { Line = settings.Line with { Program = @"%ProgramFiles%\other tool.exe" } },
        ["arguments"] = settings => settings with { Line = settings.Line with { Arguments = "--at \"%W\" \"%V\" 100%%" } },
        ["no arguments"] = settings => settings with { Line = settings.Line with { Arguments = "" } },
        ["administrator"] = settings => settings with { Line = settings.Line with { AsAdministrator = true } },
        ["icon"] = settings => settings with { Icon = @"%SystemRoot%\System32\imageres.dll,-102" },
        ["no icon"] = settings => settings with { Icon = "" },
        ["position: usual"] = settings => settings with { Position = CommandPosition.Usual },
        ["position: top"] = settings => settings with { Position = CommandPosition.Top },
        ["limit: fifteen"] = settings => settings with { SelectionLimit = SelectionLimit.Fifteen },
        ["limit: none"] = settings => settings with { SelectionLimit = SelectionLimit.None },
        ["limit: together"] = settings => settings with { SelectionLimit = SelectionLimit.Together },
        ["without shift"] = settings => settings with { NeedsShift = false },
        ["without a shield"] = settings => settings with { HasShield = false },
        ["on the desktop too"] = settings => settings with { IsOnlyInExplorer = false },
        ["in the working folder"] = settings => settings with { KeepsWorkingFolder = false },
        ["may be the default"] = settings => settings with { IsNeverDefault = false },
        ["hidden when unavailable"] = settings => settings with { IsGrayWhenUnavailable = false },
        ["all files"] = settings => settings with { Files = FileFilter.None },
        ["other extensions"] = settings => settings with { Files = new FileFilter(FileFilterKind.Extensions, ".7z") },
        ["names of files"] = settings => settings with { Files = new FileFilter(FileFilterKind.NamePattern, @"^img_\d+") },
        ["dark icon"] = settings => settings with { Modern = settings.Modern with { IconOnDark = @"%SystemRoot%\night.ico" } },
        ["no dark icon"] = settings => settings with { Modern = settings.Modern with { IconOnDark = "" } },
        ["folder to start in"] = settings => settings with { Modern = settings.Modern with { WorkingFolder = @"%TEMP%\%W" } },
        ["no folder to start in"] = settings => settings with { Modern = settings.Modern with { WorkingFolder = "" } },
        ["window: usual"] = settings => settings with { Line = settings.Line with { Window = CommandWindow.Usual } },
        ["window: maximized"] = settings => settings with { Line = settings.Line with { Window = CommandWindow.Maximized } },
        ["window: hidden"] = settings => settings with { Line = settings.Line with { Window = CommandWindow.Hidden } },
        ["names in the arguments"] = settings => settings with { Line = settings.Line with { Arguments = "\"%W\\%BaseName%.zip\" \"%FileName%\" \"%Extension%\"" } },
        ["link"] = settings => settings with { Line = settings.Line with { Program = "https://example.com/?q=%E2%82%AC", Arguments = "" } },
        ["arguments for several"] = settings => settings with { Modern = settings.Modern with { ArgumentsForSeveral = "" } },
        ["between the paths"] = settings => settings with { Modern = settings.Modern with { Separator = "\" \"" } },
    };

    private readonly FakeSystem _system = new();

    public CommandSettingsTests() => _system.Registry.Add(@"HKCU\Software\Classes");

    public static TheoryData<string, CommandMenus> EditsInMenus
    {
        get
        {
            var data = new TheoryData<string, CommandMenus>();
            foreach (var edit in Edits.Keys)
            {
                foreach (var menus in new[] { CommandMenus.Classic, CommandMenus.Modern, CommandMenus.Both })
                    data.Add(edit, menus);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(EditsInMenus))]
    public void SettingThatIsChanged_IsReadBack_WithAllTheOthersAsTheyWere(string edit, CommandMenus menus)
    {
        // Arrange
        var planner = new CommandPlanner(_system.Registry);
        Make(planner.Add(new CommandDraft(Full), [MenuPlace.AllFiles], Hive.CurrentUser, Name, menus));
        var keys = CommandPlanner.KeysIn(menus, [MenuPlace.AllFiles], Hive.CurrentUser, Name);
        var (before, wanted) = (Read(keys), Edits[edit](KeptIn(menus, Full)));

        // Act
        Make(planner.Edit(keys, before, wanted));
        var (after, eachAfter) = (Read(keys), ReadEach());
        Make(planner.Edit(keys, after, before));

        // Assert
        before.Should().Be(KeptIn(menus, Full));
        after.Should().Be(KeptIn(menus, wanted));
        eachAfter.Should().Equal(keys.Select(key => KeptIn(MenuOf(key), wanted)), "each menu has its own key");
        Read(keys).Should().Be(before, "it is changed back");
        ReadEach().Should().Equal(keys.Select(key => KeptIn(MenuOf(key), Full)));

        List<CommandSettings> ReadEach() => [.. keys.Select(key => Read([key]))];

        static CommandMenus MenuOf(CommandKey key) => CommandKey.MenusOf([key]);
    }

    /// <summary>What is left of the settings in a menu that does not know all of them.</summary>
    private static CommandSettings KeptIn(CommandMenus menus, CommandSettings settings) => menus switch
    {
        CommandMenus.Classic => settings with
        {
            SelectionLimit = settings.SelectionLimit is SelectionLimit.Together ? SelectionLimit.None : settings.SelectionLimit,
            Files = settings.Files.Kind is FileFilterKind.NamePattern ? FileFilter.None : settings.Files,
            Modern = new ModernSettings(),
        },
        CommandMenus.Modern => settings with
        {
            Position = CommandPosition.Usual,
            NeedsShift = false,
            HasShield = false,
            IsNeverDefault = false,
            IsGrayWhenUnavailable = false,
        },
        _ => settings,
    };

    private CommandSettings Read(IReadOnlyList<CommandKey> keys) => new CommandReader(_system.Registry, _system, _system).Read(keys)!.Settings;

    private void Make(ChangePlan plan) => new ChangeWriter(_system.Registry).Write(plan.Writes);
}
