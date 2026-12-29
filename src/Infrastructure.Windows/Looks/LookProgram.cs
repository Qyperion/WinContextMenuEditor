using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Infrastructure.Windows.Com;

namespace WinContextMenuEditor.Infrastructure.Windows.Looks;

/// <summary>The program that runs the code of an extension or a command: once, in a process of its own, and then ends. It writes its answer as a line
/// of text as soon as there is one, and again when it knows more, so that a crash after that takes nothing away.</summary>
/// <remarks>It is another file than the window. The elevated helper knows the window by its file, and would take orders from whatever runs in one of
/// that name.</remarks>
public static unsafe partial class LookProgram
{
    public const string File = "WinContextMenuEditor.Look.exe";

    /// <summary>The same program for x64, which the edition for ARM64 has beside its own: Windows shows there what extensions for x64 add too, and only such a program can
    /// load them.</summary>
    public const string FileForX64 = "WinContextMenuEditor.Look.x64.exe";

    private const uint NoMessages = 0x8003; // SEM_FAILCRITICALERRORS, SEM_NOGPFAULTERRORBOX, SEM_NOOPENFILEERRORBOX
    private const uint Inherited = 1; // HANDLE_FLAG_INHERIT
    private const int StandardOutput = -11;
    private const int StandardError = -12;

    /// <returns>The exit code, when it was started with something it does not know. Otherwise it does not come back.</returns>
    public static int Run(IReadOnlyList<string> arguments) => LookRequest.TryRead(arguments, out var request) ? Run(tell => Look(request, tell)) : 2;

    /// <param name="look">Runs the code of others, and gives the exit code.</param>
    internal static int Run(Func<Action<LookAnswer>, int> look)
    {
        _ = SetErrorMode(NoMessages);

        // Whatever the code of somebody else writes there would be taken for the answer, and a program it starts would keep it open.
        var output = Console.OpenStandardOutput();
        SetHandleInformation(GetStdHandle(StandardOutput), Inherited, 0);
        SetStdHandle(StandardOutput, 0);
        SetStdHandle(StandardError, 0);
        EndWithTheWindow();

        // The shell wants a thread of this kind.
        var code = 0;
        var looking = new Thread(() => code = look(answer => output.Write(Encoding.UTF8.GetBytes(answer.ToText() + "\n"))));
        looking.SetApartmentState(ApartmentState.STA);
        looking.Start();
        looking.Join();

        // What the other code would still do while a process ends, it never does in Explorer.
        TerminateProcess(GetCurrentProcess(), (uint)code);
        return code;
    }

    private static int Look(LookRequest request, Action<LookAnswer> tell)
    {
        Marshal.ThrowExceptionForHR(OleInitialize(0));
        if (ClickedItem.Find(request.Place, request.Path, isClassic: request.Code is not LookedCode.Command) is not { } clicked)
            return LookRunner.NothingThere;

        IReadOnlyList<LookedLine> lines = [];
        var clock = Stopwatch.StartNew();
        var result = Ask(Read, out var first);
        if (result < ComCalls.Ok)
        {
            tell(new LookAnswer(first, Again: null, Marshal.GetPInvokeErrorMessage(result), []));
            return 0;
        }

        clock.Restart();
        _ = Ask(read: null, out var again);
        tell(new LookAnswer(first, again, Error: null, lines));
        return 0;

        void Read(double time, IReadOnlyList<LookedLine> found) => tell(new LookAnswer(time, Again: null, Error: null, lines = found));

        int Ask(Action<double, IReadOnlyList<LookedLine>>? read, out double time)
        {
            var created = ComCalls.Create(request.ClassId, out var made);
            time = clock.Elapsed.TotalMilliseconds;
            if (created < ComCalls.Ok)
                return created;

            time = request.Code is LookedCode.Extension ? AskedExtension.Ask(made, clicked, clock, read) : AskedCommand.Ask(made, clicked, request.Verb, clock, read);
            Marshal.Release(made);
            return ComCalls.Ok;
        }
    }

    /// <summary>The other end of the input is closed when the window ends, however it does: nobody waits for the answer then.</summary>
    private static void EndWithTheWindow()
    {
        var input = Console.OpenStandardInput();
        new Thread(() =>
        {
            while (input.ReadByte() >= 0)
            {
                // Nobody writes to it.
            }

            TerminateProcess(GetCurrentProcess(), 1);
        })
        { IsBackground = true }.Start();
    }

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint SetErrorMode(uint mode);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetStdHandle(int which, nint handle);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetStdHandle(int which);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetHandleInformation(nint handle, uint mask, uint flags);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetCurrentProcess();

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TerminateProcess(nint process, uint code);

    [LibraryImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int OleInitialize(nint reserved);
}
