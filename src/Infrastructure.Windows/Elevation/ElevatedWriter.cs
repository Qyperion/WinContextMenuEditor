using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Infrastructure.Windows.Elevation;

/// <summary>Writes for all users through a helper with administrator rights. It is started for the first write and stays until
/// the window closes, so Windows asks the user once.</summary>
public sealed partial class ElevatedWriter : IChangeWriter, IDisposable
{
    private const int CancelledByUser = 1223;

    private static readonly TimeSpan StartTime = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan OneTry = TimeSpan.FromMilliseconds(250);

    private readonly Lock _lock = new();
    private readonly string _folder;
    private readonly Func<ProcessStartInfo, Process?> _start;

    private HelperClient? _helper;

    public ElevatedWriter(string folder)
        : this(folder, Process.Start)
    {
    }

    internal ElevatedWriter(string folder, Func<ProcessStartInfo, Process?> start) => (_folder, _start) = (folder, start);

    /// <summary>The helper beside this program.</summary>
    public static ElevatedWriter OfThisApp { get; } = new(AppContext.BaseDirectory);

    /// <summary>False when the next write brings no question from Windows: the helper is running, or nobody is ever asked on this
    /// computer.</summary>
    public bool WillAsk
    {
        get
        {
            // Whoever is writing has a helper, and may keep it for long.
            if (Environment.IsPrivilegedProcess || !_lock.TryEnter())
                return false;

            try
            {
                return _helper is not { IsThere: true };
            }
            finally
            {
                _lock.Exit();
            }
        }
    }

    /// <summary>False when a program without administrator rights could put another file in the place of the helper.</summary>
    public bool IsProtected => FolderRights.KeepOthersOut(_folder, HelperProtocol.HelperFile, HelperProtocol.WindowFile);

    /// <exception cref="HelperException"/>
    /// <inheritdoc/>
    public void Write(IReadOnlyList<ChangeWrite> writes)
    {
        lock (_lock)
        {
            for (var isNew = _helper is null; ; isNew = true)
            {
                _helper ??= Start();
                try
                {
                    _helper.Write(writes);
                    return;
                }
                catch (Exception exception) when (exception is IncompleteChangeException or HelperException { Failure: HelperFailure.Unavailable })
                {
                    // It may be gone: an installer that is given up has ended it, and left the window open. The next write starts another one.
                    _helper.Dispose();
                    _helper = null;

                    // What did not come whole through the pipe is no request to the helper, so nothing of it was written.
                    if (isNew || exception is IncompleteChangeException)
                        throw;
                }
            }
        }
    }

    public void Dispose() => _helper?.Dispose();

    private HelperClient Start()
    {
        var pipe = Guid.NewGuid();
        using var process = Run(pipe);
        try
        {
            for (var started = Stopwatch.StartNew(); started.Elapsed < StartTime && !process.HasExited;)
            {
                if (HelperClient.Connect(HelperProtocol.PipeName(pipe), process.Id, OneTry) is { } helper)
                    return helper;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new HelperException(HelperFailure.Unavailable, exception);
        }

        throw new HelperException(process.HasExited && process.ExitCode == (int)HelperExit.NoRights ? HelperFailure.NoRights : HelperFailure.Unavailable);
    }

    private Process Run(Guid pipe)
    {
        var start = new ProcessStartInfo(Path.Combine(_folder, HelperProtocol.HelperFile))
        {
            Arguments = string.Create(CultureInfo.InvariantCulture, $"{Environment.ProcessId} {pipe:N}"),
            UseShellExecute = true,
            Verb = "runas",
            WorkingDirectory = Environment.SystemDirectory,
        };
        try
        {
            return _start(start) ?? throw new HelperException(HelperFailure.Unavailable);
        }
        catch (Win32Exception exception)
        {
            throw new HelperException(exception.NativeErrorCode == CancelledByUser ? HelperFailure.Declined : HelperFailure.Unavailable, exception);
        }
    }
}
