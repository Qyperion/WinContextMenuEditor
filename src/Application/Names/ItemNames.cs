using System.Collections.Concurrent;

using WinContextMenuEditor.Application.Advice;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Names;

/// <summary>Gives the items names that say something, wherever they are registered by one that does not.</summary>
/// <param name="textOf">The text this app has for one of <see cref="KnownNames"/> in the language it speaks now, by the id; null or nothing when it has none.</param>
public sealed class ItemNames(ITextResources texts, Func<string, string?> textOf)
{
    private readonly ItemTexts _texts = new(texts);
    private readonly ConcurrentDictionary<string, string?> _ofWindows = new(StringComparer.Ordinal);

    /// <summary>The item by the name that the user is to read. It stays as it is when its own is the best there is.</summary>
    public T Named<T>(T item)
        where T : MenuItem
    {
        ArgumentNullException.ThrowIfNull(item);

        MenuItem registered = item;
        var known = KnownNames.All.FirstOrDefault(known => known.Fits(registered));
        var named = known is not null && !HasTextOfItsOwn(registered, known) && Of(known.Id) is { } name && name != registered.Name
            ? registered with { RegisteredName = registered.Name, Name = name, KnownAs = known.Id } : registered;

        // A suggestion speaks of the item in the language of this app.
        var ofApp = (known?.Id ?? KnownItems.All.FirstOrDefault(suggested => suggested.Fits(registered))?.Id) is { } id ? textOf(id) : null;
        return (T)(string.IsNullOrEmpty(ofApp) || SaysTheSame(ofApp, named.Name) || SaysTheSame(ofApp, named.RegisteredName) ? named : named with { OtherName = ofApp });
    }

    private static bool SaysTheSame(string one, string other) => string.Equals(LettersOf(one), LettersOf(other), StringComparison.CurrentCultureIgnoreCase);

    private static string LettersOf(string text) => string.Concat(text.Where(char.IsLetterOrDigit));

    /// <summary>What an item is called that was kept as this one.</summary>
    /// <returns>Null for one this version of the app does not know.</returns>
    public string? Of(string? id) =>
        KnownNames.All.FirstOrDefault(known => known.Id == id) is not { } known ? null : _ofWindows.GetOrAdd(known.Id, _ => OfWindows(known)) ?? (textOf(known.Id) is { Length: > 0 } text ? text : null);

    /// <summary>True for a command whose text is in its key: the menu shows that one, and the user may have written it.</summary>
    private bool HasTextOfItsOwn(MenuItem item, KnownName known) =>
        item is ShellVerb { IsNamedByCode: false, Name: var name, Key.Name: var key } && name != key && (known.InsteadOf is null || name != _texts.Shown(known.InsteadOf));

    private string? OfWindows(KnownName known)
    {
        var entries = known.TextsOfWindows.Select(_texts.Shown).ToList();
        if (entries.Count == 0 || entries.Exists(entry => entry is null))
            return null;

        var name = string.Join(", ", entries);
        return known.HasLetterBehind && name is [_, .., '(', _, ')'] ? name[..^3].TrimEnd() : name;
    }
}
