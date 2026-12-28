using System.Text;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.ModernMenu;

/// <summary>What a program would get of a command, for something that might be clicked. A quotation mark too few or too many is seen
/// nowhere else before the command is used.</summary>
/// <param name="Clicked">Made-up paths.</param>
/// <param name="Arguments">Each as the program sees it.</param>
/// <param name="InClassicMenu">What the program gets in the classic menu, for the first of the paths; null when that is not another way to write the same
/// arguments, or when the command is not in both menus.</param>
public sealed record StartPreview(IReadOnlyList<string> Clicked, string Program, IReadOnlyList<string> Arguments, IReadOnlyList<string>? InClassicMenu = null)
{
    private const string Folder = @"C:\Example";

    /// <param name="places">What the command is for; the first of them is taken.</param>
    /// <param name="menus">Only in the modern menu a program gets several items at once.</param>
    /// <returns>Null when there is no program yet.</returns>
    public static StartPreview? Of(CommandSettings settings, IReadOnlyList<MenuPlace> places, CommandMenus menus)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(places);

        if (settings.Line.Program.Length == 0)
            return null;

        var place = places.Count > 0 ? places[0] : MenuPlace.AllFiles;
        var isTogether = settings.SelectionLimit is SelectionLimit.Together && menus.HasFlag(CommandMenus.Modern) && !place.IsBackground;
        var clicked = SamplesOf(place, settings.Files).Take(isTogether ? 2 : 1).Select(path => new SelectedItem(path, place)).ToList();
        var launch = LaunchFor(settings, clicked);
        var preview = new StartPreview([.. clicked.Select(item => item.Path)], launch.Program, CommandLine.IsProgram(settings.Line.Program) ? SplitAsRead(launch) : []);
        if (preview.Arguments.Count == 0 || !menus.HasFlag(CommandMenus.Classic))
            return preview;

        // Windows cannot double the backslash at the end of a path, so there the path is written in another way.
        var inClassic = SplitAsRead(LaunchFor(settings with { SelectionLimit = SelectionLimit.One, Line = settings.Line with { Arguments = settings.Line.ArgumentsFor(place) } }, clicked[..1]));
        return menus is CommandMenus.Classic ? preview with { Arguments = inClassic }
            : inClassic.SequenceEqual(SplitAsRead(LaunchFor(settings, clicked[..1]))) ? preview
            : preview with { InClassicMenu = inClassic };

        static IReadOnlyList<string> SplitAsRead(Launch launch) => Split(launch.Arguments, isForPrompt: CommandPrompt.IsItself(launch.Program));

        static Launch LaunchFor(CommandSettings settings, List<SelectedItem> items) => Launch.Of(settings, new Selection(items, items.Count)).First();
    }

    /// <summary>Takes the arguments apart as programs do, by the rules of the C and the .NET runtime.</summary>
    public static IReadOnlyList<string> Split(string arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        return Split(arguments, isForPrompt: false);
    }

    /// <param name="isForPrompt">True for a line that cmd reads. Of the backslashes before a quotation mark it leaves out none, and the programs it starts leave out half
    /// of them.</param>
    private static List<string> Split(string arguments, bool isForPrompt)
    {
        List<string> found = [];
        var (text, isQuoted, isWord) = (new StringBuilder(), false, false);
        for (var index = 0; index < arguments.Length; index++)
        {
            var backslashes = 0;
            while (index < arguments.Length && arguments[index] is '\\')
                (backslashes, index) = (backslashes + 1, index + 1);

            var letter = index < arguments.Length ? arguments[index] : '\0';
            isWord |= backslashes > 0;
            text.Append('\\', letter is not '"' ? backslashes : isForPrompt ? (backslashes + 1) / 2 : backslashes / 2);
            if (letter is '"' && backslashes % 2 == 1 && !isForPrompt)
            {
                text.Append(letter);
            }
            else if (letter is '"')
            {
                isWord = true;
                // A pair within quotation marks is one that belongs to the argument.
                if (isQuoted && index + 1 < arguments.Length && arguments[index + 1] is '"')
                    text.Append(arguments[index++]);
                else
                    isQuoted = !isQuoted;
            }
            else if (!isQuoted && letter is ' ' or '\t' or '\0')
            {
                if (isWord)
                    found.Add(text.ToString());
                (isWord, _) = (false, text.Clear());
            }
            else if (letter is not '\0')
            {
                isWord = true;
                text.Append(letter);
            }
        }

        if (isWord)
            found.Add(text.ToString());
        return found;
    }

    private static IEnumerable<string> SamplesOf(MenuPlace place, FileFilter files)
    {
        var extension = files.Extensions.Count > 0 ? files.Extensions[0] : place is { IsFileType: true, ClassKey: var key } && key.Split('\\')[^1] is ['.', ..] ofType ? ofType : ".txt";
        return place == MenuPlace.Drive ? [@"D:\", @"E:\"]
            : place == MenuPlace.AllFiles || (place.IsFileType && !new FileType(place.ClassKey.Split('\\')[^1]).IsKindOfFolder) ? [$@"{Folder}\My report{extension}", $@"{Folder}\Notes{extension}"]
            : [$@"{Folder}\My folder", $@"{Folder}\Other"];
    }
}
