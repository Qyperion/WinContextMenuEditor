using System.Diagnostics.CodeAnalysis;

using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Application.Copies;

/// <summary>A copy says what is hidden by a feature of Windows as Windows for x64 has it, whichever made it. On ARM64 the same number hides under another name, so there the two
/// names change places on the way into the file and out of it: see <see cref="VerbMarks.HiddenFeature"/>.</summary>
public static class CopyForProcessor
{
    /// <summary>The same way there and back.</summary>
    /// <param name="copy">Nothing of it has to be checked yet.</param>
    [return: NotNullIfNotNull(nameof(copy))]
    public static MenuCopy? Exchanged(MenuCopy? copy) => !VerbMarks.IsWindowsForArm64 || copy?.Items is null ? copy : copy with { Items = [.. copy.Items.Select(Exchanged)] };

    private static CopiedItem Exchanged(CopiedItem item) => item switch
    {
        CopiedClassic { Parts: { } parts } classic => classic with { Parts = [.. parts.Select(part => part is null ? null! : part with { Key = Exchanged(part.Key) })] },
        CopiedStoreCommand { Hidden: { } marks } command => command with { Hidden = [.. marks.Select(mark => mark?.Value is null ? mark! : mark with { Value = Exchanged([mark.Value])[0] })] },
        _ => item,
    };

    private static CopiedKey Exchanged(CopiedKey key) => key is not { Values: { } values, Keys: { } keys } ? key : key with { Values = Exchanged(values), Keys = [.. keys.Select(Exchanged)] };

    private static IReadOnlyList<CopiedValue> Exchanged(IReadOnlyList<CopiedValue> values)
    {
        return [.. values.Select(value => IsMark(value) && OtherOf(value.Name) is var other && !values.Any(beside => !IsMark(beside) && Is(beside, other)) ? value with { Name = other } : value)];

        static bool IsMark(CopiedValue? value) => value is { Name: { } name } && VerbMarks.IsByFeature(name) && new RegistryValue(value.Type, value.Bytes ?? []).Number == VerbMarks.HiddenFeature;

        static string OtherOf(string name) => string.Equals(name, VerbMarks.HideByFeature, StringComparison.OrdinalIgnoreCase) ? VerbMarks.HideByFeatureElsewhere : VerbMarks.HideByFeature;

        static bool Is(CopiedValue? value, string name) => string.Equals(value?.Name, name, StringComparison.OrdinalIgnoreCase);
    }
}
