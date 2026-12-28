using AwesomeAssertions;

using Microsoft.Win32;

using System.Security.AccessControl;
using System.Security.Principal;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

public class WindowsFilesTests
{
    private const string AppPaths = @"Software\Microsoft\Windows\CurrentVersion\App Paths";

    private static readonly string Cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");

    private readonly WindowsFiles _files = new();

    [Theory]
    [InlineData("cmd.exe")]
    [InlineData("cmd")]
    [InlineData(@"%SystemRoot%\System32\cmd.exe")]
    public void File_IsFoundAsWindowsDoes(string name)
    {
        // Act
        var path = _files.Find(name);

        // Assert
        path.Should().BeEquivalentTo(Cmd);
    }

    [Theory]
    [InlineData("")]
    [InlineData("no such program.exe")]
    [InlineData(@"C:\no such folder\tool.exe")]
    [InlineData(@"..\cmd.exe")]
    [InlineData(@"C:\Windows")]
    public void WhatIsNoFile_IsNotFound(string name)
    {
        // Act
        var path = _files.Find(name);

        // Assert
        path.Should().BeNull();
    }

    [Theory]
    [InlineData(@"\Device\HarddiskVolume3", false)]
    [InlineData(@"\Device\CdRom0", false)]
    [InlineData(@"\??\C:\Folder", false)]
    [InlineData(@"\Device\LanmanRedirector\;Z:0000000000012345\server\folder", true)]
    [InlineData(@"\Device\WebDavRedirector\;Z:0000000000012345\server\folder", true)]
    [InlineData(@"\Device\Mup\server\folder", true)]
    [InlineData(@"\??\UNC\server\folder", true)]
    public void DriveOnAnotherComputer_IsToldByWhatItsLetterStandsFor(string device, bool isOnNetwork)
    {
        // Act & Assert
        WindowsFiles.IsOnNetwork(device).Should().Be(isOnNetwork);
    }

    [Fact]
    public void DrivesOfThisComputer_AreToldFromThoseOfOthers_AsWindowsTellsThem()
    {
        // Arrange
        var letters = Enumerable.Range('A', 26).Select(letter => (char)letter).ToList();

        // Act
        var found = letters.FindAll(_files.IsNetworkDrive);

        // Assert
        found.Should().Equal(DriveInfo.GetDrives().Where(drive => drive.DriveType is DriveType.Network).Select(drive => drive.Name[0]));
        found.Should().NotContain(Environment.SystemDirectory[0]);
    }

    [Fact]
    public void ProgramRegisteredByItsName_IsFound_ThoughItsFolderIsNotSearched()
    {
        // Arrange
        using var programs = Registry.LocalMachine.OpenSubKey(AppPaths)!;
        var registered = programs.GetSubKeyNames().Where(name => name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)).Select(name => (Name: name, Path: PathOf(name)))
            .Where(program => File.Exists(program.Path) && !(Environment.GetEnvironmentVariable("PATH") ?? "").Split(';').Append(Environment.SystemDirectory).Append(Environment.GetFolderPath(Environment.SpecialFolder.Windows))
                .Any(folder => File.Exists(Path.Combine(folder.Trim(), program.Name)))).ToList();

        // Act
        var found = registered.Select(program => _files.Find(program.Name));

        // Assert
        registered.Should().NotBeEmpty("Windows itself has some");
        found.Should().BeEquivalentTo(registered.Select(program => program.Path), options => options.Using(StringComparer.OrdinalIgnoreCase).WithStrictOrdering());

