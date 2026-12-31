using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Browsing;

/// <summary>What the user looks for, by the same rule wherever that is. An item is found by anything they may know of it: its name, app, command, file, key,
/// class or package.</summary>
public sealed class SearchQuery
{
    private readonly SearchWord[] _words;

    private SearchQuery(IEnumerable<string> words) => _words = [.. words.Select(word => new SearchWord(word))];

    /// <returns>Null when the text has nothing to look for.</returns>
    public static SearchQuery? Parse(string? text) =>
        text?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(WithoutDots).Where(word => word.Length > 0).ToList() is [_, ..] words ? new SearchQuery(words) : null;

    /// <summary>Whoever copies a line of a menu copies the dots at its end too, and types three of them where the menu has one sign.</summary>
    private static string WithoutDots(string word) => word.EndsWith('…') || word.EndsWith("...", StringComparison.Ordinal) ? word.TrimEnd('.', '…') : word;

    /// <summary>Every word has to be somewhere in the item, not all in the same place: "git background" finds the command of Git
    /// for the background of a folder.</summary>
    public bool Matches(MenuItem item) => Matches([.. TextsOf(item).OfType<string>()]);

    /// <summary>The same for what the item shows in the menu. Words of two lines do not add up: that would find what nobody means.</summary>
    /// <param name="line">See <see cref="Looks.FoundLine.Path"/>.</param>
    public bool Matches(MenuItem item, IReadOnlyList<string> line) => Matches([.. TextsOf(item).OfType<string>(), .. line]);

    /// <inheritdoc cref="Matches(MenuItem)"/>
    /// <param name="texts">All that is known of the thing.</param>
    public bool Matches(params string[] texts) => Array.TrueForAll(_words, word => Array.Exists(texts, word.IsIn));

    /// <summary>The words as they were typed.</summary>
    public override string ToString() => string.Join<SearchWord>(' ', _words);

    private static IEnumerable<string?> TextsOf(MenuItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        yield return item.Name;
        yield return item.RegisteredName;
        yield return item.OtherName;
        yield return item.Owner.Name;
        yield return item.Owner.Publisher;
        yield return item.Owner.File;
        yield return item.ClassOfCode is { } classId ? ClassIds.Text(classId) : null;

        if (item.RegisteredIn is { } key)
        {
            yield return key.ToString();
            yield return key.FullName;
        }

        switch (item)
        {
            case OwnCommand own:
                yield return ((IKeyedCommand)own.Parts[0]).Command;
                break;
            case NewFileItem file:
                yield return file.Extension;
                yield return file.Template.Detail;
                break;
            case PackagedNewFile file:
                yield return file.Extension;
                break;
            case OpenWithItem program:
                yield return program.Command;
                break;
            case FileItem file:
                yield return file.File.Path;
                yield return file.Target;
                yield return file.Arguments;
                break;
            case IKeyedCommand verb:
                yield return verb.Command;
                break;
            case SwitchedCommand command:
                yield return command.Key.ToString();
                yield return command.Key.FullName;
                break;
        }

        foreach (var extension in item.Parts.SelectMany(part => part.OnlyExtensions))
            yield return extension;
        foreach (var place in item.Places)
            yield return place.Name;

        if (item is IOfPackage { Package: var package })
        {
            yield return package.DisplayName;
            yield return package.FullName;
            yield return package.FamilyName;
            foreach (var name in item.Places.Select(place => place.ClassKey).Concat((item as PackagedCommand)?.Verbs.Select(verb => verb.Id) ?? []))
                yield return name;
        }
    }
}
