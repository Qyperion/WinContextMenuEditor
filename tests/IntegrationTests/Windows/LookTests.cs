using AwesomeAssertions;

using Microsoft.Win32;

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.Infrastructure.Windows.Com;
using WinContextMenuEditor.Infrastructure.Windows.Looks;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>What extensions of Windows itself add to the menus, asked in a process of their own as the app does it.</summary>
public sealed partial class LookTests : IDisposable
{
    private static readonly Guid New = new("D969A300-E7FF-11D0-A93B-00A0C90F2719");
    private static readonly Guid SendTo = new("7BA4C740-9E81-11CF-99D3-00AA004AE837");
    private static readonly Guid Sharing = new("F81E9010-6EA4-11CE-A7FF-00AA003CA9F6");
    private static readonly Guid Nobody = new("6B2C1F7E-0C55-4B0B-9A0E-0D3C8C5C1A11");

    /// <summary>What Windows puts beside a picture: "Rotate right" and "Rotate left".</summary>
    private static readonly Guid Pictures = new("FFE2A43C-56B9-4BF5-9A79-CC6D4285608A");

    private static readonly TimeSpan Long = TimeSpan.FromSeconds(60);

    private readonly string _root = Directory.CreateTempSubdirectory("WinContextMenuEditor.Tests.").FullName;

    private string TextFile
    {
        get
        {
            var path = Path.Combine(_root, "Мій файл.txt");
            File.WriteAllText(path, "x");
            return path;
        }
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task SubmenuForNewFiles_IsReadWithItsEntries()
    {
        // Act
        var look = await LookAsync(New, MenuPlace.DirectoryBackground, _root);

        // Assert
        look.Outcome.Should().Be(LookOutcome.Answered);
        look.Time!.First.Should().BePositive();
        var line = look.Answer!.Lines.Should().ContainSingle().Which;
        line.Text.Should().NotBeEmpty();
        line.Entries.Where(entry => !entry.IsSeparator).Should().NotBeEmpty("it is filled when it opens").And.AllSatisfy(entry => entry.Text.Should().NotBeEmpty().And.NotContain("&"));
        line.Entries.Should().Contain(entry => entry.Icon != null);
        Directory.EnumerateFileSystemEntries(_root).Should().BeEmpty("nothing is chosen");
    }

    [Fact]
    public async Task SubmenuThatIsFilledLate_IsWaitedFor()
    {
        // Act
        var look = await LookAsync(SendTo, MenuPlace.AllObjects, TextFile);

        // Assert
        look.Outcome.Should().Be(LookOutcome.Answered);
        var entries = look.Answer!.Lines.Should().ContainSingle().Which.Entries;
        entries.Should().NotBeEmpty().And.AllSatisfy(entry => entry.Text.Should().NotBeEmpty("a line without a text only holds the place"));
    }

    [Fact]
    public async Task ClassNobodyHasRegistered_CannotBeLoaded()
    {
        // Act
        var looks = new[] { await LookAsync(Nobody, MenuPlace.AllFiles, TextFile), await LookAsync(Nobody, MenuPlace.AllFiles, TextFile, LookedCode.Command) };

        // Assert
        looks.Should().AllSatisfy(look =>
        {
            look.Outcome.Should().Be(LookOutcome.NotLoaded);
            look.Answer!.Error.Should().NotBeEmpty();
        });
    }

    [Fact]
    public async Task ThingThatIsGone_IsTold()
    {
        // Act and assert
        (await LookAsync(SendTo, MenuPlace.AllObjects, Path.Combine(_root, "gone.txt"))).Should().Be(new Look(LookOutcome.NothingThere, Answer: null));
    }

    [Fact]
    public async Task ProgramThatSaysNothing_IsEnded_AndOneThatEndsHasCrashed()
    {
        // Arrange
        var request = new LookRequest(New, LookedCode.Extension, MenuPlace.DirectoryBackground, _root);
        var system = Environment.SystemDirectory;

        // Act
        var clock = Stopwatch.StartNew();
        var silent = await new LookRunner(new LookPrograms(Path.Combine(system, "cmd.exe")), TimeSpan.FromSeconds(1)).LookAsync(request, Cancellation); // it waits for what somebody types
        var ended = await new LookRunner(new LookPrograms(Path.Combine(system, "where.exe")), Long).LookAsync(request, Cancellation);
        var missing = () => new LookRunner(new LookPrograms(Path.Combine(_root, "none.exe")), Long).LookAsync(request, Cancellation);
        var emulated = await new LookRunner(new LookPrograms(Path.Combine(_root, "none.exe"), Path.Combine(system, "where.exe")), Long).LookAsync(request with { IsEmulated = true }, Cancellation);

        // Assert
        silent.Outcome.Should().Be(LookOutcome.TimedOut);
        ended.Should().Be(new Look(LookOutcome.Crashed, Answer: null));
        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(30));
        await missing.Should().ThrowAsync<IOException>();
        emulated.Should().Be(ended, "that is what the other program is for");
    }

