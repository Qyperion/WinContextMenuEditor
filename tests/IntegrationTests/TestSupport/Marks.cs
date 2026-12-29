using System.Runtime.InteropServices;

namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>The mark that hides a command by a feature of Windows. Its code takes the feature for switched on only where the processor is x64.</summary>
internal static class Marks
{
    public const int Feature = 0x639bc8;

    public static string OfFeature { get; } = RuntimeInformation.OSArchitecture is Architecture.Arm64 ? "ShowBasedOnVelocityId" : "HideBasedOnVelocityId";
}
