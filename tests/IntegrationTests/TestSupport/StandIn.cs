using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

using WinContextMenuEditor.Infrastructure.Windows.Com;

namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>Puts an object of a test in the place of a class inside of this process, without a word in the registry. So Windows itself can be seen
/// asking it.</summary>
internal static unsafe partial class StandIn
{
    private const uint InThisProcess = 1; // CLSCTX_INPROC_SERVER
    private const uint ForEveryCall = 1; // REGCLS_MULTIPLEUSE
    private const int ProgramClass = 20; // ASSOCSTR_PROGID

    private static readonly Guid Associations = new("FAADFC40-B777-4B69-AA81-77035EF0E6E8");

    /// <param name="action">Runs while the object is in that place, for the apartment of this thread.</param>
    public static void For(Guid classId, object instance, Action action)
    {
        Marshal.ThrowExceptionForHR(ComCalls.Give(new Factory(instance), typeof(IClassFactory).GUID, out var factory));
        Marshal.ThrowExceptionForHR(CoRegisterClassObject(classId, factory, InThisProcess, ForEveryCall, out var registration));
        try
        {
            action();
        }
        finally
        {
            Marshal.ThrowExceptionForHR(CoRevokeClassObject(registration));
            Marshal.Release(factory);
        }
    }

    /// <summary>What a site is good for, in words.</summary>
    public static string SiteOf(nint site) => site == 0 ? "site is gone" : $"site that knows of the type {TypeOf(site)}";

    private static string TypeOf(nint site)
    {
        nint found = 0;
        ComCalls.Ask<Infrastructure.Windows.Com.IServiceProvider, object>(site, services => services.QueryService(Associations, typeof(IQueryAssociations).GUID, out found));
        return ComCalls.Take<IQueryAssociations, string>(found, types =>
        {
            var name = stackalloc char[512];
            var length = 512u;
            var result = types.GetString(0, ProgramClass, 0, name, ref length);
            return result >= ComCalls.Ok ? new string(name) : $"0x{result:X8}";
        }) ?? "nothing";
    }

    [LibraryImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int CoRegisterClassObject(in Guid classId, nint factory, uint context, uint flags, out uint registration);

    [LibraryImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int CoRevokeClassObject(uint registration);

    [GeneratedComClass]
    internal sealed partial class Factory(object instance) : IClassFactory
    {
        public int CreateInstance(nint outer, in Guid interfaceId, out nint made) => ComCalls.Give(instance, interfaceId, out made);

        public int LockServer(int isLocked) => ComCalls.Ok;
    }
}
