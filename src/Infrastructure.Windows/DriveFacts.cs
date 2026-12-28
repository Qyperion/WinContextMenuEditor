using Microsoft.Win32.SafeHandles;

using System.Runtime.InteropServices;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>How a disk is connected, as Windows numbers it (STORAGE_BUS_TYPE).</summary>
internal enum StorageBus
{
    Unknown = 0,
    Scsi = 1,
    Atapi = 2,
    Ata = 3,
    FireWire = 4,
    FibreChannel = 6,
    Usb = 7,
    Raid = 8,
    OnNetwork = 9, // iSCSI
    Sas = 10,
    Sata = 11,
    SdCard = 12,
    Mmc = 13,
    ImageFile = 15,
    StorageSpaces = 16,
    Nvme = 17,
    Ufs = 19,
}

/// <summary>What Windows tells of the drive that has a letter now.</summary>
/// <param name="HasWindows">True for the one that Windows itself runs from: as long as it does, no other can have the letter.</param>
/// <param name="Bus">Null when nobody knows: for a letter that stands for a folder, for one on several disks, or when Windows does not say.</param>
/// <param name="CanBePulledOut">True when Windows expects the disk to be taken away while the computer runs.</param>
internal sealed partial record DriveFacts(DriveType Type, bool HasWindows, StorageBus? Bus, bool CanBePulledOut)
{
    private const uint QueryProperty = 0x2D1400; // IOCTL_STORAGE_QUERY_PROPERTY
    private const uint GetHotPlugInfo = 0x2D0C14; // IOCTL_STORAGE_GET_HOTPLUG_INFO

    /// <summary>True when what is not on the drive now was not on another one that had the same letter. A disk in a case of its own is one that is
    /// fixed for Windows, but only its letter stays.</summary>
    public bool IsBuiltIn => HasWindows
        || (Type is DriveType.Fixed && !CanBePulledOut
            && Bus is StorageBus.Scsi or StorageBus.Ata or StorageBus.Raid or StorageBus.Sas or StorageBus.Sata or StorageBus.Mmc or StorageBus.StorageSpaces or StorageBus.Nvme or StorageBus.Ufs);

    /// <param name="root">Such as <c>C:\</c>.</param>
    public static DriveFacts Of(string root)
    {
        var type = TypeOf(root);
        var hasWindows = string.Equals(root, Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase);

        // Without any rights the drive can still be asked what it is.
        using var drive = type is DriveType.Fixed ? CreateFileW($@"\\.\{root[..2]}", access: 0, share: 0x7, security: 0, creation: 3, flags: 0, template: 0) : null; // OPEN_EXISTING
        return drive is { IsInvalid: false }
            ? new DriveFacts(type, hasWindows, BusOf(drive), CanBePulledOutOf(drive))
            : new DriveFacts(type, hasWindows, Bus: null, CanBePulledOut: false);
    }

    private static DriveType TypeOf(string root)
    {
        try
        {
            return new DriveInfo(root).DriveType;
        }
        catch (ArgumentException)
        {
            return DriveType.Unknown;
        }
    }

    private static unsafe StorageBus? BusOf(SafeFileHandle drive)
    {
        const int place = 28, longest = 1024; // where BusType is in STORAGE_DEVICE_DESCRIPTOR; the names after it are of no interest

        var query = stackalloc int[3]; // STORAGE_PROPERTY_QUERY of StorageDeviceProperty, all of it zero
        new Span<int>(query, 3).Clear();
        var answer = stackalloc byte[longest];
        return DeviceIoControl(drive, QueryProperty, query, 3 * sizeof(int), answer, longest, out var length, 0) && length >= place + sizeof(int)
            ? (StorageBus)(*(int*)(answer + place))
            : null;
    }

    private static unsafe bool CanBePulledOutOf(SafeFileHandle drive)
    {
        HotPlugInfo info;
        return DeviceIoControl(drive, GetHotPlugInfo, null, 0, &info, sizeof(HotPlugInfo), out _, 0) && (info.HasRemovableMedia | info.HasPluggableMedia | info.IsPluggable) != 0;
    }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial SafeFileHandle CreateFileW(string name, uint access, uint share, nint security, uint creation, uint flags, nint template);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool DeviceIoControl(SafeFileHandle device, uint code, void* input, int inputLength, void* output, int outputLength, out int length, nint overlapped);

    /// <summary>STORAGE_HOTPLUG_INFO</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct HotPlugInfo
    {
        public uint Size;
        public byte HasRemovableMedia;
        public byte HasPluggableMedia;
        public byte IsPluggable;
        public byte OverridesWriteCache;
    }
}
