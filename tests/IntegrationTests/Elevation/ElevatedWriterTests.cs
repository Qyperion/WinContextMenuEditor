using AwesomeAssertions;

using Microsoft.Win32;

using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Principal;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Elevation;
using WinContextMenuEditor.Infrastructure.Windows.Elevation;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Elevation;

/// <summary>When the helper is started. Here it runs in the process of the test, so that Windows asks nobody.</summary>
public sealed class ElevatedWriterTests : IDisposable
{
    private static readonly RegistryLocation Verb = new(Hive.LocalMachine, @"Software\Classes\*\shell\Tool");
    private static readonly ValueWrite TurnOff = new(Verb, "ProgrammaticAccessOnly", Before: null, RegistryValue.OfText(""));

    private readonly TemporaryRegistry _registry = new();
    private readonly List<ProcessStartInfo> _starts = [];

    public ElevatedWriterTests() => _registry.Write(Verb, ("", "Tool", RegistryValueKind.String));

    public void Dispose() => _registry.Dispose();

    [Fact]
    public void Helper_IsStartedOnce_AndAgainOnlyWhenItIsGone()
    {
        // Arrange
        var isFailing = false;
        using var writer = new ElevatedWriter(@"C:\App", start => Helper(start, () => isFailing));

        // Act
        writer.Write([TurnOff]);
        writer.Write([TurnOff.Reversed]);
        var startsForTwo = _starts.Count;
        isFailing = true;
        var write = () => writer.Write([TurnOff]);
        write.Should().Throw<IncompleteChangeException>();
        isFailing = false;
        writer.Write([TurnOff]);

        // Assert
        startsForTwo.Should().Be(1);
        _starts.Should().HaveCount(2).And.AllSatisfy(start =>
        {
            start.FileName.Should().Be(@"C:\App\WinContextMenuEditor.Elevation.exe");
            start.Verb.Should().Be("runas");
            start.WorkingDirectory.Should().Be(Environment.SystemDirectory, "a library is not to be looked for in the folder the app was started from");
        });
        _registry.Read(Verb)!.Values.Should().ContainKey("ProgrammaticAccessOnly");
    }

    /// <summary>As a setup that is given up leaves it: the helper has ended, and the window is still there.</summary>
    /// <param name="isInTheMiddle">True when it ends while the request comes: a part of that has gone through the pipe already.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HelperThatEndedBeforeItTookTheRequest_IsStartedOnceMore_AndWritesOnce(bool isInTheMiddle)
    {
        // Arrange
        await using var first = new HelperOfOneRequest();
        using var writer = new ElevatedWriter(@"C:\App", start => _starts.Count == 0 ? first.Start(start, _starts) : Helper(start, () => false));
        ChangeWrite[] many = [TurnOff, .. Enumerable.Repeat<ChangeWrite[]>([TurnOff.Reversed, TurnOff], 2000).SelectMany(pair => pair)];
        writer.Write([TurnOff]);
        var willAskWhileItRuns = writer.WillAsk;

        // Act
        var leaving = first.LeaveAsync(isInTheMiddle);
        if (!isInTheMiddle)
            await leaving;
        var willAskNow = writer.WillAsk;
        writer.Write(many);
        await leaving;

        // Assert
        _starts.Should().HaveCount(2);
        _registry.Read(Verb)!.Values.Should().ContainKey("ProgrammaticAccessOnly", "the first one only took what it was told, and wrote nothing");
        willAskWhileItRuns.Should().BeFalse();
        if (!isInTheMiddle)
            willAskNow.Should().Be(!Environment.IsPrivilegedProcess);
    }

    [Fact]
    public async Task HelperThatEndedWithTheRequest_IsNotAskedAgain()
    {
        // Arrange
        await using var first = new HelperOfOneRequest();
        using var writer = new ElevatedWriter(@"C:\App", start => _starts.Count == 0 ? first.Start(start, _starts) : Helper(start, () => false));
        writer.Write([TurnOff]);

        // Act
        var leaving = first.LeaveAsync(isInTheMiddle: false, takesOneMore: true);
        var write = () => writer.Write([TurnOff]);

        // Assert
        write.Should().Throw<IncompleteChangeException>("nobody knows what it has done");
        await leaving;
        _starts.Should().ContainSingle();
        writer.WillAsk.Should().Be(!Environment.IsPrivilegedProcess);
    }

    [Fact]
    public void NewHelperThatEndsAtOnce_IsNotStartedAgain()
    {
        // Arrange
        using var writer = new ElevatedWriter(@"C:\App", start => new HelperOfOneRequest().Start(start, _starts, leavesAtOnce: true));

        // Act
        var write = () => writer.Write([TurnOff]);

        // Assert
        write.Should().Throw<IOException>();
        _starts.Should().ContainSingle();
    }

