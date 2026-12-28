using System.Text;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Copies;

/// <summary>Turns what the registry and the files hold into what a copy holds, and back. The folder of the user has the name of the user
/// in it, so a copy has a sign in its place, and gets the folder of whoever restores it.</summary>
/// <param name="profile">The folder of the user, without a backslash at its end.</param>
internal sealed class CopyForm(string profile, IShortcuts shortcuts)
{
    /// <summary>No path has such letters, so a text that has it already is no path. It is kept as bytes.</summary>
    private const string Sign = "<USERPROFILE>";

    private readonly byte[][] _profileInBytes = [Encoding.Unicode.GetBytes(profile), Encoding.Latin1.GetBytes(profile)];

    public CopiedKey Of(RegistryTree tree, string name = "") =>
        new(name, [.. tree.Values.Select(Of)], [.. tree.SubKeys.Select(key => Of(key.Tree, key.Name))]);

    public CopiedValue Of(NamedValue value) => Of(value.Name, value.Value);

    public CopiedValue Of(string name, RegistryValue value) => TextOf(value) is { } text && !text.Contains(Sign, StringComparison.Ordinal)
        ? new CopiedValue(name, value.Type, Hide(text), Bytes: null)
        : new CopiedValue(name, value.Type, Text: null, value.Bytes);

    public RegistryValue ValueOf(CopiedValue value) => new(value.Type, value switch
    {
        { Text: { } text, Type: RegistryValueType.Texts } => Encoding.Unicode.GetBytes(Show(text)),
        { Text: { } text } => Encoding.Unicode.GetBytes(Show(text) + '\0'),
        _ => value.Bytes ?? [],
    });

    public RegistryTree TreeOf(CopiedKey key) =>
        new([.. key.Values.Select(value => new NamedValue(value.Name, ValueOf(value)))], [.. key.Keys.Select(inner => new NamedTree(inner.Name, TreeOf(inner)))]);

    /// <summary>True when a copy would hold the same. Whatever the case of the folder of the user is, Windows takes it for the same.</summary>
    public bool AreSame(RegistryValue? now, CopiedValue copied)
    {
        if (now is null || now.Type != copied.Type)
            return false;

        var form = Of("", now);
        return form.Text == copied.Text && (form.Bytes ?? []).AsSpan().SequenceEqual(copied.Bytes ?? []);
    }

    /// <param name="title">See <see cref="CopiedFile.Title"/>.</param>
    public CopiedFile Of(MenuFile file, FileContent content, string? title)
    {
        // Only a shortcut to a file can be made anew from what it says.
        // On another computer it would be looked for, and by a copy nobody is to be led there.
        var shortcut = NamesUser(content.Bytes) && shortcuts.Read(content.Bytes) is { IsFile: true } found && WithoutNetwork.IsOnDrive(found.Target)
            ? new CopiedShortcut(Hide(found.Target), Hide(found.Arguments), Hide(found.Icon), found.AsAdministrator)
            : null;
        return new CopiedFile(file.Folder, file.Path, content.Attributes, title is null ? null : Hide(title), shortcut is null ? content.Bytes : null, shortcut);
    }

    /// <summary>True when the shortcut leads to a file as <see cref="Of(MenuFile, FileContent, string?)"/> has it: the folder of the user is on a drive too.</summary>
    public static bool IsOnDrive(CopiedShortcut shortcut) => WithoutNetwork.IsOnDrive(shortcut.File.StartsWith($@"{Sign}\", StringComparison.Ordinal) ? $@"C:{shortcut.File[Sign.Length..]}" : shortcut.File);

    public FileContent ContentOf(CopiedFile file) => new(
        file.Shortcut is { } shortcut
            ? shortcuts.Write(
                new ShortcutTarget(Show(shortcut.File), Show(shortcut.Arguments), Show(shortcut.Icon)) { AsAdministrator = shortcut.AsAdministrator }, old: null, isForWinX: file.Folder is MenuFolder.WinX)
            : file.Bytes ?? [],
        file.Attributes);

    /// <inheritdoc cref="AreSame(RegistryValue?, CopiedValue)"/>
    public bool AreSame(FileContent now, CopiedFile copied)
    {
        var form = Of(new MenuFile(copied.Folder, copied.Path), now, title: null);
        return form.Attributes == copied.Attributes && form.Shortcut == copied.Shortcut && (form.Bytes ?? []).AsSpan().SequenceEqual(copied.Bytes ?? []);
    }

    public string? TitleOf(CopiedFile file) => file.Title is { } title ? Show(title) : null;

    /// <returns>Null for a value that is no text, or does not end as one should: its bytes would not come back.</returns>
    private static string? TextOf(RegistryValue value)
    {
        if (value.Type is not (RegistryValueType.Text or RegistryValueType.ExpandableText or RegistryValueType.Texts) || value.Bytes.Length % 2 != 0)
            return null;

        var text = Encoding.Unicode.GetString(value.Bytes);
        if (!Encoding.Unicode.GetBytes(text).AsSpan().SequenceEqual(value.Bytes))
            return null;

        return value.Type is RegistryValueType.Texts ? text : text.IndexOf('\0', StringComparison.Ordinal) == text.Length - 1 && text.Length > 0 ? text[..^1] : null;
    }

    private string Show(string text) => text.Replace(Sign, profile, StringComparison.Ordinal);

    private string Hide(string text)
    {
        for (var at = 0; (at = text.IndexOf(profile, at, StringComparison.OrdinalIgnoreCase)) >= 0;)
        {
            // The folder of another user may start with the same letters.
            var end = at + profile.Length;
            if (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] is '.' or '-' or '_'))
            {
                at = end;
                continue;
            }

            text = $"{text[..at]}{Sign}{text[end..]}";
            at += Sign.Length;
        }

        return text;
    }

    private bool NamesUser(byte[] bytes)
    {
        // A shortcut has its paths as both kinds of text, at any place.
        var wide = Encoding.Latin1.GetString(bytes);
        return Array.Exists(_profileInBytes, form => wide.Contains(Encoding.Latin1.GetString(form), StringComparison.OrdinalIgnoreCase));
    }
}
