using AwesomeAssertions;

using Microsoft.Win32;

using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.Infrastructure.Windows.Copies;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Copies;

/// <summary>A copy of one user, restored for a user who has never signed in to Windows.</summary>
public sealed class CleanProfileTests : IDisposable
{
    private const string ToolClass = "{ABCDEF01-2222-3333-4444-555555555555}";

    private static readonly string Notepad = Path.Combine(Environment.SystemDirectory, "notepad.exe");
    private static readonly RegistryLocation Everything = new(Hive.LocalMachine, RegistryLocation.Classes);

    private readonly TemporaryRegistry _registry = new();
    private readonly string _root = Directory.CreateTempSubdirectory("WinContextMenuEditor.Tests.").FullName;
    private readonly MenuFiles _files;

    public CleanProfileTests()
    {
        _files = NewProfile.FilesIn(Path.Combine(_root, "Menus"));

        // What programs have for all users.
        Command(Hive.LocalMachine, @"*\shell\Tool", "Tool");
        Command(Hive.LocalMachine, @"txtfile\shell\open", "Open");
        Command(Hive.LocalMachine, @"txtfile\shell\print", "Print");
        Command(Hive.LocalMachine, @"Folder\shell\open", "Open");
        _registry.Write(Class(Hive.LocalMachine, @"Directory\shell"), ("", "none", RegistryValueKind.String));
        _registry.Write(Class(Hive.LocalMachine, @"Directory\shellex\ContextMenuHandlers\Extension"), ("", ToolClass, RegistryValueKind.String));
        _registry.Write(Class(Hive.LocalMachine, $@"CLSID\{ToolClass}\InprocServer32"), ("", Path.Combine(Environment.SystemDirectory, "shell32.dll"), RegistryValueKind.String));
        foreach (var extension in new[] { ".txt", ".waa" })
        {
            _registry.Write(Class(Hive.LocalMachine, extension), ("", extension is ".txt" ? "txtfile" : "Waa", RegistryValueKind.String));
            _registry.Write(Class(Hive.LocalMachine, $@"{extension}\ShellNew"), ("NullFile", "", RegistryValueKind.String));
        }

        _registry.Write(Class(Hive.LocalMachine, "txtfile"), ("", "Text", RegistryValueKind.String));
        _registry.Write(Class(Hive.LocalMachine, "Waa"), ("", "A type", RegistryValueKind.String));
        _registry.Write(new RegistryLocation(Hive.CurrentUser, RegistryLocation.Classes));
        MakeListOfNew(_registry);
        ChangeMenus();
    }

    public void Dispose()
    {
        _registry.Dispose();
        NewProfile.Delete(_root);
    }

    [Fact]
    public void Copy_GivesTheCleanProfileTheSameMenus_AndIsUndoneToTheByte()
    {
        if (!NewProfile.CanBeMade)
            return;

        // Arrange
        using var profile = new NewProfile(_registry);
        var untouched = profile.Snapshot;
        var log = new ChangeLogFolder(Path.Combine(_root, "history"));
        var runner = RunnerOf(profile, log);
        var copy = ReadBack(CopyOf(_registry, _files));

        // Act
        var before = ComparerOf(profile, profile.Files).Compare(copy, isOwn: true);
        var change = runner.Make(ComparerOf(profile, profile.Files).Plan(before, Picked(before), "copy"));
        var after = ComparerOf(profile, profile.Files).Compare(copy, isOwn: true);

        // "New" was not opened yet, so Windows has no list whose order could be kept.
        var restored = profile.Snapshot;
        MakeListOfNew(profile);
        var order = ComparerOf(profile, profile.Files).Compare(copy, isOwn: true);
        runner.Make(ComparerOf(profile, profile.Files).Plan(order, Picked(order), "copy"));

        // Assert
        after.Differences.Select(difference => (difference.Id, difference.CanBeRestored)).Should().Equal(("OrderOfNew", false));
        order.Differences.Select(difference => (difference.Id, difference.CanBeRestored)).Should().Equal(("OrderOfNew", true));
        Describe(profile, profile.Files).Should().Be(Describe(_registry, _files));
        profile.DeleteTree(NewFileOrder.Key.Parent!.Parent!);
        profile.Snapshot.Should().Be(restored);

        runner.Run(runner.Plan(log.Read().Changes.Single(made => made.Id == change.Id))).State.Should().Be(ChangeState.Undone);
        profile.Snapshot.Should().Be(untouched);
    }