        string PathOf(string name)
        {
            using var key = programs.OpenSubKey(name);
            return key?.GetValue("") is string path ? path.Trim('"') : "";
        }
    }

    [Theory]
    [InlineData(@"%TEMP%\no such folder\tool.exe", MissingFile.Gone)]
    [InlineData(@"C:\no such folder\tool", MissingFile.Gone)]
    [InlineData("no such program.exe", MissingFile.Gone)]
    [InlineData(@"%SystemRoot%\System32\no such library.dll", MissingFile.OfWindows)]
    [InlineData(@"%ProgramFiles%\Windows Defender\no such library.dll", MissingFile.OfWindows)]
    [InlineData(@"C:\Windows\System32\DriverStore\FileRepository\gone.inf_1\menu.dll", MissingFile.Gone)] // drivers are of others
    [InlineData(@"\\no-such-server\share\tool.exe", MissingFile.OutOfReach)]
    [InlineData(@"\\?\C:\no such folder\tool.exe", MissingFile.OutOfReach)]
    [InlineData(@"%NoSuchVariable%\tool.exe", MissingFile.OutOfReach)]
    [InlineData(@"C:\Windows\a|b.exe", MissingFile.OutOfReach)]
    [InlineData("", MissingFile.OutOfReach)]
    public void FileThatIsNotFound_IsOnlyGone_WhereOneCanLook(string name, MissingFile expected)
    {
        // Act
        var why = _files.WhyMissing(name);

        // Assert
        why.Should().Be(expected);
    }

    [Fact]
    public void FileOnADriveThatIsNotConnected_IsNotGone_AlsoBehindALink()
    {
        // Arrange
        var free = Enumerable.Range('D', 'Z' - 'D' + 1).Select(letter => (char)letter).Except(DriveInfo.GetDrives().Select(drive => drive.Name[0])).Last();
        var folder = Directory.CreateTempSubdirectory("WinContextMenuEditor.Tests.").FullName;
        try
        {
            try
            {
                Directory.CreateSymbolicLink(Path.Combine(folder, "away"), $@"{free}:\Tools");
                Directory.CreateSymbolicLink(Path.Combine(folder, "here"), folder);
            }
            catch (IOException)
            {
                Assert.Skip("Links take administrator rights or the developer mode of Windows.");
            }

            // Act
            var (direct, away, here) = (_files.WhyMissing($@"{free}:\Tools\tool.exe"), _files.WhyMissing(Path.Combine(folder, "away", "tool.exe")), _files.WhyMissing(Path.Combine(folder, "here", "tool.exe")));

            // Assert
            (direct, away, here).Should().Be((MissingFile.OutOfReach, MissingFile.OutOfReach, MissingFile.Gone));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData(DriveType.Fixed, StorageBus.Sata, false, MissingFile.Gone)]
    [InlineData(DriveType.Fixed, StorageBus.Nvme, false, MissingFile.Gone)]
    [InlineData(DriveType.Fixed, StorageBus.Usb, false, MissingFile.OutOfReach)] // a disk in a case of its own
    [InlineData(DriveType.Fixed, StorageBus.SdCard, false, MissingFile.OutOfReach)]
    [InlineData(DriveType.Fixed, StorageBus.OnNetwork, false, MissingFile.OutOfReach)]
    [InlineData(DriveType.Fixed, StorageBus.ImageFile, false, MissingFile.OutOfReach)]
    [InlineData(DriveType.Fixed, StorageBus.Sata, true, MissingFile.OutOfReach)]
    [InlineData(DriveType.Fixed, null, false, MissingFile.OutOfReach)]
    [InlineData(DriveType.Removable, StorageBus.Usb, true, MissingFile.OutOfReach)] // a memory stick
    [InlineData(DriveType.Removable, StorageBus.Sata, false, MissingFile.OutOfReach)]
    [InlineData(DriveType.Network, null, false, MissingFile.OutOfReach)]
    [InlineData(DriveType.CDRom, StorageBus.Sata, false, MissingFile.OutOfReach)]
    [InlineData(DriveType.NoRootDirectory, null, false, MissingFile.OutOfReach)]
    public void FileOnADriveThatCanBeTakenAway_IsNotGone_ThoughTheLetterIsThere(DriveType type, object? bus, bool canBePulledOut, MissingFile expected)
    {
        // Arrange
        var files = new WindowsFiles(new WindowsRegistry(), _ => new DriveFacts(type, HasWindows: false, (StorageBus?)bus, canBePulledOut));

        // Act
        var why = files.WhyMissing(@"C:\no such folder\tool.exe");

        // Assert
        why.Should().Be(expected);
    }

    [Fact]
    public void DriveOfWindows_IsBuiltIn_WhateverItIsConnectedBy()
    {
        // Act
        var facts = DriveFacts.Of(Path.GetPathRoot(Environment.SystemDirectory)!);

        // Assert
        (facts.Type, facts.HasWindows).Should().Be((DriveType.Fixed, true));
        facts.Bus.Should().NotBeNull("Windows tells it without administrator rights");
        (facts with { Bus = StorageBus.Usb, CanBePulledOut = true }).IsBuiltIn.Should().BeTrue();
    }

    [Fact]
    public void ProgramRegisteredByItsName_IsNotGone_WhenItsDriveIsAway()
    {
        // Arrange
        using var registry = new TemporaryRegistry();
        registry.Write(new RegistryLocation(Hive.LocalMachine, $@"{AppPaths}\on a stick.exe"), ("", @"Q:\Tools\on a stick.exe", RegistryValueKind.String));
        registry.Write(new RegistryLocation(Hive.CurrentUser, $@"{AppPaths}\removed.exe"), ("", @"C:\no such folder\removed.exe", RegistryValueKind.String));
        var files = new WindowsFiles(registry, root => new DriveFacts(root is @"Q:\" ? DriveType.NoRootDirectory : DriveType.Fixed, HasWindows: root is not @"Q:\", StorageBus.Sata, CanBePulledOut: false));

        // Act
        var (away, awayToo, removed, unknown) = (files.WhyMissing("on a stick.exe"), files.WhyMissing("on a stick"), files.WhyMissing("removed.exe"), files.WhyMissing("no such program.exe"));

        // Assert
        (away, awayToo, removed, unknown).Should().Be((MissingFile.OutOfReach, MissingFile.OutOfReach, MissingFile.Gone, MissingFile.Gone));
    }

    [Theory]
    [InlineData(".pif")]
    [InlineData(".com")]
    [InlineData(".exe")]
    [InlineData(".bat")]
    [InlineData(".cmd")]
    public void ProgramWithoutItsExtension_IsFound(string extension)
    {
        // Arrange
        using var folder = new TemporaryFolder();
        File.WriteAllText(folder.PathOf($"tool{extension}"), "");

        // Act
        var found = _files.Find(folder.PathOf("tool"));

        // Assert
        found.Should().Be(folder.PathOf($"tool{extension}"));
    }

    [Fact]
    public void FileWhereThisUserMayNotLook_IsNotGone()
    {
        // Arrange
        var folder = Directory.CreateTempSubdirectory("WinContextMenuEditor.Tests.");
        var denied = folder.CreateSubdirectory("denied");
        File.WriteAllText(Path.Combine(denied.FullName, "tool.exe"), "");
        var rule = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Deny);
        Change(security => security.AddAccessRule(rule));
        try
        {
            // Act
            var why = _files.WhyMissing(Path.Combine(denied.FullName, "tool.exe"));

            // Assert
            why.Should().Be(MissingFile.OutOfReach);
        }
        finally
        {
            Change(security => security.RemoveAccessRule(rule));
            folder.Delete(recursive: true);
        }

        void Change(Action<DirectorySecurity> change)
        {
            var security = denied.GetAccessControl(AccessControlSections.Access);
            change(security);
            denied.SetAccessControl(security);
        }
    }

    [Fact]
    public void File_TellsItsProductAndCompany()
    {
        // Act
        var details = _files.Describe(Cmd);

        // Assert
        details!.Product.Should().Contain("Microsoft® Windows®", "the owner of Windows' own files is told by it");
        details.Company.Should().Be("Microsoft Corporation");
    }

    [Fact]
    public void FileWithoutVersion_TellsNothing()
    {
        // Act
        var details = _files.Describe(Path.Combine(Environment.SystemDirectory, "drivers", "etc", "hosts"));

        // Assert
        details.Should().BeNull();
    }
}
