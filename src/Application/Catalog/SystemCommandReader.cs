using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.Copies;
using WinContextMenuEditor.Application.Names;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>Reads the commands of Windows itself that the modern menu takes from the store of commands. The rest of its own
/// commands, such as Copy or Delete, are not registered anywhere and cannot be turned off.</summary>
internal sealed class SystemCommandReader(IRegistry registry, ComClasses classes, ItemTexts texts, FileOwners owners, ItemNames names)
{
    /// <summary>The command that an extension of the classic menu brings. Its key in the store only names the class, and no mark there hides it.</summary>
    public const string Share = "Windows.ModernShare";

    private const string ShareWith = "Windows.ModernShareFlyout";

    /// <summary>The key of that extension, as Windows brings it.</summary>
    public static readonly RegistryLocation Sharing = new(Hive.LocalMachine, $@"{RegistryLocation.Classes}\{MenuPlace.AllObjects.ClassKey}\shellex\{HandlerFolder.OfMenu}\ModernSharing");

    /// <summary>The class of that extension.</summary>
    private static readonly Guid SharingClass = new("E2BF9676-5F8F-435C-97EB-11607A5BEDF7");

    // The handlers give these texts by their code; the same texts are in the resources of their library.
    private static readonly (string Command, string Text, Guid ClassId)[] Known =
    [
        (Share, "@ntshrui.dll,-5168", SharingClass),
        (ShareWith, "@ntshrui.dll,-5200", new("9AD244DF-E071-4B65-B741-2A4C5F52BF32")),
        ("Windows.SendToMyPhone", "@ntshrui.dll,-5185", new("2F788D0F-1317-441B-86D2-4725301BD49D")),
    ];

    public static IReadOnlyList<string> Names { get; } = [.. Known.Select(command => command.Command)];

    /// <summary>The class that Windows has for a command which it takes from the store alone, so that the key there turns it off.</summary>
    /// <returns>Null for any other command, and for <see cref="Share"/>.</returns>
    public static Guid? ClassOf(string name) => IsSame(name, Share) ? null : Known.Where(command => IsSame(command.Command, name)).Select(command => (Guid?)command.ClassId).FirstOrDefault();

    /// <summary>True for a command that the menu which the user can arrange does not have, whatever is registered. These are the same.</summary>
    public static bool IsOfOlderMenu(string name) => ClassOf(name) is not null;

    public static bool IsShare(RegistryLocation key) => MenuKeys.IsSystemCommand(key.Path.Split('\\')) && IsSame(key.Name, Share);

    /// <summary>True for the extension that brings <see cref="Share"/> into the modern menu, beside the item of that name in the classic one.</summary>
    public static bool BringsShare(ShellExtension extension) => extension is { IsForDragging: false, ClassId: { } classId } && extension.Place == MenuPlace.AllObjects && classId == SharingClass;

    /// <inheritdoc cref="BringsShare(ShellExtension)"/>
    public static bool BringsShare(CopiedClassic extension) =>
        extension.Folder == $@"shellex\{HandlerFolder.OfMenu}" && new MenuPlace(extension.Place) == MenuPlace.AllObjects && CopyCheck.ClassesOf(extension) is [var classId] && classId == SharingClass;

    /// <param name="isArranged">True for the menu that the user can arrange.</param>
    /// <param name="extensions">Those of the classic menu.</param>
    public IEnumerable<SystemCommand> Read(bool isArranged, IEnumerable<ShellExtension> extensions)
    {
        // It may be turned off in one place and registered anew in the other.
        var share = extensions.Where(BringsShare).OrderBy(extension => extension.State is MenuItemState.Disabled).FirstOrDefault();
        foreach (var (name, text, classId) in Known.Where(command => command.Command is Share ? share is not null : !isArranged))
        {
            var location = new RegistryLocation(Hive.LocalMachine, $@"{RegistryLocation.CommandStore}\{name}");
            var key = MergedKey.Read(registry, location.Path);
            if (!key.Exists)
                continue;

            // One that is turned off has the class with a dash before it, and one that somebody has taken it from had this one.
            var named = key.Text(VerbMarks.Handler);
            var inKey = StoredCommand.ClassIn(named);
            var handler = classes.Read(inKey ?? classId, isOfCommand: true);
            var brings = name is Share ? share : null;
            var command = new SystemCommand
            {
                Key = location,
                MadeBy = brings,
                Name = texts.Shown(text) ?? name,
                Owner = handler.App,
                Icon = owners.IconFrom(key.Text("Icon")) ?? handler.Icon,
                HandlerClassId = inKey ?? classId,
                DisableMarks = brings?.DisableMarks ?? VerbMarks.OfStoredCommand(key),
                AreMarksComplete = brings?.AreMarksComplete ?? key.Problems.Count == 0,
                // What another program has put there is not for this app to take away: the helper would not put it back.
                Lock = brings?.Lock ?? (string.IsNullOrEmpty(named) || inKey == classId ? null : ItemLock.OfAllUsers),
                Problems = [.. key.Problems, .. brings?.Problems ?? new[] { handler.Problem }.OfType<ReadProblem>()],
            };

            // What is suggested as "Share" is this one as well, but that is not what it is called.
            yield return name is ShareWith ? command : names.Named(command);
        }
    }

    private static bool IsSame(string one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);
}
