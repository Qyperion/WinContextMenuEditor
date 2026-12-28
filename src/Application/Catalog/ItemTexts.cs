using System.Collections.Frozen;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>Turns what the registry stores into the text a menu shows.</summary>
internal sealed class ItemTexts(ITextResources texts)
{
    // Windows names these commands itself when their keys give no text.
    private static readonly FrozenDictionary<string, string> SystemVerbs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["open"] = "@windows.storage.dll,-8496",
        ["print"] = "@windows.storage.dll,-8497",
        ["play"] = "@windows.storage.dll,-8498",
        ["preview"] = "@windows.storage.dll,-8499",
        ["explore"] = "@windows.storage.dll,-8502",
        ["find"] = "@windows.storage.dll,-8503",
        ["runas"] = "@windows.storage.dll,-8505",
        ["edit"] = "@windows.storage.dll,-8516",
        ["openas"] = "@shell32.dll,-5376",
        ["properties"] = "@shell32.dll,-33555",
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <returns>Null when nothing is stored, or it refers to a text that is not there.</returns>
    public string? Shown(string? stored) => WithAccessKey(stored) is { } text ? MenuText.Shown(text) : null;

    public string? OfSystemVerb(string verb) => SystemVerbs.TryGetValue(verb, out var reference) ? Shown(reference) : null;

    /// <returns>See <see cref="Shown"/>.</returns>
    public string? WithAccessKey(string? stored)
    {
        var text = stored?.StartsWith('@') is true ? texts.Load(stored) : stored;
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }
}
