
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Application.Copies;

/// <summary>A copy says what is hidden by a feature of Windows as Windows for x64 has it, whichever made it. On ARM64 the same number hides under another name, so there the two
/// names change places on the way into the file and out of it: see <see cref="VerbMarks.HiddenFeature"/>. The first version of this app, which was for x64 alone, knew nothing of
/// that on ARM64 either.</summary>
public static class CopyForProcessor
{
    private const string FirstVersion = "1.0.0";

    /// <summary>The copy as it is written.</summary>
    public static MenuCopy ForFile(MenuCopy copy) => Exchanged(copy, areKeysToo: true)!;

    /// <summary>The copy as it is meant on this computer.</summary>
    /// <param name="inFile">Nothing of it has to be checked yet.</param>
    /// <param name="isOwn">True when it was made on this computer.</param>
    public static MenuCopy? FromFile(MenuCopy? inFile, bool isOwn) => Exchanged(inFile, areKeysToo: !(isOwn && inFile?.Origin?.App == FirstVersion));

    private static MenuCopy? Exchanged(MenuCopy? copy, bool areKeysToo) => !VerbMarks.IsWindowsForArm64 || copy?.Items is null ? copy
        : copy with { Items = [.. copy.Items.Select(item => item is CopiedClassic && !areKeysToo ? item : Exchanged(item))] };

    private static CopiedItem Exchanged(CopiedItem item) => item switch
    {
        CopiedClassic { Parts: { } parts } classic => classic with { Parts = [.. parts.Select(part => part is null ? null! : part with { Key = Exchanged(part.Key) })] },
        CopiedStoreCommand { Hidden: { } marks } command => command with { Hidden = [.. marks.Select(mark => mark?.Value is null ? mark! : mark with { Value = Exchanged([mark.Value])[0] })] },
        _ => item,
    };

    private static CopiedKey Exchanged(CopiedKey key) => key is not { Values: { } values, Keys: { } keys } ? key : key with { Values = Exchanged(values), Keys = [.. keys.Select(Exchanged)] };

    private static IReadOnlyList<CopiedValue> Exchanged(IReadOnlyList<CopiedValue> values)
    {
        var taken = values.Where(value => value?.Name is { } name && VerbMarks.IsByFeature(name) && !IsMark(value)).Select(value => value.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. values.Select(value => IsMark(value) && OtherOf(value.Name) is var other && !taken.Contains(other) ? value with { Name = other } : value)];

        static bool IsMark(CopiedValue? value) => value is { Name: { } name } && VerbMarks.IsByFeature(name) && new RegistryValue(value.Type, value.Bytes ?? []).Number == VerbMarks.HiddenFeature;

        static string OtherOf(string name) => string.Equals(name, VerbMarks.HideByFeature, StringComparison.OrdinalIgnoreCase) ? VerbMarks.HideByFeatureElsewhere : VerbMarks.HideByFeature;
    }
}
