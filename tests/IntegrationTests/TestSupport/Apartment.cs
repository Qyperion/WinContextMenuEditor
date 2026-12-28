using AwesomeAssertions;

using System.Runtime.InteropServices;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>A thread of the kind that the shell and its extensions want.</summary>
internal static partial class Apartment
{
    public static void Run(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() => failure = Record.Exception(() =>
        {
            Marshal.ThrowExceptionForHR(OleInitialize(0));
            action();
        }));
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure.Should().BeNull();
    }

    [LibraryImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int OleInitialize(nint reserved);
}
