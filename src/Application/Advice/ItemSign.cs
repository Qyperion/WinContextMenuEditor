using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Advice;

/// <summary>What an item is recognised by, whatever its name is: that depends on the language, or is known to the code of the item alone. All that a
/// sign names has to fit, in either case of the letters. A text may leave its start or its end open with a <c>*</c>.</summary>
public abstract record ItemSign
{
    public abstract bool Fits(MenuItem item);

    private protected static bool Is(string text, string? wanted) => wanted switch
    {
        null => true,

        // Alone it is the key of all files.
        ['*'] => text == wanted,
        ['*', .. var end] => text.EndsWith(end, StringComparison.OrdinalIgnoreCase),
        [.. var start, '*'] => text.StartsWith(start, StringComparison.OrdinalIgnoreCase),
        _ => string.Equals(text, wanted, StringComparison.OrdinalIgnoreCase),
    };
}

/// <summary>A command of a package.</summary>
/// <param name="Family">Null when the class alone tells it.</param>
/// <param name="ClassId">Null when the verb tells it.</param>
/// <param name="Verb">Null when the class tells it. When both are, every command of the package is meant.</param>
public sealed record PackageSign(string? Family, Guid? ClassId = null, string? Verb = null) : ItemSign
{
    public override bool Fits(MenuItem item) =>
        item is PackagedCommand command && Is(command.Package.FamilyName, Family) && (ClassId is null || command.ClassId == ClassId) && (Verb is null || command.Verbs.Any(verb => Is(verb.Id, Verb)));
}

/// <summary>An extension of the classic menu. One class may be there in dozens of places, under different keys.</summary>
/// <param name="ClassId">Null when the key tells it.</param>
public sealed record ExtensionSign(Guid? ClassId, string? Key = null) : ItemSign
{
    /// <summary>The places where the class serves something else.</summary>
    public string? ExceptIn { get; init; }

    /// <summary>See <see cref="ShellExtension.IsForDragging"/>: that is another item, though the class may be the same.</summary>
    public bool IsForDragging { get; init; }

    public override bool Fits(MenuItem item) =>
        item is ShellExtension extension && extension.IsForDragging == IsForDragging && (ClassId is null || extension.ClassId == ClassId) && Is(extension.Key.Name, Key) && !(ExceptIn is not null && Is(extension.Place.ClassKey, ExceptIn));
}

/// <summary>A command of the classic menu.</summary>
/// <param name="Places">None for any place.</param>
public sealed record VerbSign(string Key, params IReadOnlyList<string> Places) : ItemSign
{
    /// <summary>The class that runs it, for a key that others may call theirs as well.</summary>
    public Guid? HandlerClassId { get; init; }

    public override bool Fits(MenuItem item) =>
        item is ShellVerb verb && Is(verb.Key.Name, Key) && (HandlerClassId is null || verb.HandlerClassId == HandlerClassId) && (Places.Count == 0 || Places.Any(place => Is(verb.Place.ClassKey, place)));
}

/// <summary>A command of Windows itself in the modern menu.</summary>
public sealed record SystemSign(string Command) : ItemSign
{
    public override bool Fits(MenuItem item) => item is SystemCommand command && Is(command.Key.Name, Command);
}

/// <summary>The submenu "AI actions" of Windows itself.</summary>
public sealed record ActionsSign : ItemSign
{
    public override bool Fits(MenuItem item) => item is ActionsMenu;
}

/// <summary>An item of "New".</summary>
/// <param name="Class">For an extension that another program may have made its own; null for any.</param>
public sealed record NewFileSign(string Extension, string? Class = null) : ItemSign
{
    public override bool Fits(MenuItem item) => item is NewFileItem file && Is(file.Extension, Extension) && Is(file.Class, Class);
}

/// <summary>A file of "Send to".</summary>
public sealed record SendToSign(string File) : ItemSign
{
    public override bool Fits(MenuItem item) => item is SendToItem target && Is(target.File.Name, File);
}
