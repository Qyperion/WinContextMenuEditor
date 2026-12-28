using Microsoft.Win32.SafeHandles;

using System.ComponentModel;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Infrastructure.Windows.Elevation;

/// <summary>The window's end of the talk with a helper that is running.</summary>
public sealed partial class HelperClient : IChangeWriter, IDisposable
{
    private readonly NamedPipeClientStream _pipe;

    private HelperClient(NamedPipeClientStream pipe) => _pipe = pipe;

    /// <summary>False when the other end has let go. Not to be asked during a write: Windows would answer after it.</summary>
    internal bool IsThere => !_pipe.SafePipeHandle.IsClosed && PeekNamedPipe(_pipe.SafePipeHandle, 0, 0, 0, 0, 0);

    /// <param name="helperId">The process that has to be on the other end.</param>
    /// <returns>Null when there is no such pipe yet.</returns>
    /// <exception cref="UnauthorizedAccessException">The pipe is of another process, or of another user.</exception>
    /// <exception cref="IOException">The other end let go at once.</exception>
    public static HelperClient? Connect(string pipeName, int helperId, TimeSpan timeout)
    {
        // The other end may learn who this is, but may not act as this user.
        var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.None, TokenImpersonationLevel.Identification);
        try
        {
            pipe.Connect(timeout);
            if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle, out var id))
                throw new IOException(new Win32Exception(Marshal.GetLastPInvokeError()).Message);
            if (id != helperId)
                throw new UnauthorizedAccessException();

            return new HelperClient(pipe);
        }
        catch (Exception exception)
        {
            pipe.Dispose();
            if (exception is TimeoutException)
                return null;

            throw;
        }
    }

    public void Write(IReadOnlyList<ChangeWrite> writes)
    {
        try
        {
            HelperProtocol.Send(_pipe, new WriteRequest(writes.Cast<RegistryWrite>().ToList()));
        }
        catch (IOException exception) when (exception is not HelperException)
        {
            throw new HelperException(HelperFailure.Unavailable, exception);
        }

        WriteReply? reply;
        try
        {
            reply = HelperProtocol.ReceiveReply(_pipe);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException)
        {
            throw new IncompleteChangeException(exception.Message, exception);
        }

        switch (reply)
        {
            case { Outcome: WriteOutcome.Done }:
                return;
            case { Outcome: WriteOutcome.Refused }:
                throw new HelperException(HelperFailure.Refused);
            case { Outcome: WriteOutcome.Conflict, Place: { } place }:
                throw new ChangeConflictException(place);
            case { Outcome: WriteOutcome.Denied }:
                throw new UnauthorizedAccessException(reply.Detail);
            case { Outcome: WriteOutcome.Failed or WriteOutcome.Conflict }:
                throw new IOException(reply.Detail);
            default:
                // It ended in the middle: nobody knows how far it came.
                throw new IncompleteChangeException(reply?.Detail ?? "");
        }
    }

    public void Dispose() => _pipe.Dispose();

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint id);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PeekNamedPipe(SafePipeHandle pipe, nint buffer, uint size, nint read, nint available, nint left);
}
