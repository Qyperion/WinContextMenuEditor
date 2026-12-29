using System.ComponentModel;
using System.Diagnostics;
using System.Text;

using WinContextMenuEditor.Application.Looks;

namespace WinContextMenuEditor.Infrastructure.Windows.Looks;

/// <param name="program">A program that does what <see cref="LookProgram"/> does when it is started so.</param>
/// <param name="forX64">The same for x64, where the other one is for ARM64; null when there is none.</param>
public sealed partial class LookPrograms(string program, string? forX64 = null) : ILookPrograms
{
    /// <summary>The programs beside this one. Only the edition for ARM64 has two.</summary>
    public static LookPrograms OfThisApp { get; } = new(
        Path.Combine(AppContext.BaseDirectory, LookProgram.File),
        Path.Combine(AppContext.BaseDirectory, LookProgram.FileForX64) is var other && File.Exists(other) ? other : null);

    public ILookProgram Start(LookRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // A library is looked for in the current folder too.
        var info = new ProcessStartInfo(request.IsEmulated && forX64 is not null ? forX64 : program)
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
