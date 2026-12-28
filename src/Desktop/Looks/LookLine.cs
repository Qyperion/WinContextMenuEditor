using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Desktop.Items;

namespace WinContextMenuEditor.Desktop.Looks;

/// <summary>A line of the menu that an extension or an app adds. Those of a submenu are under the one that opens it, moved in.</summary>
internal sealed partial class LookLine
{
    private const double StepIn = 24;
    private const double GrayOpacity = 0.55;

    /// <summary>More would say nothing new.</summary>
    private const int MostLines = 60;

    private readonly LookedLine _line;
    private readonly int _depth;

    private LookLine(LookedLine line, int depth) => (_line, _depth) = (line, depth);

    public string Text => _line.Text.Length > 0 || _line.IsSeparator ? _line.Text : UiText.LookLineDrawn;

    /// <summary>What a screen reader says.</summary>
    public string FullText
    {
        get
        {
            var text = HasEntries ? UiText.LookLineOpens(Text) : Text;
            return IsItem && _line.IsGray ? UiText.LookLineGray(text) : text;
        }
    }

    public bool IsItem => !_line.IsSeparator;

    /// <summary>True for an item that is not in a submenu.</summary>
    public bool IsTopItem => IsItem && _depth == 0;

    public bool IsSeparator => _line.IsSeparator;

    public bool HasEntries => _line.Entries.Count > 0;

    public double Opacity => _line.IsGray ? GrayOpacity : 1;

    public Thickness Margin => new(_depth * StepIn, 0, 0, 0);

    public ImageSource? Icon => field ??= _line.Icon is { } pixels ? IconImages.Of(pixels) : null;

    /// <returns>The lines, and how many are left out.</returns>
    public static (List<LookLine> Lines, int LeftOut) Of(IReadOnlyList<LookedLine> lines)
    {
        var all = In(lines, depth: 0).ToList();
        return (all[..Math.Min(all.Count, MostLines)], Math.Max(all.Count - MostLines, 0));
    }

    /// <summary>A menu draws no line where nothing is above or below it.</summary>
    private static IEnumerable<LookLine> In(IReadOnlyList<LookedLine> lines, int depth)
    {
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            if (line.IsSeparator && (index == 0 || index == lines.Count - 1 || lines[index - 1].IsSeparator))
                continue;

            yield return new LookLine(line, depth);
            foreach (var entry in In(line.Entries, depth + 1))
                yield return entry;
        }
    }
}
