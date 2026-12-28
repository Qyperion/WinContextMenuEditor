using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>The keys under <c>shellex</c> that hold the extensions of a menu. In the one beside, with a minus before its name, Windows
/// does not look: that is where all programs of this kind put what is turned off.</summary>
internal static class HandlerFolder
{
    public const string OfMenu = "ContextMenuHandlers";
    public const string OfDragging = "DragDropHandlers";

    public static string Aside(string folder) => $"-{Active(folder)}";

    public static string Active(string folder) => folder.TrimStart('-');

    /// <summary>The key of the same handler where Windows looks.</summary>
    public static RegistryLocation ActiveKeyOf(RegistryLocation handler) => In(handler, Active);

    /// <summary>The key of the same handler in the other of the two folders.</summary>
    public static RegistryLocation AsideKeyOf(RegistryLocation handler) => In(handler, Aside);

    private static RegistryLocation In(RegistryLocation handler, Func<string, string> folder) =>
        handler.Parent is { Parent: { } shellex } parent ? shellex.Child(folder(parent.Name)).Child(handler.Name) : handler;

    /// <summary>True for a key of either kind, whether Windows looks there or not.</summary>
    public static bool IsOne(string name) => Active(name) is var active
        && (string.Equals(active, OfMenu, StringComparison.OrdinalIgnoreCase) || string.Equals(active, OfDragging, StringComparison.OrdinalIgnoreCase));
}
