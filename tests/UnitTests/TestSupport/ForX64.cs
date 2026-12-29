using System.Runtime.CompilerServices;

using WinContextMenuEditor.Application.Catalog;

namespace WinContextMenuEditor.UnitTests.TestSupport;

/// <summary>The menus of these tests are made up, and are those of Windows for x64 on whichever computer they run.</summary>
internal static class ForX64
{
    [ModuleInitializer]
    internal static void Set() => VerbMarks.IsWindowsForArm64 = false;
}
