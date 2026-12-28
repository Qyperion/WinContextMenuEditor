using Microsoft.Win32.SafeHandles;

using System.ComponentModel;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;

using WinContextMenuEditor.Infrastructure.Windows.Elevation;

namespace WinContextMenuEditor.Elevation;

/// <summary>The helper's end of the pipe: it lets in one process only, and answers it until it leaves.</summary>
/// <param name="working">Held while a request is answered: nobody is to end the process in the middle of one.</param>
internal sealed partial class HelperServer(RequestHandler handler, Lock working)
{
    private const int BufferSize = 64 * 1024;

    private const uint BothWays = 0x00000003; // PIPE_ACCESS_DUPLEX
    private const uint FirstInstance = 0x00080000;
    private const uint Overlapped = 0x40000000;
    private const uint WriteThrough = 0x80000000;
    private const uint RejectRemoteClients = 0x00000008;

    /// <param name="windowId">The only process that is answered.</param>
    /// <param name="user">The user of that process.</param>
    public HelperExit Run(string pipeName, int windowId, SecurityIdentifier user, TimeSpan timeToConnect)
    {
        NamedPipeServerStream pipe;
        try
        {
            pipe = Create(pipeName, user);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Somebody has a pipe of this name already, and the window would talk to them.
            return HelperExit.BadTalk;
        }

        using (pipe)
            return WaitFor(windowId, pipe, timeToConnect) && Answer(pipe) ? HelperExit.WindowClosed : HelperExit.BadTalk;
    }

    /// <summary>The first and only pipe of its name, open to the user and to nobody from the network.</summary>
    /// <remarks>Past .NET, which cannot turn away clients that come through the network. A program on this computer may come that way
    /// too: Windows then believes the process id it gives, and denying the network in the access list does not stop it.</remarks>
    private static unsafe NamedPipeServerStream Create(string name, SecurityIdentifier user)
    {
        var security = new PipeSecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new PipeAccessRule(user, PipeAccessRights.ReadWrite, AccessControlType.Allow));
        fixed (byte* descriptor = security.GetSecurityDescriptorBinaryForm())
        {
            var attributes = new SecurityAttributes { Size = sizeof(SecurityAttributes), Descriptor = descriptor };
            var pipe = CreateNamedPipeW($@"\\.\pipe\{name}", BothWays | Overlapped | FirstInstance | WriteThrough, RejectRemoteClients, 1, BufferSize, BufferSize, 0, &attributes);
            if (pipe.IsInvalid)
                throw new IOException(new Win32Exception(Marshal.GetLastPInvokeError()).Message);

            return new NamedPipeServerStream(PipeDirection.InOut, isAsync: true, isConnected: false, pipe);
        }
    }

    /// <summary>Sends away whoever else comes, and waits on: nobody but the window can end the helper.</summary>
    private static bool WaitFor(int windowId, NamedPipeServerStream pipe, TimeSpan time)
    {
        using var timeout = new CancellationTokenSource(time);
        while (!timeout.IsCancellationRequested)
        {
            try
            {
                pipe.WaitForConnectionAsync(timeout.Token).GetAwaiter().GetResult();
                if (GetNamedPipeClientProcessId(pipe.SafePipeHandle, out var id) && id == windowId)
                    return true;

                pipe.Disconnect();
            }
            catch (OperationCanceledException)
            {
                return false;
            }
            catch (IOException)
            {
                // It left before it was let in; the pipe has to be freed of it all the same.
                DisconnectNamedPipe(pipe.SafePipeHandle);
            }
        }

        return false;
    }

    /// <returns>False when something came that the window never says. Then nothing else from there is worth reading.</returns>
    private bool Answer(NamedPipeServerStream pipe)
    {
        try
        {
            while (HelperProtocol.ReceiveRequest(pipe) is { } request)
            {
                lock (working)
                    HelperProtocol.Send(pipe, handler.Handle(request));
            }
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (IOException)
        {
            // The window is gone, which is how every talk ends.
        }

        return true;
    }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static unsafe partial SafePipeHandle CreateNamedPipeW(
        string name, uint openMode, uint pipeMode, uint instances, uint outSize, uint inSize, uint timeout, SecurityAttributes* security);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint id);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DisconnectNamedPipe(SafePipeHandle pipe);

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct SecurityAttributes
    {
        public int Size;
        public byte* Descriptor;
        public int InheritsHandle;
    }
}