    [Fact]
    public async Task Process_EndsWithTheWindowThatStartedIt()
    {
        // Arrange
        var info = new ProcessStartInfo(OpenedMenu.Program) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true };
        foreach (var argument in new LookRequest(SendTo, LookedCode.Extension, MenuPlace.AllObjects, TextFile).Arguments)
            info.ArgumentList.Add(argument);

        // Act
        using var process = Process.Start(info)!;
        process.StandardInput.Close();
        await process.WaitForExitAsync(Cancellation).WaitAsync(Long, Cancellation);

        // Assert
        process.ExitCode.Should().Be(1);
        (await process.StandardOutput.ReadToEndAsync(Cancellation)).Should().BeEmpty("it ends before it has asked");
    }

    [Fact]
    public async Task CommandsOfAPackage_AreReadWithTheirSubmenu()
    {
        // Arrange
        using var registry = new TemporaryRegistry();
        registry.Write(new RegistryLocation(Hive.CurrentUser, @"Software\Classes"));
        Add("Перша && єдина", MenuPlace.AllFiles, @"%SystemRoot%\System32\shell32.dll,-4");
        Add("One", MenuPlace.DirectoryBackground);
        Add("Two", MenuPlace.DirectoryBackground);

        // Act
        var (ofFile, ofSpace, ofFolder) = (await OpenedMenu.LookAsync(registry, MenuPlace.AllFiles, TextFile), await OpenedMenu.LookAsync(registry, MenuPlace.DirectoryBackground, _root), await OpenedMenu.LookAsync(registry, MenuPlace.Directory, _root));

        // Assert
        var single = ofFile!.Lines.Should().ContainSingle().Which;
        (single.Text, single.Entries.Count).Should().Be(("Перша & єдина", 0));
        single.Icon!.Bgra.Should().Contain(value => value != 0);
        ofSpace!.Lines.Should().ContainSingle().Which.Entries.Select(entry => entry.Text).Should().BeEquivalentTo("One", "Two");
        ofFolder!.Lines.Should().BeEmpty();

        void Add(string name, MenuPlace place, string icon = "")
        {
            var draft = new CommandDraft(new CommandSettings { Name = name, Line = new CommandLine("cmd.exe", ""), Icon = icon });
            new ChangeWriter(registry).Write(new CommandPlanner(registry).Add(draft, [place], Hive.CurrentUser, CommandPlanner.NewKeyName(draft), CommandMenus.Modern).Writes);
        }
    }

    [Fact]
    public void Extension_IsAskedTheWayWindowsAsksIt()
    {
        // Arrange
        var (file, drive, places) = (TextFile, Path.GetPathRoot(Environment.SystemDirectory)!, 0);
        using var desktop = Samples().Make(new LookSample(LookSampleKind.Desktop))!;

        foreach (var (place, path) in new[] { (MenuPlace.AllFiles, file), (MenuPlace.Directory, _root), (MenuPlace.Drive, drive), (MenuPlace.DirectoryBackground, _root), (MenuPlace.DirectoryBackground, desktop.Path) })
        {
            // Act
            List<string> byWindows = [], byTheApp = [];
            Apartment.Run(() =>
            {
                byWindows = StandInExtension.Of(Sharing, () => OpenMenuOfWindows(place, path == desktop.Path ? null : path));
                byTheApp = StandInExtension.Of(Sharing, () =>
                {
                    Marshal.ThrowExceptionForHR(ComCalls.Create(Sharing, out var extension));
                    AskedExtension.Ask(extension, ClickedItem.Find(place, path, isClassic: true)!, Stopwatch.StartNew(), read: null);
                    Marshal.Release(extension);
                });
            });

            // Not every edition of Windows has it for each of the places.
            if (byWindows.Count == 0)
                continue;

            // Assert
            places++;
            byTheApp.Should().Equal([.. byWindows.Take(byWindows.IndexOf("items") + 1), "site is gone"], $"{place.ClassKey} at {path}");
        }

        places.Should().BePositive();
    }

    [Fact]
    public void ClassThatGivesACommandItsText_IsAskedTheWayWindowsAsksIt()
    {
        // Arrange
        const string verb = "cmd"; // Every Windows has it for folders, and the key of this name is given to the class.
        using var registry = new TemporaryRegistry();
        registry.Write(new RegistryLocation(Hive.CurrentUser, $@"{RegistryLocation.Classes}\Directory\shell\{verb}"), ("ExplorerCommandHandler", $"{Sharing:B}", RegistryValueKind.String));
        IReadOnlyList<LookedLine> lines = [];
        List<string> byWindows = [], byTheApp = [];
        var shown = "";

        // Act
        Apartment.Run(() =>
        {
            byWindows = StandInCommand.Of(Sharing, () => shown = ClassicMenu.Read(registry, _root, MenuPlace.Directory));
            byTheApp = StandInCommand.Of(Sharing, () =>
            {
                Marshal.ThrowExceptionForHR(ComCalls.Create(Sharing, out var command));
                AskedCommand.Ask(command, ClickedItem.Find(MenuPlace.Directory, _root, isClassic: true)!, verb, Stopwatch.StartNew(), (_, found) => lines = found);
                Marshal.Release(command);
            });
        });

        // Assert
        shown.Should().Be(StandInCommand.Text);
        lines.Should().ContainSingle().Which.Text.Should().Be(StandInCommand.Text);
        byWindows[0].Should().StartWith("site", "this menu knows of no type, so what its site tells is seen elsewhere");
        byTheApp.Skip(1).Should().Equal([.. byWindows.Skip(1).TakeWhile(asked => asked != "entries"), "entries", "site is gone"]);
    }

    [Fact]
    public async Task ItemsThatDependOnTheType_AreThoseOfTheRealMenu()
    {
        // Arrange
        var picture = Path.Combine(_root, "picture.png");
        await File.WriteAllTextAsync(picture, "x", Cancellation);
        IReadOnlyList<LookedLine> ofWindows = [];
        Apartment.Run(() => ofWindows = OpenMenuOfWindows(MenuPlace.AllFiles, picture));

        // Act
        var look = await LookAsync(Pictures, new MenuPlace(@"SystemFileAssociations\.png"), picture);

        // Assert
        if (look.Outcome is LookOutcome.NotLoaded)
            return; // Not every edition of Windows has it.

        look.Answer!.AddsNothing.Should().BeFalse();
        ofWindows.Select(line => line.Text).Should().Contain(look.Answer.Lines.Where(line => !line.IsSeparator).Select(line => line.Text));
    }

    [Fact]
    public async Task WhatTheOtherCodeWrites_IsNotTakenForTheAnswer_AndAProgramItStartsKeepsNobodyWaiting()
    {
        // Arrange
        using var process = Process.Start(new ProcessStartInfo(OpenedMenu.Program, "--noise") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true })!;
        var clock = Stopwatch.StartNew();

        // Act
        var output = await process.StandardOutput.ReadToEndAsync(Cancellation);

        // Assert
        LookAnswer.Parse(output).Should().NotBeNull($"it is all there is: {output}");
        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(15), "the program it has started is there for 19 more seconds");
    }

    [Fact]
    public void ManySubmenusThatStayEmpty_KeepTheAnswerFromNobody()
    {
        // Arrange
        List<IReadOnlyList<LookedLine>> answers = [];
        var file = TextFile;
        var clock = new Stopwatch();
        var first = TimeSpan.Zero;

        // Act
        Apartment.Run(() =>
        {
            Marshal.ThrowExceptionForHR(ComCalls.Give(new ManySubmenus(), ComCalls.Unknown, out var extension));
            var clicked = ClickedItem.Find(MenuPlace.AllFiles, file, isClassic: true)!;
            clock.Start();
            AskedExtension.Ask(extension, clicked, clock, (_, lines) =>
            {
                if (answers.Count == 0)
                    first = clock.Elapsed;
                answers.Add(lines);
            });
            Marshal.Release(extension);
        });

        // Assert
        first.Should().BeLessThan(TimeSpan.FromSeconds(1), "the menu does not wait for them either");
        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(6), "the window gives up after ten");
        answers.Should().HaveCount(2).And.AllSatisfy(lines => lines.Should().HaveCount(ManySubmenus.Count));
        answers[^1].Should().AllSatisfy(line => line.Entries.Should().ContainSingle().Which.IsGray.Should().BeTrue());
    }

    [Fact]
    public void SamplesThatWereLeftBehind_AreDeletedByTheNext_ButNotThoseInUse()
    {
        // Arrange
        using var ofAnotherWindow = Samples().Make(LookSample.Text)!;
        var forgotten = Directory.CreateDirectory(Path.Combine(_root, "WinContextMenuEditor.Look.forgotten"));
        File.WriteAllText(Path.Combine(forgotten.FullName, "Sample.txt"), "x");
        forgotten.CreationTimeUtc = DateTime.UtcNow - TimeSpan.FromMinutes(11);

        // Act
        using var sample = Samples().Make(LookSample.Text)!;

        // Assert
        Directory.Exists(forgotten.FullName).Should().BeFalse();
        File.Exists(ofAnotherWindow.Path).Should().BeTrue();
    }

    [Fact]
    public void SampleIsMade_WhereNobodyMayListFiles_AndAMissingRightIsAFailureOfTheDisk()
    {
        // Arrange
        var (wasMade, failure) = (false, (Exception?)null);
        using var token = LesserToken.OfThisUser(LesserToken.MediumIntegrity); // An administrator may have the right to list everything.

        // Act
        using (new ClosedFolder(Directory.CreateDirectory(Path.Combine(_root, "Libraries"))))
            WindowsIdentity.RunImpersonated(token, () => failure = Record.Exception(() => Samples().Make(new LookSample(LookSampleKind.Library))));
        using (new ClosedFolder(new DirectoryInfo(_root)))
        {
            WindowsIdentity.RunImpersonated(token, () =>
            {
                using var sample = Samples().Make(LookSample.Text)!;
                wasMade = File.Exists(sample.Path);
            });
        }

        // Assert
        wasMade.Should().BeTrue();
        failure.Should().BeAssignableTo<IOException>("the window expects nothing else");
    }

    [Fact]
    public void ExtensionThatLeadsElsewhere_OverwritesNothing()
    {
        // Arrange
        var file = Path.Combine(_root, "thesis.docx");
        File.WriteAllText(file, "precious");

        // Act
        var make = () => Samples().Make(new LookSample(LookSampleKind.File, ".x/../../thesis.docx"));

        // Assert
        make.Should().Throw<IOException>();
        File.ReadAllText(file).Should().Be("precious");
    }

    [Theory]
    [InlineData(LookSampleKind.File, ".txt")]
    [InlineData(LookSampleKind.File, "")]
    [InlineData(LookSampleKind.Shortcut, "")]
    [InlineData(LookSampleKind.Folder, "")]
    public void Sample_IsMadeForTheLook_AndNothingOfItStays(LookSampleKind kind, string extension)
    {
        // Act
        string path, folder;
        using (var thing = Samples().Make(new LookSample(kind, extension))!)
        {
            (path, folder) = (thing.Path, Path.GetDirectoryName(thing.Path)!);
            (kind is LookSampleKind.Folder ? Directory.Exists(path) : File.Exists(path)).Should().BeTrue();
        }

        // Assert
        Directory.Exists(folder).Should().BeFalse();
        Path.GetDirectoryName(folder).Should().Be(_root);
        Path.GetExtension(path).Should().Be(kind is LookSampleKind.Shortcut ? ".lnk" : extension);
    }

    [Theory]
    [InlineData(LookSampleKind.ThisPC, @"CLSID\{20D04FE0-3AEA-1069-A2D8-08002B30309D}")]
    [InlineData(LookSampleKind.RecycleBin, @"CLSID\{645FF040-5081-101B-9F08-00AA002F954E}")]
    [InlineData(LookSampleKind.Drive, "Drive")]
    [InlineData(LookSampleKind.Desktop, "DesktopBackground")]
    public void SampleThatIsNoFile_IsKnownToWindows(LookSampleKind kind, string place)
    {
        // Act
        using var thing = Samples().Make(new LookSample(kind))!;
        var isFound = false;
        Apartment.Run(() => isFound = ClickedItem.Find(new MenuPlace(place), thing.Path, isClassic: true) is not null);

        // Assert
        isFound.Should().BeTrue();
    }

    /// <summary>What a program is let loose on is nothing that anybody has: not this app, and no drive.</summary>
    [Theory]
    [InlineData(LookSampleKind.File, ".jpg", "Sample.jpg")]
    [InlineData(LookSampleKind.Folder, "", "Sample")]
    [InlineData(LookSampleKind.Shortcut, "", "Sample.lnk")]
    [InlineData(LookSampleKind.Program, "", "Sample.exe")]
    [InlineData(LookSampleKind.Drive, "", null)]
    [InlineData(LookSampleKind.Desktop, "", null)]
    [InlineData(LookSampleKind.Library, "", null)]
    [InlineData(LookSampleKind.RecycleBin, "", null)]
    public void SampleToSpare_IsMadeInAFolderOfItsOwn_AndGoneAfterwards(LookSampleKind kind, string extension, string? name)
    {
        // Act
        var made = Samples().MakeToSpare(new LookSample(kind, extension));
        var path = made?.Path;
        var isThere = Path.Exists(path);
        made?.Dispose();

        // Assert
        Path.GetFileName(path).Should().Be(name);
        isThere.Should().Be(name is not null);
        Path.Exists(path).Should().BeFalse();
        Directory.GetDirectories(_root).Should().BeEmpty();
    }

    private LookSamples Samples() => new(new Shortcuts(), _root, Path.Combine(_root, "Libraries"));

    private static Task<Look> LookAsync(Guid classId, MenuPlace place, string path, LookedCode code = LookedCode.Extension) =>
        new LookRunner(new LookPrograms(OpenedMenu.Program), Long).LookAsync(new LookRequest(classId, code, place, path), Cancellation);

    /// <summary>The menu as Explorer gets it from Windows. It is let go without being shown.</summary>
    /// <param name="path">Null for the desktop.</param>
    /// <returns>Its lines, those of the submenus left out.</returns>
    private static unsafe IReadOnlyList<LookedLine> OpenMenuOfWindows(MenuPlace place, string? path)
    {
        nint item = 0, menu;
        if (path is not null)
            Marshal.ThrowExceptionForHR(SHParseDisplayName(path, 0, out item, 0, out _));
        var menuId = typeof(IContextMenu).GUID;
        if (place.IsBackground)
        {
            Marshal.ThrowExceptionForHR(path is null ? SHGetDesktopFolder(out var folder) : SHBindToObject(0, item, 0, new Guid("000214E6-0000-0000-C000-000000000046"), out folder));
            Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, nint, Guid*, nint*, int>)(*(void***)folder)[8])(folder, 0, &menuId, &menu)); // IShellFolder::CreateViewObject
        }
        else
        {
            Marshal.ThrowExceptionForHR(SHBindToParent(item, new Guid("000214E6-0000-0000-C000-000000000046"), out var folder, out var child));
            Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, nint, uint, nint*, Guid*, nint, nint*, int>)(*(void***)folder)[10])(folder, 0, 1, &child, &menuId, 0, &menu)); // GetUIObjectOf
        }

        using var opened = new LookedMenu();
        return ComCalls.Take<IContextMenu, IReadOnlyList<LookedLine>>(menu, source =>
        {
            source.QueryContextMenu(opened.Handle, 0, 1, 0x7fff, 0);
            return opened.Read((_, _) => { });
        })!;
    }

    /// <summary>A folder of a test whose files nobody may list for a while.</summary>
    private sealed class ClosedFolder : IDisposable
    {
        private readonly DirectoryInfo _folder;
        private readonly FileSystemAccessRule _rule = new(WindowsIdentity.GetCurrent().User!, FileSystemRights.ListDirectory, AccessControlType.Deny);

        public ClosedFolder(DirectoryInfo folder)
        {
            _folder = folder;
            var security = folder.GetAccessControl();
            security.AddAccessRule(_rule);
            folder.SetAccessControl(security);
        }

        public void Dispose()
        {
            var security = _folder.GetAccessControl();
            security.RemoveAccessRule(_rule);
            _folder.SetAccessControl(security);
        }
    }

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHParseDisplayName(string name, nint context, out nint item, uint wanted, out uint attributes);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHGetDesktopFolder(out nint folder);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHBindToObject(nint parent, nint item, nint context, in Guid type, out nint found);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHBindToParent(nint item, in Guid type, out nint folder, out nint child);
}
