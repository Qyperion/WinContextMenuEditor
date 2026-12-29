using AwesomeAssertions;

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>What only the real registry and the real packages of a Windows can show. These change the computer, so they run only where somebody says that it is thrown away
/// afterwards, as in the CI: the variable names an extension that is there by its place and its key, such as <c>*\7-Zip</c>.</summary>
[Collection(nameof(AloneInTheProcess))]
public sealed partial class ThrowawayMachineTests : IDisposable
{
    private const string Variable = "WINCONTEXTMENUEDITOR_THROWAWAY";
    private const uint LocalServer = 0x4; // CLSCTX_LOCAL_SERVER
    private const uint AlsoOfUser = 0x4000000; // CLSCTX_ALLOW_LOWER_TRUST_REGISTRATION: with administrator rights Windows looks for no classes of the user otherwise

    private static readonly string? Extension = Environment.GetEnvironmentVariable(Variable);

    private readonly TemporaryFolder _folder = new();
    private readonly WindowsRegistry _registry = new();

    public void Dispose() => _folder.Dispose();

    /// <summary>On Windows for ARM64 most extensions are for x64 and come into the menu by way of another process, which has to keep to the same marks.</summary>
    [Fact]
    public async Task ExtensionOfAnotherApp_GoesFromTheRealMenu_WhicheverWayItIsTurnedOff()
    {
        // Arrange
        Assert.SkipWhen(string.IsNullOrEmpty(Extension), $"{Variable} is not set");
        var clicked = _folder.PathOf("clicked.txt");
        if (Extension!.StartsWith(@"Directory\", StringComparison.OrdinalIgnoreCase))
            Directory.CreateDirectory(clicked);
        else
            await File.WriteAllTextAsync(clicked, "x", TestContext.Current.CancellationToken);
        var runner = new ChangeRunner(_registry, Menus.NoFiles, new ChangeWriter(WindowsRegistryEditor.WithinRights), new ChangeWriter(WindowsRegistryEditor.WithinRights), new ChangeLogFolder(_folder.PathOf("history")), TimeProvider.System);
        var item = Find();
        TestContext.Current.TestOutputHelper!.WriteLine($"{item.Name}: {item.Owner.File}, {item.Fit}, Windows for {RuntimeInformation.OSArchitecture}");
        if (RuntimeInformation.OSArchitecture is Architecture.Arm64)
            item.Fit.Should().Be(LibraryFit.EmulatedX64, "it is about the extensions Explorer cannot load itself: name another one");
        var before = await OpenedMenu.OfThisComputerAsync(clicked);
        TestContext.Current.TestOutputHelper!.WriteLine($"The menu: {string.Join(" | ", before)}");

        foreach (var plan in new Func<ChangePlanner, ShellExtension, ChangePlan>[] { (planner, now) => planner.TurnOff([now], now.Name), (planner, now) => planner.Block(now, Hive.CurrentUser) })
        {
            // Act
            var catalog = Read();
            var change = runner.Make(plan(Menus.PlannerOf(_registry, catalog), Find()));
            string[] without;
            MenuItemState state;
            try
            {
                StopHosts(item);
                without = await OpenedMenu.OfThisComputerAsync(clicked);
                state = Find().State;
            }
            finally
            {
                runner.Run(runner.Plan(change));
            }

            StopHosts(item);
            var again = await OpenedMenu.OfThisComputerAsync(clicked);
            TestContext.Current.TestOutputHelper!.WriteLine($"{change.Kind} takes away: {string.Join(", ", before.Except(without))}");

            // Assert
            state.Should().Be(MenuItemState.Disabled);
            without.Should().NotBeEmpty().And.BeSubsetOf(before);
            before.Except(without).Should().NotBeEmpty("{0} has turned off {1}", change.Kind, item.Name);
            again.Should().Equal(before);
        }
    }

    /// <summary>Windows takes a package for another processor too, and shows nothing of it: only an answer of the library tells that it was the right one.</summary>
    [Fact]
    public void PackageForTheModernMenu_IsTakenByWindows_WhichRunsItsLibrary()
    {
        // Arrange
        Assert.SkipWhen(string.IsNullOrEmpty(Extension), $"{Variable} is not set");
        var brought = Path.Combine(AppContext.BaseDirectory, "ModernMenu");
        var package = new MenuPackage(brought, _folder.PathOf("package"));
        package.Read().Should().Be(MenuPackageState.NotRegistered, "what is there is not for a test to take away");

        // Each Windows takes a package for this one too.
        var other = Directory.CreateDirectory(_folder.PathOf("other")).FullName;
        foreach (var file in Directory.GetFiles(brought))
            File.Copy(file, Path.Combine(other, Path.GetFileName(file)));
        var manifest = Path.Combine(other, "AppxManifest.xml");
        var (own, emulated) = RuntimeInformation.OSArchitecture is Architecture.Arm64 ? ("arm64", "x64") : ("x64", "x86");
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace($"=\"{own}\"", $"=\"{emulated}\"", StringComparison.Ordinal));

        try
        {
            // Act
            new MenuPackage(other, _folder.PathOf("other package")).Register();
            var before = package.Read();
            package.Register();
            var after = package.Read();
            var result = 0;
            Apartment.Run(() =>
            {
                result = CoCreateInstance(OwnPackage.Class, 0, LocalServer | AlsoOfUser, typeof(Infrastructure.Windows.Com.IExplorerCommand).GUID, out var command);
                if (result >= 0)
                    Marshal.Release(command);
            });

            // Assert
            before.Should().Be(MenuPackageState.Stale, "the menu shows nothing of a package for another processor");
            after.Should().Be(MenuPackageState.Registered);
            Marshal.GetExceptionForHR(result).Should().BeNull();
        }
        finally
        {
            package.Remove();
        }
    }

    /// <summary>On Windows for ARM64 the process that loads the extension stays for some seconds, and keeps the list of blocked ones it has read, as Explorer does until it starts again.</summary>
    private static void StopHosts(ShellExtension item)
    {
        foreach (var host in item.Fit is LibraryFit.EmulatedX64 ? Process.GetProcessesByName("dllhost") : [])
        {
            try
            {
                host.Kill();
                host.WaitForExit();
            }
            catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
            {
                // It has ended by itself.
            }

            host.Dispose();
        }
    }

    private MenuCatalog Read() => Menus.ReaderOf(_registry, new UserPackages()).Read();

    private ShellExtension Find() =>
        Read().Items.OfType<ShellExtension>().Single(item => !item.IsForDragging && string.Equals($@"{item.Place.ClassKey}\{item.Key.Name}", Extension, StringComparison.OrdinalIgnoreCase));

    [LibraryImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int CoCreateInstance(in Guid classId, nint outer, uint context, in Guid interfaceId, out nint made);
}