    [Fact]
    public void ConflictInTheHelper_LeavesItRunning()
    {
        // Arrange
        using var writer = new ElevatedWriter(@"C:\App", start => Helper(start, () => false));
        var write = () => writer.Write([TurnOff.Reversed]);

        // Act
        write.Should().Throw<ChangeConflictException>();
        writer.Write([TurnOff]);

        // Assert
        _starts.Should().ContainSingle();
    }

    [Theory]
    [InlineData(1223, HelperFailure.Declined)]
    [InlineData(2, HelperFailure.Unavailable)]
    [InlineData(0, HelperFailure.Unavailable)]
    public void HelperThatDoesNotStart_IsToldApartFromOneTheUserDeclined(int error, HelperFailure expected)
    {
        // Arrange
        using var writer = new ElevatedWriter(@"C:\App", _ => error == 0 ? null : throw new Win32Exception(error));

        // Act
        var write = () => writer.Write([TurnOff]);

        // Assert
        write.Should().Throw<HelperException>().Which.Failure.Should().Be(expected);
    }

    [Theory]
    [InlineData(HelperExit.NoRights, HelperFailure.NoRights)]
    [InlineData(HelperExit.ForeignWindow, HelperFailure.Unavailable)]
    public void HelperThatEndsAtOnce_IsNotWaitedFor(HelperExit exit, HelperFailure expected)
    {
        // Arrange
        using var writer = new ElevatedWriter(@"C:\App", _ => Process.Start(new ProcessStartInfo("cmd.exe", $"/c exit {(int)exit}") { CreateNoWindow = true, UseShellExecute = false }));
        var watch = Stopwatch.StartNew();

        // Act
        var write = () => writer.Write([TurnOff]);

        // Assert
        write.Should().Throw<HelperException>().Which.Failure.Should().Be(expected);
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10));
    }

    private Process Helper(ProcessStartInfo start, Func<bool> isFailing)
    {
        _starts.Add(start);
        var arguments = start.Arguments.Split(' ');
        arguments[0].Should().Be($"{Environment.ProcessId}");
        var server = new HelperServer(new RequestHandler(_registry, new WriterThatMayFail(new ChangeWriter(_registry), isFailing)), new Lock());
        _ = Task.Factory.StartNew(
            () => server.Run(HelperProtocol.PipeName(Guid.ParseExact(arguments[1], "N")), Environment.ProcessId, WindowsIdentity.GetCurrent().User!, TimeSpan.FromSeconds(20)),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        return Process.GetCurrentProcess();
    }

    /// <summary>Says that it has done what it was asked first, does nothing, and leaves when it is told to.</summary>
    private sealed class HelperOfOneRequest : IAsyncDisposable
    {
        private NamedPipeServerStream? _pipe;
        private Task _answer = Task.CompletedTask;

        public Process Start(ProcessStartInfo start, List<ProcessStartInfo> starts, bool leavesAtOnce = false)
        {
            starts.Add(start);
            _pipe = new NamedPipeServerStream(HelperProtocol.PipeName(Guid.ParseExact(start.Arguments.Split(' ')[1], "N")), PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 64 * 1024, 64 * 1024);
            _answer = AnswerAsync(_pipe, leavesAtOnce);
            return Process.GetCurrentProcess();
        }

        public async Task LeaveAsync(bool isInTheMiddle, bool takesOneMore = false)
        {
            await _answer;
            if (isInTheMiddle)
                await _pipe!.ReadExactlyAsync(new byte[100_000]);
            if (takesOneMore)
                await Task.Run(() => HelperProtocol.ReceiveRequest(_pipe!));
            await _pipe!.DisposeAsync();
        }

        public ValueTask DisposeAsync() => _pipe?.DisposeAsync() ?? ValueTask.CompletedTask;

        private static async Task AnswerAsync(NamedPipeServerStream pipe, bool leavesAtOnce)
        {
            await pipe.WaitForConnectionAsync();
            if (leavesAtOnce)
            {
                await pipe.DisposeAsync();
                return;
            }

            await Task.Run(() =>
            {
                HelperProtocol.ReceiveRequest(pipe);
                HelperProtocol.Send(pipe, new WriteReply(WriteOutcome.Done));
            });
        }
    }

    private sealed class WriterThatMayFail(IChangeWriter writer, Func<bool> isFailing) : IChangeWriter
    {
        public void Write(IReadOnlyList<ChangeWrite> writes)
        {
            if (isFailing())
                throw new IncompleteChangeException("It broke.", new IOException());

            writer.Write(writes);
        }
    }
}
