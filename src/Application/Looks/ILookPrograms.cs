namespace WinContextMenuEditor.Application.Looks;

/// <summary>Starts the processes that run the code of extensions and commands, since none of it may run in the window.</summary>
public interface ILookPrograms
{
    /// <exception cref="IOException">Windows did not start it.</exception>
    ILookProgram Start(LookRequest request);
}

/// <summary>One such process. It is gone when this is disposed.</summary>
public interface ILookProgram : IDisposable
{
    /// <summary>What it writes: an answer on each line, the later one instead of the earlier. It ends when the process does.</summary>
    TextReader Output { get; }

    /// <returns>The exit code: 0 when nothing went wrong.</returns>
    Task<int> WaitForExitAsync();
}