    [Fact]
    public void Restoring_ThatFailsAtAnyStep_LeavesTheProfileUntouched()
    {
        if (!NewProfile.CanBeMade)
            return;

        // Arrange
        using var profile = new NewProfile(_registry);
        var untouched = profile.Snapshot;
        var comparison = ComparerOf(profile, profile.Files).Compare(CopyOf(_registry, _files), isOwn: true);
        var plan = ComparerOf(profile, profile.Files).Plan(comparison, Picked(comparison), "copy");
        var runner = RunnerOf(profile, new ChangeLogFolder(Path.Combine(_root, "history")));
        var steps = plan.Writes.Count(write => write is RegistryWrite);

        // Act
        for (var step = 0; step < steps; step++)
        {
            profile.FailsAfter = profile.ChangeCount + step;
            var restore = () => runner.Make(plan);

            // Assert
            restore.Should().Throw<UnauthorizedAccessException>("step {0} fails", step);
            profile.Snapshot.Should().Be(untouched, "step {0} failed", step);
        }

        steps.Should().BeGreaterThan(20);
    }

    [Fact]
    public void LockOfTheOrder_IsRestoredInARealKey()
    {
        // Arrange
        var copy = CopyOf(_registry, _files);
        Make(planner => planner.NewFiles.KeepOrder(isKept: false));
        Make(planner => planner.TurnOff([New(".txt")], "Text"));
        var before = _registry.Snapshot;
        var comparison = ComparerOf(_registry, _files).Compare(copy, isOwn: true);
        var writer = new ChangeWriter(_registry, _files);

        // Act
        var writes = ComparerOf(_registry, _files).Plan(comparison, Picked(comparison), "copy").Writes;
        writer.Write(writes);

        // Assert
        NewFileOrder.Read(_registry).Should().BeEquivalentTo(new NewFileOrder([".waa", ".txt", ".wcmetest"], IsKept: true));
        ((Action)(() => _registry.SetValue(NewFileOrder.Key, "Classes", RegistryValue.OfTexts([])))).Should().Throw<UnauthorizedAccessException>();
        writer.Write(writes.Reversed);
        _registry.Snapshot.Should().Be(before);
    }

    /// <summary>What the user of the copy has done to the menus.</summary>
    private void ChangeMenus()
    {
        Command(Hive.CurrentUser, @"*\shell\Mine", "Mine");
        var draft = new CommandDraft(new CommandSettings { Name = "Мої &файли", Line = new CommandLine(Notepad, $@"""{Path.Combine(ThisComputer.Profile, "нотатки.txt")}"" ""%V""") });
        Make(planner => planner.Commands.Add(draft, [MenuPlace.AllFiles, MenuPlace.Directory], Hive.CurrentUser, "WinContextMenuEditor.Mine", CommandMenus.Both));
        Make(planner => planner.TurnOff([Item("Extension")], "Extension"));
        Make(planner => planner.TurnOff([Item("Mine")], "Mine"));
        Make(planner => planner.NewFiles.Add(new NewFileSettings(".wcmetest", "Мій тип", "", new NewFileTemplate(NewFileContent.Text, "привіт"), IsAboveLine: true), new FileTypes(), nameNow: null));
        Make(planner => planner.NewFiles.Edit(New(".txt"), NewFileSettings.Of(New(".txt")) with { Name = "Renamed" }));
        Make(planner => planner.NewFiles.Move(New(".waa"), -1));
        Make(planner => planner.SendTo.Add(new ShortcutSettings("Блокнот", Notepad, "--a", "")));
        Make(planner => planner.TurnOff([_catalog.Items.OfType<SendToItem>().First(item => item.File.Name.EndsWith(".DeskLink", StringComparison.OrdinalIgnoreCase))], "Desktop"));
        Make(planner => planner.WinX.Add(new ShortcutSettings("Мій пункт", Notepad, "", ""), "Group2"));
        Make(planner => planner.TurnOff([WinX("Run")], "Run"));
        Make(planner => planner.WinX.Move(WinX("Search"), 1));
        Make(planner => planner.OpenWith.Add(Notepad, "Notepad"));
        Make(_ => new FirstMenu(_registry).Open(MenuKind.Classic));
    }

