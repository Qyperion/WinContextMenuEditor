using System.ComponentModel;
using System.Diagnostics;
using System.Text;

using WinContextMenuEditor.Application.Looks;

namespace WinContextMenuEditor.Infrastructure.Windows.Looks;

/// <param name="program">A program that does what <see cref="LookProgram"/> does when it is started so.</param>
public sealed partial class LookPrograms(string program) : ILookPrograms
{
    /// <summary>The program beside this one.</summary>
    public static LookPrograms OfThisApp { get; } = new(Path.Combine(AppContext.BaseDirectory, LookProgram.File));

    public ILookProgram Start(LookRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // A library is looked for in the current folder too.
        var info = new ProcessStartInfo(program)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            WorkingDirectory = Environment.SystemDirectory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (var argument in request.Arguments)
            info.ArgumentList.Add(argument);

        try
        {
            return new Program(Process.Start(info) ?? throw new IOException());
        }
        catch (Win32Exception exception)
        {
            throw new IOException(exception.Message, exception);
        }
    }

    private sealed partial class Program(Process process) : ILookProgram
    {
        public TextReader Output => process.StandardOutput;

        public async Task<int> WaitForExitAsync()
        {
            await process.WaitForExitAsync().ConfigureAwait(false);
            return process.ExitCode;
        }

        public void Dispose()
        {
            try
            {
                process.Kill();
            }
            catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
            {
                // It has ended.
            }

            process.Dispose();
        }
    }
}
