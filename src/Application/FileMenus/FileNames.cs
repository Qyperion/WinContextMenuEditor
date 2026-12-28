using System.Text;

using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Application.FileMenus;

/// <summary>The names that Explorer shows in place of those of the files, from the <c>desktop.ini</c> beside them. Everything else in it
/// stays as it is.</summary>
internal sealed class FileNames
{
    private const string Section = "[LocalizedFileNames]";
    private const string EndOfLine = "\r\n";

    private static readonly Encoding OfWindows = CodePagesEncodingProvider.Instance.GetEncoding(0) ?? Encoding.Latin1;

    private readonly List<string> _lines;
    private readonly Encoding _encoding;
    private readonly FileAttributes _attributes;

    private FileNames(List<string> lines, Encoding encoding, FileAttributes attributes) => (_lines, _encoding, _attributes) = (lines, encoding, attributes);

    public bool IsEmpty => _lines.Count == 0;

    /// <param name="content">Null when there is no such file yet.</param>
    public static FileNames Read(FileContent? content)
    {
        if (content is null)
            return new FileNames([], Encoding.Unicode, FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive);

        Encoding encoding = content.Bytes switch
        {
            [0xFF, 0xFE, ..] => Encoding.Unicode,
            [0xEF, 0xBB, 0xBF, ..] => Encoding.UTF8,
            _ => OfWindows,
        };
        var text = encoding.GetString(content.Bytes).TrimStart('\uFEFF');
        return new FileNames([.. text.Split(EndOfLine)], encoding, content.Attributes);
    }

    /// <returns>As it is stored, which may be a reference to a text of a library; null when the file has no name of its own.</returns>
    public string? Of(string file) => IndexOf(file) is { } index ? _lines[index][(_lines[index].IndexOf('=', StringComparison.Ordinal) + 1)..].Trim() : null;

    /// <param name="name">Null to take the name away.</param>
    public void Set(string file, string? name)
    {
        if (IndexOf(file) is { } index)
        {
            if (name is null)
                _lines.RemoveAt(index);
            else
                _lines[index] = $"{file}={name}";
            return;
        }

        if (name is null)
            return;

        if (IndexOfSection() is not { } section)
        {
            if (_lines is [.., ""])
                _lines.RemoveAt(_lines.Count - 1);
            _lines.AddRange([Section, ""]);
            section = _lines.Count - 2;
        }

        _lines.Insert(section + 1, $"{file}={name}");
    }

    public FileContent ToContent()
    {
        var text = string.Join(EndOfLine, _lines);

        // The code page of this computer may not have the letters of a name. Windows reads both.
        var encoding = Equals(_encoding, OfWindows) && OfWindows.GetString(OfWindows.GetBytes(text)) != text ? Encoding.Unicode : _encoding;
        return new FileContent([.. Equals(encoding, OfWindows) ? [] : encoding.GetPreamble(), .. encoding.GetBytes(text)], _attributes);
    }

    private int? IndexOfSection() => _lines.FindIndex(line => string.Equals(line.Trim(), Section, StringComparison.OrdinalIgnoreCase)) is >= 0 and var index ? index : null;

    private int? IndexOf(string file)
    {
        if (IndexOfSection() is not { } section)
            return null;

        for (var index = section + 1; index < _lines.Count && !_lines[index].TrimStart().StartsWith('['); index++)
        {
            var end = _lines[index].IndexOf('=', StringComparison.Ordinal);
            if (end > 0 && string.Equals(_lines[index][..end].Trim(), file, StringComparison.OrdinalIgnoreCase))
                return index;
        }

        return null;
    }
}
