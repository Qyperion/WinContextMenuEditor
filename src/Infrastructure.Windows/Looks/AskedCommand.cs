using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows.Com;

namespace WinContextMenuEditor.Infrastructure.Windows.Looks;

/// <summary>Asks a command of a package, or the class that gives a command of the classic menu its text, for that and for its submenu, the way
/// Explorer asks it. It is never started.</summary>
internal static unsafe partial class AskedCommand
{
    private const uint IsGray = 0x1; // ECS_DISABLED
    private const uint IsHidden = 0x2; // ECS_HIDDEN
    private const uint HasEntries = 0x1; // ECF_HASSUBCOMMANDS
    private const uint IsLine = 0x8; // ECF_ISSEPARATOR
    private const int Deepest = 4;
    private const int MostEntries = 200;
    private const int WidthOfIcon = 49; // SM_CXSMICON
    private const uint ToRead = 0; // STGM_READ

    private static readonly Guid PropertyBag = new("55272A00-42CB-11CE-8135-00AA004BB851");

    private sealed record Answer(string Text, bool IsSeparator, bool IsGray, string? Icon, List<Answer> Entries);

    /// <param name="verb">The name of the key the class stands behind; empty for a command of a package.</param>
    /// <param name="read">See <see cref="AskedExtension.Ask"/>.</param>
    /// <returns>How long the menu waits for it, in milliseconds. It asks for all of a submenu at once, before that is opened.</returns>
    public static double Ask(nint command, ClickedItem clicked, string verb, Stopwatch clock, Action<double, IReadOnlyList<LookedLine>>? read)
    {
        ComCalls.Ask<IObjectWithSite, object>(command, asked => asked.SetSite(clicked.Site));
        if (verb.Length > 0)
            Initialize(command, clicked, verb);
        var answer = Ask(command, clicked.Items, isStateLast: verb.Length > 0, depth: 1);
        ComCalls.Ask<IObjectWithSite, object>(command, asked => asked.SetSite(0));
        var time = clock.Elapsed.TotalMilliseconds;

        read?.Invoke(time, answer is null ? [] : new[] { Line(answer) });
        return time;
    }

    /// <summary>A class that stands behind several commands learns here which of them it is, and may read more in its key.</summary>
    private static void Initialize(nint command, ClickedItem clicked, string verb)
    {
        fixed (char* name = verb, key = $@"shell\{verb}")
        {
            var isThere = SHCreatePropertyBagOnRegKey(clicked.Key, key, ToRead, PropertyBag, out var values) >= ComCalls.Ok;
            var start = (nint)name;
            ComCalls.Ask<IInitializeCommand, object>(command, asked => asked.Initialize(start, values));
            if (isThere)
                Marshal.Release(values);
        }
    }

    /// <param name="isStateLast">True for the order of the classic menu, which wants to know all the rest of what is hidden too.</param>
    private static Answer? Ask(nint command, nint items, bool isStateLast, int depth) => ComCalls.Ask<IExplorerCommand, Answer>(command, asked =>
    {
        var state = isStateLast ? 0 : StateOf(asked);
        if ((state & IsHidden) != 0)
            return null;

        var flags = asked.GetFlags(out var told) >= ComCalls.Ok ? told : 0;
        var text = asked.GetTitle(items, out var title) >= ComCalls.Ok ? ComCalls.TakeText(title) : null;
        if (text is null && (flags & IsLine) == 0)
            return null;

        var icon = asked.GetIcon(items, out var path) >= ComCalls.Ok ? ComCalls.TakeText(path) : null;
        if (isStateLast)
            state = StateOf(asked);
        if ((state & IsHidden) != 0)
            return null;

        var entries = (flags & HasEntries) != 0 && depth < Deepest && asked.EnumSubCommands(out var found) >= ComCalls.Ok ? found : 0;
        return new Answer(
            text ?? "", (flags & IsLine) != 0, (state & IsGray) != 0, icon, ComCalls.Take<IEnumExplorerCommand, List<Answer>>(entries, list => EntriesOf(list, items, isStateLast, depth + 1)) ?? []);

        uint StateOf(IExplorerCommand line) => line.GetState(items, mayBeSlow: 1, out var shown) >= ComCalls.Ok ? shown : 0;
    });

    private static List<Answer> EntriesOf(IEnumExplorerCommand list, nint items, bool isStateLast, int depth)
    {
        List<Answer> entries = [];
        nint entry;
        for (var count = 0; count < MostEntries && list.Next(1, &entry, null) == ComCalls.Ok; count++)
        {
            var asked = entry;
            if (Ask(asked, items, isStateLast, depth) is { } answer)
                entries.Add(answer);
            if (asked != 0)
                Marshal.Release(asked);
        }

        return entries;
    }

    private static LookedLine Line(Answer answer) => new(LookedMenu.Shown(answer.Text), answer.IsSeparator, answer.IsGray, IconOf(answer.Icon), answer.Entries.ConvertAll(Line));

    /// <param name="stored"><c>file,index</c>, the index optional.</param>
    private static IconPixels? IconOf(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored))
            return null;

        var (file, index) = stored.LastIndexOf(',') is > 0 and var comma && int.TryParse(stored.AsSpan(comma + 1), CultureInfo.InvariantCulture, out var number)
            ? (stored[..comma], number)
            : (stored, 0);
        return new ModuleIcons().Load(new ModuleIcon(Environment.ExpandEnvironmentVariables(file.Trim().Trim('"')), index), GetSystemMetrics(WidthOfIcon));
    }

    /// <remarks>The library has no name for it, only this number.</remarks>
    [LibraryImport("shlwapi.dll", EntryPoint = "#471")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SHCreatePropertyBagOnRegKey(nint key, char* name, uint mode, in Guid interfaceId, out nint made);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetSystemMetrics(int metric);
}
