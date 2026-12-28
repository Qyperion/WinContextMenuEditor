using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Infrastructure.Windows.Elevation;

/// <summary>How the window talks to the elevated helper: a request, then its reply, each a length and that many bytes of JSON.</summary>
public static class HelperProtocol
{
    public const string HelperFile = "WinContextMenuEditor.Elevation.exe";
    public const string WindowFile = "WinContextMenuEditor.exe";

    private const int LongestMessage = 16 * 1024 * 1024;

    /// <summary>The name of the pipe for the id the window chose. It takes no more than an id, so nothing else can be named.</summary>
    public static string PipeName(Guid id) => $"WinContextMenuEditor.{id:N}";

    /// <exception cref="HelperException">It is too long. Nothing was sent.</exception>
    public static void Send(Stream stream, WriteRequest request) => Send(stream, request, ChangesJson.Default.WriteRequest);

    public static void Send(Stream stream, WriteReply reply) => Send(stream, reply, ChangesJson.Default.WriteReply);

    /// <returns>Null when the other side has ended the talk.</returns>
    /// <exception cref="InvalidDataException">This is no request.</exception>
    public static WriteRequest? ReceiveRequest(Stream stream) => Receive(stream, ChangesJson.Default.WriteRequest);

    /// <inheritdoc cref="ReceiveRequest"/>
    public static WriteReply? ReceiveReply(Stream stream) => Receive(stream, ChangesJson.Default.WriteReply);

    private static void Send<T>(Stream stream, T message, JsonTypeInfo<T> type)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var body = JsonSerializer.SerializeToUtf8Bytes(message, type);
        if (body.Length > LongestMessage)
            throw new HelperException(HelperFailure.TooMuch);

        var bytes = new byte[sizeof(int) + body.Length];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, body.Length);
        body.CopyTo(bytes, sizeof(int));
        stream.Write(bytes);
        stream.Flush();
    }

    private static T? Receive<T>(Stream stream, JsonTypeInfo<T> type)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(stream);

        var start = new byte[sizeof(int)];
        if (stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false) < start.Length)
            return null;

        var length = BinaryPrimitives.ReadInt32LittleEndian(start);
        if (length is <= 0 or > LongestMessage)
            throw new InvalidDataException();

        try
        {
            var body = new byte[length];
            stream.ReadExactly(body);
            return JsonSerializer.Deserialize(body, type) ?? throw new InvalidDataException();
        }
        catch (Exception exception) when (exception is JsonException or EndOfStreamException or NotSupportedException)
        {
            throw new InvalidDataException(message: null, exception);
        }
    }
}

/// <summary>Asks for all of the writes or none.</summary>
public sealed record WriteRequest(IReadOnlyList<RegistryWrite> Writes);

/// <param name="Detail">What Windows said, if it said something.</param>
/// <param name="Place">The key that was changed by something else.</param>
public sealed record WriteReply(WriteOutcome Outcome, string? Detail = null, string? Place = null);

public enum WriteOutcome
{
    Done,

    /// <summary>A key is not one of the menus.</summary>
    Refused,
    Conflict,
    Denied,
    Failed,

    /// <summary>It failed, and could not be taken back whole.</summary>
    Incomplete,
}

/// <summary>Why the helper ended.</summary>
public enum HelperExit
{
    WindowClosed = 0,
    BadArguments = 2,

    /// <summary>It was not started by the window of this app.</summary>
    ForeignWindow = 3,
    NoRights = 4,

    /// <summary>The window did not come, or said something that is no request.</summary>
    BadTalk = 5,
}
