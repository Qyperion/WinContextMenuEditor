using System.Text.Json;
using System.Text.Json.Serialization;

using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Application.Looks;

/// <summary>A line of a menu.</summary>
/// <param name="Text">Empty for a line between items, and for an item that draws itself and tells nobody what.</param>
/// <param name="Entries">Those of the submenu it opens.</param>
public sealed record LookedLine(string Text, bool IsSeparator, bool IsGray, IconPixels? Icon, IReadOnlyList<LookedLine> Entries);

/// <summary>What the code of an extension or of a command answered.</summary>
/// <param name="First">How long it took when nothing of it was loaded yet, in milliseconds.</param>
/// <param name="Again">How long it took right after that; null while that is not known.</param>
/// <param name="Error">Why Windows could not load it, as Windows says it; null when it could.</param>
public sealed record LookAnswer(double First, double? Again, string? Error, IReadOnlyList<LookedLine> Lines)
{
    private const int MostLines = 1000;
    private const int LongestText = 1024;
    private const int LargestIcon = 256;

    /// <summary>True when the menu shows nothing of it: a line between items needs items.</summary>
    [JsonIgnore]
    public bool AddsNothing => Lines.All(line => line.IsSeparator);

    public string ToText() => JsonSerializer.Serialize(this with { Error = Error is null ? null : Cut(Error), Lines = FirstOf(Lines, MostLines) }, LookJson.Default.LookAnswer);

    /// <summary>The process it comes from runs the code of somebody else, so it may be anything.</summary>
    /// <returns>Null for what is no answer.</returns>
    public static LookAnswer? Parse(string text)
    {
        try
        {
            return JsonSerializer.Deserialize(text, LookJson.Default.LookAnswer) is { } answer && IsTime(answer.First) && (answer.Again is not { } again || IsTime(again))
                && answer.Error is not { Length: > LongestText } && AreLines(answer.Lines, MostLines) >= 0 ? answer : null;
        }
        catch (JsonException)
        {
            return null;
        }

        static bool IsTime(double time) => double.IsFinite(time) && time >= 0;
    }

    /// <summary>With more lines, or a longer text in one of them, all of it would be refused.</summary>
    private static List<LookedLine> FirstOf(IReadOnlyList<LookedLine> lines, int most)
    {
        List<LookedLine> first = [];
        foreach (var line in lines)
        {
            if (most-- == 0)
                break;

            var entries = FirstOf(line.Entries, most);
            first.Add(line with { Text = Cut(line.Text), Entries = entries });
            most -= CountOf(entries);
        }

        return first;

        static int CountOf(IReadOnlyList<LookedLine> lines) => lines.Sum(line => 1 + CountOf(line.Entries));
    }

    private static string Cut(string text) => text.Length > LongestText ? text[..LongestText] : text;

    /// <returns>How many more there may be; less than none when one of them cannot be shown.</returns>
    private static int AreLines(IReadOnlyList<LookedLine> lines, int most)
    {
        foreach (var line in lines)
        {
            if (line is null || line.Text.Length > LongestText || line.Icon is { } icon && !IsIcon(icon))
                return -1;

            most = AreLines(line.Entries, most - 1);
            if (most < 0)
                return most;
        }

        return most;
    }

    private static bool IsIcon(IconPixels icon) =>
        icon is { Width: > 0 and <= LargestIcon, Height: > 0 and <= LargestIcon } && icon.Bgra.Length == icon.Width * icon.Height * 4;
}

[JsonSourceGenerationOptions(
    AllowDuplicateProperties = false,
    MaxDepth = 32,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(LookAnswer))]
internal sealed partial class LookJson : JsonSerializerContext;
