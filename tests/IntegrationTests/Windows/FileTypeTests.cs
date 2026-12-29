using AwesomeAssertions;

using Microsoft.Win32;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Clicked;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>What Windows itself takes from the classes of the test for a file, beside what the app says of it.</summary>
public sealed class FileTypeTests : IDisposable
{
    private const string Extension = ".wcmetest";

    private readonly TemporaryRegistry _registry = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("WinContextMenuEditor.Tests.").FullName;
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"WinContextMenuEditor.Tests.{Guid.NewGuid():N}{Extension}");

    public FileTypeTests()
    {
        File.WriteAllText(_file, "");
        Command("*", "of all files");
        foreach (var place in new[] { "Tool", "Other", "Unknown", Extension, $@"SystemFileAssociations\{Extension}", @"SystemFileAssociations\text", @"SystemFileAssociations\image" })
            Command(place, $"of {place}");
    }

    public void Dispose()
    {
        _registry.Dispose();
        File.Delete(_file);
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData("the program", "Tool", null, "Tool", "text")]
    [InlineData("no program", null, null, Extension, "text")]
    [InlineData("a program that is gone", "Gone", null, Extension, "text")]
    [InlineData("another program that can open it", null, "Other", "Other", "text")]
    [InlineData("two programs and no choice", "Tool", "Other", Extension, "text")]
    [InlineData("a kind Windows does not heed", "Tool", null, "Tool", "image")]
    public async Task KeysOfAType_AreThoseWindowsTakes_InItsOrder(string what, string? program, string? other, string expected, string kind)
    {
        // Arrange
        var type = Class(Extension);
        _registry.Write(type, ("PerceivedType", kind, RegistryValueKind.String));
        if (program is not null)
            _registry.Write(type, ("", program, RegistryValueKind.String));
        if (other is not null)
            _registry.Write(type.Child("OpenWithProgids"), (other, "", RegistryValueKind.String));

        // Act
        var (found, foundKind, lines) = await OpenedMenu.OfFileAsync(_registry, _file);
        var menu = Read(new SeenTypes(found, foundKind));

        // Assert
        string[] shown = [.. expected == Extension ? [Extension, "Unknown"] : new[] { expected }, $@"SystemFileAssociations\{Extension}", .. kind is "text" ? [@"SystemFileAssociations\text"] : Array.Empty<string>()];
        lines.Where(line => line.StartsWith("of ", StringComparison.Ordinal)).Select(line => line[3..].TrimEnd('*')).Should().Equal([.. shown, "all files"], what);
        menu.Keys.Select(key => key.Place.ClassKey).Should().Equal(shown, what);
        menu.Items.Select(item => item.Name).Should().Equal(shown.Select(place => $"of {place}"), what);
    }

    /// <summary>A program that keeps the class of an older version beside its own names the newer one there.</summary>
    [Theory]
    [InlineData("the current one", "Other", "Other")]
    [InlineData("one without commands", "Empty", "Tool")]
    [InlineData("one that is not there", "Gone", "Tool")]
    [InlineData("one that names another", "Older", "Older")]
    public async Task CommandsOfAClass_AreThoseOfTheVersionItNames(string what, string current, string expected)
    {
        // Arrange
        _registry.Write(Class(Extension), ("", "Tool", RegistryValueKind.String));
        _registry.Write(Class(@"Tool\CurVer"), ("", current, RegistryValueKind.String));
        _registry.Write(Class("Empty"), ("", "A class", RegistryValueKind.String));
        Command("Older", "of Older");
        _registry.Write(Class(@"Older\CurVer"), ("", "Other", RegistryValueKind.String));

        // Act
        var (found, kind, lines) = await OpenedMenu.OfFileAsync(_registry, _file);
        var menu = Read(new SeenTypes(found, kind));

        // Assert
        found.Should().Be("Tool", what);
        lines.Where(line => line.StartsWith("of ", StringComparison.Ordinal)).Should().Equal([$"of {expected}*", $@"of SystemFileAssociations\{Extension}", "of all files"], what);
        menu.Items.Select(item => (item.Name, item.Lock)).Should().Equal([($"of {expected}", ItemLock.OpensFiles), ($@"of SystemFileAssociations\{Extension}", null)], what);
    }

    [Theory]
    [InlineData("the first by name", "", "of Tool")]
    [InlineData("open", @"Tool\shell\open", "opens")]
    [InlineData("the one the class names", @"Tool\shell\zoom", "zooms")]
    public async Task CommandOfADoubleClick_IsTheOneWindowsMarks_AndCannotBeTurnedOff(string what, string command, string expected)
    {
        // Arrange
        _registry.Write(Class(Extension), ("", "Tool", RegistryValueKind.String));
        if (command.Length > 0)
        {
            _registry.Write(Class(command), ("", expected, RegistryValueKind.String));
            _registry.Write(Class(command).Child("command"), ("", "tool.exe", RegistryValueKind.String));
        }

        if (expected is "zooms")
            _registry.Write(Class(@"Tool\shell"), ("", "zoom", RegistryValueKind.String));

        // Act
        var (found, kind, lines) = await OpenedMenu.OfFileAsync(_registry, _file);
        var menu = Read(new SeenTypes(found, kind));

        // Assert
        lines.Should().Contain($"{expected}*", what);
        menu.Items.Where(item => item.Lock is ItemLock.OpensFiles).Select(item => item.Name).Should().Equal([expected], what);
    }

    public static MatrixTheoryData<string, string> MarksOfOpening => new(
        ["", "HideBasedOnVelocityId", "ShowBasedOnVelocityId", "HideBasedOnVelocityId=1", "CommandFlags", "LegacyDisable", "ProgrammaticAccessOnly", "NeverDefault", "Extended"],
        ["open! view", "add! open", "add open! view", "add! view", "open view! / view", "open view! zoom / view, zoom", "open view! / gone, view", "open! / open", "open! view / view, open", "add! view / add", "open / gone", "open! view! / view"]);

    [Theory]
    [MemberData(nameof(MarksOfOpening))]
    public async Task MarkedCommand_IsTheOneOfADoubleClick_OnlyWhereWindowsSaysSo(string mark, string commands)
    {
        // Arrange
        _registry.Write(Class(Extension), ("", "Made", RegistryValueKind.String));
        var parts = commands.Split(" / ");
        if (parts is [_, var named])
            _registry.Write(Class(@"Made\shell"), ("", named, RegistryValueKind.String));
        foreach (var command in parts[0].Split(' '))
        {
            var key = Class($@"Made\shell\{command.TrimEnd('!')}");
            _registry.Write(key, ("", command.TrimEnd('!'), RegistryValueKind.String));
            _registry.Write(key.Child("command"), ("", "tool.exe", RegistryValueKind.String));
            if (mark.Length > 0 && command.EndsWith('!'))
            {
                var (kind, value) = mark switch
                {
                    "HideBasedOnVelocityId" or "ShowBasedOnVelocityId" => (RegistryValueKind.DWord, (object)Marks.Feature),
                    "HideBasedOnVelocityId=1" => (RegistryValueKind.DWord, 1),
                    "CommandFlags" => (RegistryValueKind.DWord, 0x8),
                    _ => (RegistryValueKind.String, ""),
                };
                _registry.Write(key, (mark.Split('=')[0], value, kind));
            }
        }

        // Act
        var (found, foundKind, lines) = await OpenedMenu.OfFileAsync(_registry, _file);
        var opening = Read(new SeenTypes(found, foundKind)).Items.Where(item => item.Lock is ItemLock.OpensFiles).Select(item => item.Name).ToList();

        // Assert
        var expected = lines.Find(line => line.EndsWith('*'))!.TrimEnd('*');
        opening.Should().Contain(expected);
        opening.Where(name => name is not "open").Should().BeSubsetOf([expected], "a command of that name is never switched, and no other is locked");
    }

    /// <summary>What opens the disk images of Windows is made by a class, and Windows asks that one whether it is there. A mark that it passes over then leaves the command what it was, and
    /// without its class the command is still the one, but does nothing.</summary>
    [Theory]
    [InlineData("", "")]
    [InlineData("", "by feature")]
    [InlineData("", "CommandFlags")]
    [InlineData("", "LegacyDisable")]
    [InlineData("", "ProgrammaticAccessOnly")]
    [InlineData("-", "")]
    [InlineData("-", "by feature")]
    public async Task MarkedCommandOfAClass_LeavesADoubleClickToTheNext_OnlyWhereWindowsSaysSo(string dash, string mark)
    {
        // Arrange
        const string mount = "{9AB3B1C9-3225-4BB4-93B6-BFB3C0D93743}";
        _registry.Write(Class(Extension), ("", "Made", RegistryValueKind.String));
        _registry.Write(Class($@"CLSID\{mount}\InProcServer32"), ("", Path.Combine(Environment.SystemDirectory, "windows.storage.dll"), RegistryValueKind.String), ("ThreadingModel", "Both", RegistryValueKind.String));
        _registry.Write(Class(@"Made\shell\add"), ("", "add", RegistryValueKind.String), ("ExplorerCommandHandler", dash + mount, RegistryValueKind.String));
        if (mark.Length > 0)
            _registry.Write(Class(@"Made\shell\add"), mark switch { "by feature" => (Marks.OfFeature, Marks.Feature, RegistryValueKind.DWord), "CommandFlags" => (mark, 0x8, RegistryValueKind.DWord), _ => (mark, "", RegistryValueKind.String) });
        _registry.Write(Class(@"Made\shell\view"), ("", "view", RegistryValueKind.String));
        _registry.Write(Class(@"Made\shell\view\command"), ("", "tool.exe", RegistryValueKind.String));

        // Act
        var (found, kind, lines) = await OpenedMenu.OfFileAsync(_registry, _file);
        var opening = Read(new SeenTypes(found, kind)).Items.Where(item => item.Lock is ItemLock.OpensFiles).Select(item => item.Name);

        // Assert
        lines.Should().Contain(line => line.TrimEnd('*') == "view", "the class has made its command, and the rest of the menu is there");
        opening.Should().Equal(lines.Contains("view*") ? "view" : "add");
    }

    [Theory]
    [InlineData(Extension)]
    [InlineData("Tool")]
    [InlineData("Unknown")]
    public async Task OwnCommand_IsShown_ButNeverRunByADoubleClick(string place)
    {
        // Arrange
        _registry.Write(Class(Extension), ("", "Tool", RegistryValueKind.String));
        _registry.Write(new RegistryLocation(Hive.LocalMachine, "Software"));
        var draft = new CommandDraft(new CommandSettings { Name = "AAA", Line = new CommandLine("notepad.exe", "\"%V\"") });
        MenuPlace[] places = [place == Extension ? new FileType(Extension).OwnPlace : new MenuPlace(place)];

        // Act
        var plan = new CommandPlanner(_registry).Add(draft, places, Hive.LocalMachine, "WinContextMenuEditor.AAA");
        var isAllowed = MenuKeys.Allow(_registry, [.. plan.Writes.Cast<RegistryWrite>()]);
        new ChangeWriter(_registry).Write(plan.Writes);
        var (_, _, lines) = await OpenedMenu.OfFileAsync(_registry, _file);

        // Assert
        lines.Should().Contain(line => line.EndsWith('*')).Which.Should().NotStartWith("AAA");
        lines.Contains("AAA").Should().Be(place is not "Unknown", "a program opens these files");
        isAllowed.Should().BeTrue("the helper sees to it, too");
    }

    [Theory]
    [InlineData("a file", "")]
    [InlineData("a shortcut", "IsShortcut")]
    [InlineData("a command of the same name", @"shell\same")]
    [InlineData("a command of the same name that is off", @"shell\same", "ProgrammaticAccessOnly")]
    [InlineData("a command of the same name for Shift", @"shell\same", "Extended")]
    [InlineData("a command for printers", @"shell\printto")]
    public async Task MenuOfAFile_IsTheOneOfWindows(string what, string change, string mark = "")
    {
        // Arrange
        _registry.Write(Class(Extension), ("", "Tool", RegistryValueKind.String));
        Command("AllFilesystemObjects", "of all things");
        Command(@"*\shell\same", "of the same name", isKey: true);
        if (change.StartsWith("shell", StringComparison.Ordinal))
            Command($@"Tool\{change}", "of Tool itself", isKey: true);
        else if (change.Length > 0)
            _registry.Write(Class("Tool"), (change, "", RegistryValueKind.String));
        if (mark.Length > 0)
            _registry.Write(Class($@"Tool\{change}"), (mark, "", RegistryValueKind.String));

        // Act
        var (found, kind, lines) = await OpenedMenu.OfFileAsync(_registry, _file);
        var thing = new ClickedThings(new WindowsFiles(), new Shortcuts()).Look(_file);
        var menu = Menus.ReaderOf(_registry, types: new SeenTypes(found, kind)).Read(new CatalogScope(Clicked: thing)).Clicked!;

        // Assert
        var shown = menu.Items.Where(entry => entry is { CoveredBy: null, Item: ShellVerb { NeedsShift: false, State: MenuItemState.Enabled } }).Select(entry => entry.Item.Name).ToList();
        shown.Should().BeEquivalentTo(lines.Select(line => line.TrimEnd('*')).Where(line => line.StartsWith("of ", StringComparison.Ordinal)), what);
        shown.Should().Contain("of all things").And.HaveCountGreaterThan(1);
    }

    [Theory]
    [InlineData(false, ClickedKind.File, $@"of {Extension}, of Unknown, of SystemFileAssociations\{Extension}, of all files")]
    [InlineData(true, ClickedKind.Folder, "of folders")]
    public void MenuOfARealShortcut_HasItsOwnCommands_AndThoseOfWhatItLeadsTo(bool isToFolder, ClickedKind kind, string expected)
    {
        // Arrange
        var (shortcut, target) = (Path.Combine(_folder, "Tool.lnk"), isToFolder ? _folder : _file);
        File.WriteAllBytes(shortcut, new Shortcuts().Write(new ShortcutTarget(target, "", ""), old: null, isForWinX: false));
        _registry.Write(Class("lnkfile"), ("IsShortcut", "", RegistryValueKind.String));
        Command("lnkfile", "of shortcuts");
        Command("Directory", "of folders");

        // Act
        var thing = new ClickedThings(new WindowsFiles(), new Shortcuts()).Look(shortcut)!;
        var menu = Menus.ReaderOf(_registry).Read(new CatalogScope(Clicked: thing)).Clicked!;

        // Assert
        (thing.LeadsTo!.Kind, thing.LeadsTo.IsGuessed).Should().Be((kind, false));
        thing.LeadsTo.Path.Should().BeEquivalentTo(target);
        menu.Items.Select(entry => entry.Item.Name).Should().Equal("of shortcuts");
        menu.OfTarget.Select(entry => entry.Item.Name).Should().Equal(expected.Split(", "));
    }

    [Fact]
    public void TypesOfThisComputer_AreReadWithTheirProgramAndKind()
    {
        // Arrange
        var types = new FileTypes();
        var reader = Menus.ReaderOf(new WindowsRegistry(), new UserPackages(), types);

        // Act
        var catalog = reader.Read(new CatalogScope(new FileType(".jpg"), HasAllTypes: true));

        // Assert
        types.KindOf(".jpg").Should().Be("image");
        types.KindOf(Extension).Should().BeNull();
        types.ClassOf(Extension).Should().BeNull();
        types.ClassOf(".exe").Should().Be("exefile");
        catalog.Extensions.Should().Contain(".txt").And.OnlyHaveUniqueItems();
        catalog.Type!.Keys.Select(key => key.Place.ClassKey).Should().ContainInOrder(@"SystemFileAssociations\.jpg", @"SystemFileAssociations\image");
        catalog.ItemsOfTypes.Select(item => item.Id).Should().OnlyHaveUniqueItems();
        catalog.ItemsOfTypes.OfType<ShellVerb>().Where(verb => verb.Key.Name is "open" && verb.Place.ClassKey is "exefile").Should().ContainSingle().Which.Lock.Should().Be(ItemLock.OpensFiles);
        catalog.ItemsOfTypes.Where(item => item.NeedsAdministrator && item.Lock is null).Should().AllSatisfy(item => MenuKeys.HoldsCommandsOf(item.Places[0]).Should().BeTrue());
    }

    private void Command(string place, string text)
    {
        var verb = Class($@"{place}\shell\act");
        // Keys of the same name would be one item.
        verb = verb.Parent!.Child($"act{place.Length}");
        _registry.Write(verb, ("", text, RegistryValueKind.String));
        _registry.Write(verb.Child("command"), ("", "tool.exe", RegistryValueKind.String));
    }

    private void Command(string key, string text, bool isKey)
    {
        var verb = Class(isKey ? key : $@"{key}\shell\act");
        _registry.Write(verb, ("", text, RegistryValueKind.String));
        _registry.Write(verb.Child("command"), ("", "tool.exe", RegistryValueKind.String));
    }

    private FileTypeMenu Read(IFileTypes types) =>
        Menus.ReaderOf(_registry, types: types).Read(new CatalogScope(new FileType(Extension))).Type!;

    private static RegistryLocation Class(string path) => new(Hive.LocalMachine, $@"{RegistryLocation.Classes}\{path}");

    /// <summary>What Windows found in the process that has the classes of the test.</summary>
    private sealed class SeenTypes(string program, string kind) : IFileTypes
    {
        public string? ClassOf(string extension) => program.Length > 0 ? program : null;

        public string? KindOf(string extension) => kind.Length > 0 ? kind : null;
    }
}
