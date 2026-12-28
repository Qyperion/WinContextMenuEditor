using AwesomeAssertions;

using System.Runtime.InteropServices;

using WinContextMenuEditor.Infrastructure.Windows;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Windows;

/// <summary>What a window hears of files that are dragged over it, called the way a program calls it that drags them.</summary>
public sealed unsafe partial class FileDropsTests : IDisposable
{
    private const uint Copy = 1;
    private const uint CopyMoveLink = 7;
    private const uint Link = 4;

    private readonly string _root = Directory.CreateTempSubdirectory("WinContextMenuEditor.Tests.").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Files_AreToldByTheirPaths_AndAnythingElseIsNamedToBeNone()
    {
        // Arrange
        string[] paths = [Path.Combine(_root, "Мій файл.txt"), Path.Combine(_root, "folder")];
        File.WriteAllText(paths[0], "");
        Directory.CreateDirectory(paths[1]);
        List<string> told = [];

        // Act
        InApartment(() =>
        {
            var window = CreateWindowExW(0, "STATIC", null, 0, 0, 0, 0, 0, parent: -3, 0, 0, 0); // HWND_MESSAGE
            var isWatched = FileDrops.Watch(window, isOver => told.Add(isOver ? "over" : "gone"), dropped => told.Add(string.Join('|', dropped)));
            told.Add($"watched {isWatched}");
            Drop(window, paths, CopyMoveLink);
            Drop(window, ["::{645FF040-5081-101B-9F08-00AA002F954E}"], Copy); // the Recycle Bin
            _ = RevokeDragDrop(window);
            DestroyWindow(window);
        });

        // Assert
        told.Should().Equal("watched True", "over", "gone", string.Join('|', paths), "effect 4", "over", "gone", "", "effect 1");

        void Drop(nint window, string[] names, uint allowed)
        {
            var target = GetPropW(window, "OleDropTargetInterface");
            var data = DataOf(names);
            var effect = allowed;
            Check(((delegate* unmanaged<nint, nint, uint, long, uint*, int>)Method(target, 3))(target, data, 0, 0, &effect));
            effect = allowed;
            Check(((delegate* unmanaged<nint, uint, long, uint*, int>)Method(target, 4))(target, 0, 0, &effect));
            effect.Should().Be((allowed & Link) != 0 ? Link : Copy);
            effect = allowed;
            Check(((delegate* unmanaged<nint, nint, uint, long, uint*, int>)Method(target, 6))(target, data, 0, 0, &effect));
            told.Add($"effect {effect}");
            Marshal.Release(data);
        }
    }

    private static nint DataOf(string[] names)
    {
        var items = Array.ConvertAll(names, name =>
        {
            Check(SHParseDisplayName(name, 0, out var item, 0, out _));
            return item;
        });
        var folder = ILClone(items[0]);
        ILRemoveLastID(folder);
        Check(SHCreateDataObject(folder, (uint)items.Length, Array.ConvertAll(items, ILFindLastID), 0, new Guid("0000010E-0000-0000-C000-000000000046"), out var data));
        Marshal.FreeCoTaskMem(folder);
        Array.ForEach(items, Marshal.FreeCoTaskMem);
        return data;
    }

    private static void InApartment(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() => failure = Record.Exception(action));
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null)
            throw new InvalidOperationException(failure.Message, failure);
    }

    private static void* Method(nint instance, int index) => (*(void***)instance)[index];

    private static void Check(int result) => Marshal.ThrowExceptionForHR(result);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint CreateWindowExW(uint style, string windowClass, string? name, uint kind, int x, int y, int width, int height, nint parent, nint menu, nint module, nint parameter);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(nint window);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetPropW(nint window, string name);

    [LibraryImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RevokeDragDrop(nint window);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHParseDisplayName(string name, nint context, out nint item, uint wanted, out uint attributes);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHCreateDataObject(nint folder, uint count, nint[] items, nint inner, in Guid type, out nint data);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint ILClone(nint item);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ILRemoveLastID(nint item);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint ILFindLastID(nint item);
}
