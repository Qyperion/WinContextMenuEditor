using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace WinContextMenuEditor.Infrastructure.Windows.Com;

/// <summary>The few words of COM that this app speaks.</summary>
internal static partial class ComCalls
{
    public const int Ok = 0;
    public const int False = 1;
    public const int NotImplemented = unchecked((int)0x80004001);
    public const int NoInterface = unchecked((int)0x80004002);
    public const int Failed = unchecked((int)0x80004005);
    public const int NoAggregation = unchecked((int)0x80040110);
    public const int ClassNotAvailable = unchecked((int)0x80040111);

    private const uint AnyServer = 0x17; // CLSCTX_ALL

    public static readonly Guid Unknown = new("00000000-0000-0000-C000-000000000046");

    private static readonly StrategyBasedComWrappers Wrappers = new();

    /// <summary>Nothing that goes wrong here may reach the process that shows the menu.</summary>
    public static int Guard(Func<int> action)
    {
        try
        {
            return action();
        }
        catch (Exception exception)
        {
            return exception.HResult < 0 ? exception.HResult : Failed;
        }
    }

    public static int Give(object instance, in Guid interfaceId, out nint pointer)
    {
        var unknown = Wrappers.GetOrCreateComInterfaceForObject(instance, CreateComInterfaceFlags.None);
        try
        {
            return Marshal.QueryInterface(unknown, interfaceId, out pointer);
        }
        finally
        {
            Marshal.Release(unknown);
        }
    }

    /// <summary>A text the caller frees.</summary>
    public static nint Text(string text) => Marshal.StringToCoTaskMemUni(text);

    public static string? TakeText(nint text)
    {
        try
        {
            return Marshal.PtrToStringUni(text);
        }
        finally
        {
            Marshal.FreeCoTaskMem(text);
        }
    }

    /// <summary>Calls an object of somebody else, and lets it go.</summary>
    /// <param name="pointer">Stays the caller's.</param>
    /// <returns>The default when there is no such object, or it does not know the interface.</returns>
    public static TResult? Ask<T, TResult>(nint pointer, Func<T, TResult?> question)
        where T : class
    {
        if (pointer == 0 || Marshal.QueryInterface(pointer, typeof(T).GUID, out var asked) != Ok)
            return default;

        var instance = Wrappers.GetOrCreateObjectForComInstance(asked, CreateObjectFlags.UniqueInstance);
        Marshal.Release(asked);
        try
        {
            return question((T)instance);
        }
        finally
        {
            ((ComObject)instance).FinalRelease();
        }
    }

    /// <summary>The same for an object this library was given to keep.</summary>
    public static TResult? Take<T, TResult>(nint pointer, Func<T, TResult?> question)
        where T : class
    {
        try
        {
            return Ask(pointer, question);
        }
        finally
        {
            if (pointer != 0)
                Marshal.Release(pointer);
        }
    }

    /// <summary>Makes an object of a class, wherever its code runs. Unlike the shell, this does not look into the list of blocked classes.</summary>
    public static int Create(in Guid classId, out nint made) => CoCreateInstance(classId, 0, AnyServer, Unknown, out made);

    [LibraryImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int CoCreateInstance(in Guid classId, nint outer, uint context, in Guid interfaceId, out nint made);
}
