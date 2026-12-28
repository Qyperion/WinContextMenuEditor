using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Application.Policies;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Copies;

/// <summary>What ties an item of a copy to the same item as it is now, whether it is turned on or off.</summary>
internal static class CopyIds
{
    public const string FirstMenu = "FirstMenu";
    public const string Order = "OrderOfNew";

    /// <returns>Null for what is no part of a copy.</returns>
    public static string? Of(MenuItem item) => item switch
    {
        ClassicMenuItem { Key.Name: var name } classic => OfClassic(classic.Place.ClassKey, FolderOf(classic), name),
        ModernVerb verb => OfModern(verb.Key.Name),
        PackagedItem packaged => OfPackaged(packaged.Id),
        // What an extension brings is off or on with that one, which has an id of its own.
        SystemCommand { MadeBy: null } command => OfStoreCommand(command.Key.Name),
        SwitchedCommand command => ArrangedMenu.SwitchAt(command.Key) is { } option ? OfSwitch(option.Name) : null,
        NewFileItem file => OfNewFile(file.Extension),
        SendToItem target => OfFile(target.File.Folder, target.File.Path),
        WinXItem shortcut => OfFile(shortcut.File.Folder, shortcut.File.Path),
        OpenWithItem program => OfOpenWith(program.Key.Name),
        _ => null,
    };

    /// <summary>The key in its place where the item lies when it is on.</summary>
    public static string FolderOf(ClassicMenuItem item) => item switch
    {
        ShellExtension { IsForDragging: true } => $@"shellex\{HandlerFolder.OfDragging}",
        ShellExtension => $@"shellex\{HandlerFolder.OfMenu}",
        _ => "shell",
    };

    public static string OfClassic(string place, string folder, string name) => $@"Classic\{place}\{folder}\{name}";

    public static string OfModern(string name) => $@"Modern\{name}";

    public static string OfPackaged(string item) => $@"Package\{item}";

    public static string OfStoreCommand(string name) => $@"Store\{name}";

    public static string OfNewFile(string extension) => $@"New\{extension}";

    /// <remarks>Under Win+X an item has another path once it is moved: see <see cref="CopiedFiles"/>.</remarks>
    public static string OfFile(MenuFolder folder, string path) => $@"{folder}\{FileItemReader.ActivePathOf(path)}";

    public static string OfOpenWith(string name) => $@"OpenWith\{name}";

    public static string OfBlock(string classId) => $@"Blocked\{classId}";

    public static string OfAppMenu(string app) => $@"AppMenu\{app}";

    public static string OfSwitch(string name) => $@"Switch\{name}";

    public static string OfPolicy(MenuPolicy policy) => $@"Policy\{policy}";
}
