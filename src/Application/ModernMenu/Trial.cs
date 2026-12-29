using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.ModernMenu;

/// <summary>What a command that is still in the form can be tried on.</summary>
/// <param name="Place">What it stands for: one of those the command is shown for.</param>
/// <param name="Sample">Something that is made for the trial, so that nothing is lost whatever the command does to it; null for a drive.</param>
/// <param name="TakesFolder">True when something of the user has to be a folder or a drive, and not a file.</param>
public sealed record TrialSubject(MenuPlace Place, LookSample? Sample, bool TakesFolder)
{
    /// <returns>Null when there is nothing to try it on, as for a command of the Recycle Bin.</returns>
    public static TrialSubject? Of(IReadOnlyList<MenuPlace> places, FileFilter files)
    {
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(files);

        // An entry in a submenu of the modern menu has no places of its own.
        var subjects = (places.Count > 0 ? places : [MenuPlace.AllFiles]).Select(place => Of(place, files)).OfType<TrialSubject>().ToList();
        return subjects.Find(subject => subject.Sample is not null) ?? subjects.FirstOrDefault();
    }

    private static TrialSubject? Of(MenuPlace place, FileFilter files)
    {
        // The desktop is a folder as well to whatever is started there.
        if (place == MenuPlace.DesktopBackground)
            return new TrialSubject(place, new LookSample(LookSampleKind.Folder), TakesFolder: true);
        if (place == MenuPlace.Drive)
            return new TrialSubject(place, Sample: null, TakesFolder: true);

        var sample = place == MenuPlace.AllFiles && files.Extensions is [var extension, ..] ? LookSample.Of(new FileType(extension)) : LookSample.Of(place);
        return sample is { Kind: LookSampleKind.File or LookSampleKind.Shortcut or LookSampleKind.Program or LookSampleKind.Folder } ? new TrialSubject(place, sample, sample.Kind is LookSampleKind.Folder) : null;
    }
}

/// <summary>Puts together what a command of the form starts, as the menu would.</summary>
public static class Trial
{
    /// <param name="place">See <see cref="TrialSubject.Place"/>.</param>
    /// <param name="menus">Where the command is in both, it is started as from the modern one. The arguments are the same but for how the end of a path is
    /// written.</param>
    /// <param name="paths">What it is tried on.</param>
    public static IReadOnlyList<Launch> Of(CommandSettings settings, MenuPlace place, CommandMenus menus, IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(place);
        ArgumentNullException.ThrowIfNull(paths);

        List<SelectedItem> items = [.. paths.Select(path => new SelectedItem(path, ClickedPlaceOf(place)))];
        return [.. Launch.Of(menus.HasFlag(CommandMenus.Modern) ? settings : InClassicMenu(settings, place), new Selection(items, items.Count))];
    }

    /// <summary>A command as the classic menu has it: it starts once for each item, in the folder of that, and Windows cannot double the backslash at the end of a path,
    /// so there the path is written in another way.</summary>
    internal static CommandSettings InClassicMenu(CommandSettings settings, MenuPlace place) => settings with
    {
        SelectionLimit = SelectionLimit.One,
        Line = settings.Line with { Arguments = settings.Line.ArgumentsFor(place) },
        Modern = new ModernSettings(),
    };

    /// <summary>To the menu that is opened, a file of a type is a file as any other, and only a file has an extension.</summary>
    internal static MenuPlace ClickedPlaceOf(MenuPlace place)
    {
        if (!place.IsFileType)
            return place;

        return FileType.Of(place) is { IsKindOfFolder: true } ? MenuPlace.Directory : MenuPlace.AllFiles;
    }
}
