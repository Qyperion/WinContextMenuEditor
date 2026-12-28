using AwesomeAssertions;

using Microsoft.Win32;

using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Elevation;
using WinContextMenuEditor.Infrastructure.Windows;
using WinContextMenuEditor.Infrastructure.Windows.Elevation;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Elevation;

/// <summary>The helper with its real pipe; what it takes for the hive of the machine is a temporary key.</summary>
public sealed class HelperServerTests : IDisposable
{
    private static readonly RegistryLocation Verb = new(Hive.LocalMachine, @"Software\Classes\*\shell\Tool");
    private static readonly ValueWrite TurnOff = new(Verb, "ProgrammaticAccessOnly", Before: null, RegistryValue.OfText(""));
    private static readonly SecurityIdentifier User = WindowsIdentity.GetCurrent().User!;
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan Short = TimeSpan.FromSeconds(1);

    private readonly string _pipe = HelperProtocol.PipeName(Guid.NewGuid());
    private readonly TemporaryRegistry _registry = TemporaryRegistry.PastRights() ?? new TemporaryRegistry();

    public HelperServerTests() => _registry.Write(Verb, ("", "Tool", RegistryValueKind.String));

    public void Dispose() => _registry.Dispose();

    [Fact]
    public async Task WritesOfTheWindow_AreMade_UntilItLeaves()
    {
        // Arrange
        var server = Start(Environment.ProcessId, User, Long);
        var before = _registry.Snapshot;

        // Act
        using (var client = Connect())
        {
            client.Write([TurnOff]);
            _registry.Read(Verb)!.Values.Should().ContainKey("ProgrammaticAccessOnly");
            client.Write([TurnOff.Reversed]);
        }

        // Assert
        (await server).Should().Be(HelperExit.WindowClosed);
        _registry.Snapshot.Should().Be(before);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FirstExtensionTurnedOffInAPlace_ComesBack_AndIsTurnedOffAgain(bool isBlocked)
    {
        // Arrange
        var server = Start(Environment.ProcessId, User, Long);
        var folder = Path.Combine(Path.GetTempPath(), $"WinContextMenuEditor.Tests.{Guid.NewGuid():N}");
        var handler = new RegistryLocation(Hive.LocalMachine, @"Software\Classes\*\shellex\ContextMenuHandlers\Tool");
        var item = new ShellExtension
        {
            Name = "Tool",
            Owner = OwnerApp.Unknown,
            Place = MenuPlace.AllFiles,
            Key = handler,
            ClassId = Guid.Parse("{ABCDEF01-2222-3333-4444-555555555555}"),
        };
        _registry.Write(handler, ("", "{ABCDEF01-2222-3333-4444-555555555555}", RegistryValueKind.String));
        _registry.Write(new RegistryLocation(Hive.LocalMachine, RegistryLocation.BlockedClasses).Parent!);
        _registry.Write(new RegistryLocation(Hive.CurrentUser, "Software"));
        var before = _registry.Snapshot;
        try
        {
            // Act
            using (var client = Connect())
            {
                var log = new ChangeLogFolder(folder);
                var runner = new ChangeRunner(_registry, MenuFiles.OfUser, new ChangeWriter(_registry), client, log, TimeProvider.System);
                var planner = Menus.PlannerOf(_registry, new MenuCatalog([item], []));
                runner.Make(isBlocked ? planner.Block(item, Hive.LocalMachine) : planner.ForSeveral(ChangeKind.TurnOffForAllUsers, [item]));
                var made = _registry.Snapshot;
                runner.Run(runner.Plan(log.Read().Changes.Single()));
                var undone = _registry.Snapshot;
                runner.Run(runner.Plan(log.Read().Changes.Single()));

                // Assert
                made.Should().NotBe(before);
                undone.Should().Be(before);
                _registry.Snapshot.Should().Be(made);
            }

            await server;
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task HundredsOfItems_AreChangedInOneRequest_AndUndone()
    {
        // Arrange
        const int types = 150;
        var classes = new RegistryLocation(Hive.LocalMachine, RegistryLocation.Classes);
        foreach (var verb in Enumerable.Range(1, types).SelectMany(number => new[] { "open", "play", "enqueue", "burn" }.Select(name => classes.Child($@"Film.{number}\shell\{name}"))))
        {
            _registry.Write(verb, ("", $"{verb.Name} in the player", RegistryValueKind.String), ("Icon", @"C:\player.exe,1", RegistryValueKind.String));
            _registry.Write(verb.Child("command"), ("", "\"C:\\player.exe\" \"%1\"", RegistryValueKind.String));
        }

        var items = Enumerable.Range(1, types).SelectMany(number => new[] { "play", "enqueue", "burn" }.Select(name => new ShellVerb
        {
            Name = name,
            Owner = OwnerApp.Unknown,
            Place = new MenuPlace($"Film.{number}"),
            Key = classes.Child($@"Film.{number}\shell\{name}"),
        })).ToList<MenuItem>();
        var server = Start(Environment.ProcessId, User, Long);
        var folder = Path.Combine(Path.GetTempPath(), $"WinContextMenuEditor.Tests.{Guid.NewGuid():N}");
        var before = _registry.Snapshot;
        try
        {
            using (var client = Connect())
            {
                var log = new ChangeLogFolder(folder);
                var runner = new ChangeRunner(_registry, MenuFiles.OfUser, new ChangeWriter(_registry), client, log, TimeProvider.System);
                foreach (var kind in new[] { ChangeKind.TurnOffForAllUsers, ChangeKind.Delete })
                {
                    // Act
                    var change = runner.Make(Menus.PlannerOf(_registry, new MenuCatalog(items, [])).ForSeveral(kind, items));
                    var made = _registry.Snapshot;
                    runner.Run(runner.Plan(log.Read().Changes.Single()));

                    // Assert
                    change.Writes.Should().HaveCount(items.Count);
                    made.Should().NotBe(before);
                    _registry.Snapshot.Should().Be(before);
                    log.Clear();
                }
            }

            (await server).Should().Be(HelperExit.WindowClosed);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task KeyOffTheList_IsRefused_WithTheWholeRequest()
    {
        // Arrange
        var server = Start(Environment.ProcessId, User, Long);
        var run = new ValueWrite(new RegistryLocation(Hive.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Run"), "Tool", null, RegistryValue.OfText("tool.exe"));
        var before = _registry.Snapshot;

        // Act
        using (var client = Connect())
        {
            var write = () => client.Write([TurnOff, run]);

            // Assert
            write.Should().Throw<HelperException>().Which.Failure.Should().Be(HelperFailure.Refused);
        }

        (await server).Should().Be(HelperExit.WindowClosed);
        _registry.Snapshot.Should().Be(before);
    }

    [Fact]
    public async Task FailedWrite_IsTold_AndTakenBack()
    {
        // Arrange
        var server = Start(Environment.ProcessId, User, Long);
        var before = _registry.Snapshot;
        var other = new ValueWrite(Verb, "", RegistryValue.OfText("Something else"), RegistryValue.OfText("x"));
        var missing = new ValueWrite(Verb.Child("gone"), "", null, RegistryValue.OfText("x"));

        // Act
        using (var client = Connect())
        {
            var conflict = () => client.Write([TurnOff, other]);
            var failure = () => client.Write([TurnOff, missing]);

            // Assert
            conflict.Should().Throw<ChangeConflictException>().Which.Place.Should().Be(Verb.ToString());
            failure.Should().Throw<IOException>();
        }

        await server;
        _registry.Snapshot.Should().Be(before);
    }

    [Fact]
    public async Task AnotherProcess_IsSentAway()
    {
        // Arrange
        using var other = Process.Start(new ProcessStartInfo("ping.exe", "-n 30 127.0.0.1") { CreateNoWindow = true, RedirectStandardOutput = true, UseShellExecute = false })!;
        try
        {
            var before = _registry.Snapshot;
            var server = Start(other.Id, User, Short);

            // Act
            var write = () =>
            {
                // It may be sent away before it has asked who is on the other end.
                using var client = Connect();
                client.Write([TurnOff]);
            };

            // Assert
            write.Should().Throw<IOException>();
            (await server).Should().Be(HelperExit.BadTalk, "the window it waits for never came");
            _registry.Snapshot.Should().Be(before);
        }
        finally
        {
            other.Kill();
        }
    }

    [Fact]
    public async Task OthersThatComeAndGo_DoNotEndTheHelper()
    {
        // Arrange
        const int system = 4;
        var server = Start(system, User, TimeSpan.FromSeconds(3));

        // Act
        for (var visit = 0; visit < 50; visit++)
        {
            using var pipe = new NamedPipeClientStream(".", _pipe, PipeDirection.InOut);
            await pipe.ConnectAsync(Long, CancellationToken.None);
        }

        // Assert
        server.IsCompleted.Should().BeFalse();
        (await server).Should().Be(HelperExit.BadTalk);
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("localhost")]
    public async Task ClientThroughTheNetwork_IsTurnedAway(string computer)
    {
        // Arrange
        var server = Start(Environment.ProcessId, User, TimeSpan.FromSeconds(3));
        await using var pipe = new NamedPipeClientStream(computer, _pipe, PipeDirection.InOut, PipeOptions.Asynchronous);

        // Act
        var connect = () => pipe.ConnectAsync(Short, CancellationToken.None);

        // Assert
        (await connect.Should().ThrowAsync<Exception>()).Which.Should().Match(exception => exception is IOException || exception is UnauthorizedAccessException || exception is TimeoutException);
        (await server).Should().Be(HelperExit.BadTalk);
    }

    [Fact]
    public async Task ServerOfAnotherProcess_IsNotTalkedTo()
    {
        // Arrange
        var server = Start(Environment.ProcessId, User, Short);

        // Act
        var connect = () => HelperClient.Connect(_pipe, Environment.ProcessId + 1, Long);

        // Assert
        connect.Should().Throw<UnauthorizedAccessException>();
        await server;
    }

    [Fact]
    public async Task ProgramWithoutAdministratorRights_MayConnect_AndOneInASandboxMayNot()
    {
        // Arrange
        var server = Start(Environment.ProcessId, User, Long);
        using var low = LesserToken.OfThisUser(LesserToken.LowIntegrity);
        using var medium = LesserToken.OfThisUser(LesserToken.MediumIntegrity);

        // Act
        var fromSandbox = () => WindowsIdentity.RunImpersonated(low, Connect);

        // Assert
        fromSandbox.Should().Throw<UnauthorizedAccessException>();
        using (var client = WindowsIdentity.RunImpersonated(medium, Connect))
            client.Write([TurnOff]);
        (await server).Should().Be(HelperExit.WindowClosed);
    }

    [Fact]
    public async Task AnotherUser_MayNotConnect()
    {
        // Arrange
        var server = Start(Environment.ProcessId, new SecurityIdentifier("S-1-5-21-1-2-3-1001"), Short);

        // Act
        var connect = Connect;

        // Assert
        connect.Should().Throw<UnauthorizedAccessException>("not even an administrator is on the list");
        (await server).Should().Be(HelperExit.BadTalk);
    }

    [Fact]
    public async Task PipeOfTheSameName_EndsTheHelper()
    {
        // Arrange
        using var squatter = new NamedPipeServerStream(_pipe, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances);

        // Act
        var exit = await Start(Environment.ProcessId, User, Long);

        // Assert
        exit.Should().Be(HelperExit.BadTalk);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"Writes":null}""")]
    [InlineData("""{"Writes":[{"write":"value"}]}""")]
    [InlineData("""{"Writes":[{"write":"file","Key":{"Hive":"LocalMachine","Path":"x"}}]}""")]
    [InlineData("""{"Writes":[{"write":"value","Key":{"Hive":"LocalMachine"},"Name":"","Before":null,"After":null}]}""")]
    [InlineData("""{"Writes":[{"write":"value","Key":{"Hive":"LocalMachine","Path":null},"Name":"","Before":null,"After":null}]}""")]
    [InlineData("""{"Writes":[{"write":"value","Key":{"Hive":"LocalMachine","Path":"x","Path":"y"},"Name":"","Before":null,"After":null}]}""")]
    [InlineData("""{"Writes":[{"write":"value","Key":{"Hive":"LocalMachine","Path":"x"},"Name":null,"Before":null,"After":null}]}""")]
    [InlineData("""{"Writes":[{"write":"key","Key":{"Hive":"LocalMachine","Path":"x"},"Before":null,"After":{"Values":null,"SubKeys":[]}}]}""")]
    [InlineData("""{"Writes":[],"Extra":1}""")]
    [InlineData("""{"Writes":[]""")]
    [InlineData("\0\0\0")]
    public async Task MalformedRequest_EndsTheTalk(string text)
    {
        // Arrange
        var server = Start(Environment.ProcessId, User, Long);
        var before = _registry.Snapshot;
        var body = Encoding.UTF8.GetBytes(text);

        // Act
        using var pipe = await RawConnectAsync();
        await pipe.WriteAsync((byte[])[.. LengthOf(body.Length), .. body]);

        // Assert
        (await server).Should().Be(HelperExit.BadTalk);
        _registry.Snapshot.Should().Be(before);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public async Task ImpossibleLength_EndsTheTalk(int length)
    {
        // Arrange
        var server = Start(Environment.ProcessId, User, Long);

        // Act
        using var pipe = await RawConnectAsync();
        await pipe.WriteAsync(LengthOf(length));

        // Assert
        (await server).Should().Be(HelperExit.BadTalk);
    }

    [Fact]
    public async Task RequestCutShort_EndsTheHelper()
    {
        // Arrange
        var server = Start(Environment.ProcessId, User, Long);

        // Act
        using (var pipe = await RawConnectAsync())
            await pipe.WriteAsync((byte[])[.. LengthOf(100), 1, 2, 3]);

        // Assert
        (await server).Should().Be(HelperExit.BadTalk);
    }

    [Fact]
    public async Task RightsThatWouldOpenAKey_AreNotTaken()
    {
        // Arrange
        var server = Start(Environment.ProcessId, User, Long);
        var (open, inner) = (Verb.Parent!.Child("Open"), Verb.Parent!.Child(@"Open\command"));
        var everyone = new RegistryTree([], [new NamedTree("command", new RegistryTree([], [], "O:BAG:BAD:(A;;KA;;;WD)"))], "O:BAG:BAD:(A;;KA;;;WD)");

        // Act
        using (var client = Connect())
            client.Write([new KeyWrite(open, Before: null, everyone)]);

        // Assert
        await server;
        _registry.ReadRights(open).Should().NotContain("WD");
        _registry.ReadRights(inner).Should().NotContain("WD");
    }

    [Fact]
    public async Task RightsInWhatIsDeleted_AreNotTaken_WhenTheDeletionIsTakenBack()
    {
        // Arrange
        var server = Start(Environment.ProcessId, User, Long);
        var before = _registry.Snapshot;
        var tree = RegistryTree.Read(_registry, Verb)! with { Rights = "O:BAG:BAD:(A;;KA;;;WD)" };
        var failing = new ValueWrite(Verb, "", null, RegistryValue.OfText("x"));

        // Act
        using (var client = Connect())
        {
            var write = () => client.Write([new KeyWrite(Verb, tree, After: null), failing]);

            // Assert
            write.Should().Throw<IOException>();
        }

        await server;
        _registry.Snapshot.Should().Be(before);
    }

    private static byte[] LengthOf(int length)
    {
        var bytes = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, length);
        return bytes;
    }

    private Task<HelperExit> Start(int windowId, SecurityIdentifier user, TimeSpan timeToConnect) =>
        Task.Factory.StartNew(
            () => new HelperServer(new RequestHandler(_registry, new ChangeWriter(_registry)), new Lock()).Run(_pipe, windowId, user, timeToConnect),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    private HelperClient Connect() => HelperClient.Connect(_pipe, Environment.ProcessId, Long) ?? throw new TimeoutException();

    private async Task<NamedPipeClientStream> RawConnectAsync()
    {
        var pipe = new NamedPipeClientStream(".", _pipe, PipeDirection.InOut, PipeOptions.Asynchronous);
        await pipe.ConnectAsync(Long, CancellationToken.None);
        return pipe;
    }
}
