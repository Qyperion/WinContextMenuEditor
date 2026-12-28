using WinContextMenuEditor.Application.Names;
using WinContextMenuEditor.Infrastructure.Windows;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>The names this app has for items whose own say nothing, in the language it speaks now. An item that was read has its name already; what was kept of
/// one has the name it is registered by, and gets the other here.</summary>
internal static class PlainNames
{
    public static ItemNames All { get; } = new(new TextResources(), UiText.Named);

    /// <param name="kept">What to say where there is no such name, or none any more.</param>
    public static string Of(string? knownAs, string kept) => All.Of(knownAs) ?? kept;
}
