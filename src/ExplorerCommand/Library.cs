using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows.Com;

namespace WinContextMenuEditor.ExplorerCommand;

/// <summary>What Windows calls in the library.</summary>
internal static class Library
{
    [UnmanagedCallersOnly(EntryPoint = "DllGetClassObject")]
    private static unsafe int GetClassObject(Guid* classId, Guid* interfaceId, nint* factory)
    {
        *factory = 0;
        try
        {
            return *classId == OwnPackage.Class ? ComCalls.Give(new MenuFactory(), *interfaceId, out *factory) : ComCalls.ClassNotAvailable;
        }
        catch (Exception exception)
        {
            return exception.HResult;
        }
    }

    /// <summary>A library of .NET stays until its process ends. That is soon: Windows ends it when nobody holds a menu.</summary>
    [UnmanagedCallersOnly(EntryPoint = "DllCanUnloadNow")]
    private static int CanUnloadNow() => ComCalls.False;
}

[GeneratedComClass]
internal sealed partial class MenuFactory : IClassFactory
{
    public int CreateInstance(nint outer, in Guid interfaceId, out nint instance)
    {
        instance = 0;
        if (outer != 0)
            return ComCalls.NoAggregation;

        try
        {
            return ComCalls.Give(new MenuRoot(), interfaceId, out instance);
        }
        catch (Exception exception)
        {
            return exception.HResult;
        }
    }

    public int LockServer(int isLocked) => ComCalls.Ok;
}
