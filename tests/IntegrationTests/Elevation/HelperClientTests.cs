using AwesomeAssertions;

using System.IO.Pipes;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Elevation;
using WinContextMenuEditor.Infrastructure.Windows.Elevation;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Elevation;

/// <summary>What the window makes of a talk with the helper that does not go well. The difference is whether something may have been
/// written.</summary>
public sealed class HelperClientTests : IDisposable
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(20);
    private static readonly ValueWrite TurnOff = new(new RegistryLocation(Hive.LocalMachine, @"Software\Classes\*\shell\Tool"), "ProgrammaticAccessOnly", Before: null, RegistryValue.OfText(""));

    private readonly TemporaryRegistry _registry = new();
    private readonly NamedPipeServerStream _helper;
    private readonly HelperClient _client;

    public HelperClientTests()
    {
        var name = HelperProtocol.PipeName(Guid.NewGuid());
        _helper = new NamedPipeServerStream(name, PipeDirection.InOut, maxNumberOfServerInstances: 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        var connected = _helper.WaitForConnectionAsync();
        _client = HelperClient.Connect(name, Environment.ProcessId, Long)!;
        connected.Wait(Long);
    }

    public void Dispose()
    {
        _client.Dispose();
        _helper.Dispose();
        _registry.Dispose();
    }

    [Fact]
    public void HelperThatIsGone_HasWrittenNothing()
    {
        // Arrange
        _helper.Dispose();

        // Act
        var write = () => _client.Write([TurnOff]);

        // Assert
        write.Should().Throw<HelperException>().Which.Failure.Should().Be(HelperFailure.Unavailable);
    }

    [Fact]
    public async Task RequestThatIsTooLong_IsNotSent_AndTheHelperStaysOfUse()
    {
        // Arrange
        var tree = new RegistryTree([new NamedValue("", new RegistryValue(RegistryValueType.Binary, new byte[1024 * 1024]))], [], Rights: null);
        var deleted = Enumerable.Range(1, 16).Select(number => new KeyWrite(TurnOff.Key.Child($"{number}"), tree, After: null)).ToList();

        // Act
        var write = () => _client.Write(deleted);

        // Assert
        write.Should().Throw<HelperException>().Which.Failure.Should().Be(HelperFailure.TooMuch);
        var next = Task.Run(() =>
        {
            var request = HelperProtocol.ReceiveRequest(_helper);
            HelperProtocol.Send(_helper, new WriteReply(WriteOutcome.Done));
            return request;
        });
        _client.Write([TurnOff]);
        (await next)!.Writes.Should().Equal([TurnOff], "it is the first the helper got");
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 1, 0 })]
    [InlineData(new byte[] { 100, 0, 0, 0, 1 })]
    [InlineData(new byte[] { 0, 0, 0, 0 })]
    [InlineData(new byte[] { 4, 0, 0, 0, (byte)'n', (byte)'u', (byte)'l', (byte)'l' })]
    public async Task HelperThatFallsSilent_MayHaveWrittenSomething(byte[] answer)
    {
        // Arrange
        var helper = Task.Run(() =>
        {
            HelperProtocol.ReceiveRequest(_helper).Should().NotBeNull();
            _helper.Write(answer);
            _helper.Dispose();
        });

        // Act
        var write = () => _client.Write([TurnOff]);

        // Assert
        write.Should().Throw<IncompleteChangeException>();
        await helper;
    }

    [Theory]
    [InlineData(typeof(IncompleteChangeException))]
    [InlineData(typeof(ChangeConflictException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(IOException))]
    public async Task WhatWentWrongInTheHelper_IsTheSameInTheWindow(Type expected)
    {
        // Arrange
        _registry.Write(TurnOff.Key);
        var failure = new Exception[]
        {
            new IncompleteChangeException("half of it"), new ChangeConflictException(TurnOff.Place), new UnauthorizedAccessException("not yours"), new IOException("no room"),
        }.Single(exception => exception.GetType() == expected);
        var handler = new RequestHandler(_registry, new FailingWriter(failure));
        var helper = Task.Run(() => HelperProtocol.Send(_helper, handler.Handle(HelperProtocol.ReceiveRequest(_helper)!)));

        // Act
        var write = () => _client.Write([TurnOff]);

        // Assert
        var thrown = write.Should().Throw<Exception>().Which;
        thrown.GetType().Should().Be(expected);
        thrown.Message.Should().Be(failure.Message);
        await helper;
    }

    private sealed class FailingWriter(Exception failure) : IChangeWriter
    {
        public void Write(IReadOnlyList<ChangeWrite> writes) => throw failure;
    }
}
