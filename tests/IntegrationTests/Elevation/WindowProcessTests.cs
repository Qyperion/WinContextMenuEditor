using AwesomeAssertions;

using System.Diagnostics;
using System.Security.Principal;

using WinContextMenuEditor.Elevation;
using WinContextMenuEditor.Infrastructure.Windows.Elevation;
using WinContextMenuEditor.Infrastructure.Windows.Looks;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Elevation;

/// <summary>Who may start the helper. The programs that try it are copies of one that only waits.</summary>
public sealed class WindowProcessTests : IDisposable
{
    private static readonly string OwnFolder = Path.GetDirectoryName(Environment.ProcessPath)!;

    private readonly string _folder = Directory.CreateTempSubdirectory("WinContextMenuEditor.Tests.").FullName;
    private readonly List<Process> _started = [];

    public void Dispose()
    {
        foreach (var process in _started)
        {
            process.Kill();
            process.WaitForExit();
            TemporaryFolder.WhenFree(() => File.Delete(process.StartInfo.FileName));
            process.Dispose();
        }

        TemporaryFolder.Delete(_folder);
    }

    [Fact]
    public void Process_IsKnownByItsFileAndItsUser()
    {
        // Act
        using var process = WindowProcess.Open(Environment.ProcessId)!;

        // Assert
        process.Id.Should().Be(Environment.ProcessId);
        process.File.Should().BeEquivalentTo(Environment.ProcessPath).And.StartWithEquivalentOf(AppContext.BaseDirectory, "the copies lie beside it");
        process.User.Should().Be(WindowsIdentity.GetCurrent().User!);
        process.IsOfThisApp.Should().BeFalse("it is not the window, though it lies in the same folder");
    }

    [Fact]
    public void ProcessThatIsNotThere_IsNull()
    {
        // Arrange
        using var ended = Process.Start(new ProcessStartInfo("cmd.exe", "/c exit") { CreateNoWindow = true, UseShellExecute = false })!;
        ended.WaitForExit();

        // Act & Assert
        WindowProcess.Open(0).Should().BeNull();
        WindowProcess.Open(int.MaxValue).Should().BeNull();
    }

    [Fact]
    public void OnlyTheWindowBesideTheHelper_IsOfThisApp()
    {
        // Arrange
        var beside = Start(Path.Combine(OwnFolder, HelperProtocol.WindowFile));
        var elsewhere = Start(Path.Combine(_folder, HelperProtocol.WindowFile));
        var forLooks = Start(Path.Combine(OwnFolder, LookProgram.File)); // the code of anybody runs in it

        // Act
        var areOfThisApp = Array.ConvertAll([beside, elsewhere, forLooks], id =>
        {
            using var process = WindowProcess.Open(id);
            return process!.IsOfThisApp;
        });

        // Assert
        areOfThisApp.Should().Equal(true, false, false);
    }

    [Theory]
    [InlineData(HelperExit.BadArguments)]
    [InlineData(HelperExit.BadArguments, "4")]
    [InlineData(HelperExit.BadArguments, "-4", "0123456789abcdef0123456789abcdef")]
    [InlineData(HelperExit.BadArguments, "4", "01234567-89ab-cdef-0123-456789abcdef")]
    [InlineData(HelperExit.BadArguments, "4", "0123456789abcdef0123456789abcdef", "more")]
    [InlineData(HelperExit.ForeignWindow, "0", "0123456789abcdef0123456789abcdef")]
    public void Helper_StartedByAnythingElse_EndsAtOnce(HelperExit expected, params string[] arguments)
    {
        // Act & Assert
        Program.Run(arguments).Should().Be(expected);
    }

    [Fact]
    public void Helper_StartedByAnotherProgram_EndsAtOnce()
    {
        // Arrange
        var window = Start(Path.Combine(_folder, HelperProtocol.WindowFile));

        // Act & Assert
        Program.Run([$"{window}", $"{Guid.NewGuid():N}"]).Should().Be(HelperExit.ForeignWindow);
    }

    private int Start(string file)
    {
        File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), file);
        var process = Process.Start(new ProcessStartInfo(file, "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!;
        _started.Add(process);
        return process.Id;
    }
}