    private MenuCatalog _catalog = null!;

    private void Make(Func<ChangePlanner, ChangePlan> plan)
    {
        _catalog = Menus.ReaderOf(_registry, files: _files).Read();
        var writes = plan(Menus.PlannerOf(_registry, _catalog, _files)).Writes;
        writes.Should().NotBeEmpty();
        new ChangeWriter(_registry, _files).Write(writes);
    }

    private MenuItem Item(string key) => _catalog.Items.First(item => item.RegisteredIn?.Name == key);

    private NewFileItem New(string extension) => _catalog.Items.OfType<NewFileItem>().Single(item => item.Extension == extension);

    private WinXItem WinX(string label) => _catalog.Items.OfType<WinXItem>().Single(item => item.Label == label);

    private static ChangeRunner RunnerOf(NewProfile profile, ChangeLogFolder log)
    {
        var writer = new ChangeWriter(profile, profile.Files);
        return new ChangeRunner(profile, profile.Files, writer, writer, log, TimeProvider.System);
    }

    private static List<CopyDifference> Picked(CopyComparison comparison) => [.. comparison.Differences.Where(difference => difference.CanBeRestored && difference.Kind is not DifferenceKind.New)];

    private static CopyComparer ComparerOf(IRegistry registry, IMenuFiles files) => new(registry, files, new Shortcuts(), new FileTypes(), Menus.ReaderOf(registry, files: files), new AppMenuSettings(registry, new WindowsFiles()), ThisComputer.Profile);

    private static MenuCopy CopyOf(IRegistry registry, IMenuFiles files)
    {
        var made = new CopyMaker(registry, files, new Shortcuts(), new AppMenuSettings(registry, new WindowsFiles()), ThisComputer.Profile).Make(Menus.ReaderOf(registry, files: files).Read(new CatalogScope(HasAllTypes: true)), ThisComputer.Origin(TimeProvider.System));
        made.LeftOut.Should().BeEmpty();
        return made.Copy;
    }

    /// <summary>The copy as it comes out of a file.</summary>
    private MenuCopy ReadBack(MenuCopy copy)
    {
        var file = Path.Combine(_root, "menus.wcmecopy");
        MenuCopyFile.Write(file, copy);
        var opened = MenuCopyFile.Read(file);
        opened.IsOwn.Should().BeTrue();
        File.ReadAllText(file).Should().NotContain(ThisComputer.Profile.Replace(@"\", @"\\", StringComparison.Ordinal), "nobody else has to know the name of the user");
        return opened.Copy;
    }

    /// <summary>Every item in every menu with its state and what it starts, and the settings of the menus.</summary>
    private static string Describe(IRegistry registry, IMenuFiles files)
    {
        var catalog = Menus.ReaderOf(registry, files: files).Read(new CatalogScope(HasAllTypes: true));
        return string.Join('\n', catalog.AllItems.Select(item => $"{item.Id} | {item.Name} | {item.State} | {(item as IKeyedCommand)?.Command} {(item as FileItem)?.Target} {(item as FileItem)?.Arguments} {(item as NewFileItem)?.Template} {(item as OpenWithItem)?.Command}")
            .Concat([$"first {new FirstMenu(registry).Current}", $"order {string.Join(' ', catalog.NewFiles.Extensions)} {catalog.NewFiles.IsKept}"]));
    }

    private void Command(Hive hive, string key, string name)
    {
        _registry.Write(Class(hive, key), ("", name, RegistryValueKind.String));
        _registry.Write(Class(hive, $@"{key}\command"), ("", $"\"{Notepad}\" \"%1\"", RegistryValueKind.String));
    }

    private static void MakeListOfNew(IRegistryEditor registry)
    {
        var writes = new List<ChangeWrite>();
        for (var key = NewFileOrder.Key; registry.Read(key) is null && key.Parent is not null; key = key.Parent)
            writes.Insert(0, new KeyWrite(key, null, RegistryTree.Empty));
        writes.Add(new ValueWrite(NewFileOrder.Key, "Classes", null, RegistryValue.OfTexts([".txt", ".waa"])));
        new ChangeWriter(registry).Write(writes);
    }

    private static RegistryLocation Class(Hive hive, string path) => Everything.In(hive).Child(path);
}
