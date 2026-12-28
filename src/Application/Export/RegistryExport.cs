using System.Buffers.Binary;
using System.Globalization;
using System.Text;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Export;

/// <summary>Writes a key as the text of a <c>.reg</c> file, the way the Registry Editor does.</summary>
public sealed class RegistryExport(IRegistry registry)
{
    private const int BytesPerLine = 25;

    /// <returns>The keys with everything in them; null when one of them is gone.</returns>
    /// <exception cref="UnauthorizedAccessException">A part of a key may not be read: a file without it would look whole.</exception>
    public string? TextOf(params IReadOnlyList<RegistryLocation> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);

        var text = new StringBuilder("Windows Registry Editor Version 5.00\r\n\r\n");
        foreach (var key in keys)
        {
            if (registry.Read(key) is not { } content)
                return null;

            Append(text, key, content);
        }

        return text.ToString();
    }

    private void Append(StringBuilder text, RegistryLocation key, RegistryKeyContent content)
    {
        text.Append(CultureInfo.InvariantCulture, $"[{key.FullName}]\r\n");
        foreach (var (name, value) in content.Values)
            text.Append(CultureInfo.InvariantCulture, $"{(name.Length == 0 ? "@" : Quoted(name))}={Data(value)}\r\n");
        text.Append("\r\n");

        foreach (var child in content.SubKeys.Select(key.Child))
        {
            if (registry.Read(child) is { } childContent)
                Append(text, child, childContent);
        }
    }

    private static string Data(RegistryValue value) => value switch
    {
        { Type: RegistryValueType.Text, Text: { } text } when IsPlain(text, value.Bytes) => Quoted(text),
        { Type: RegistryValueType.Number, Bytes: [_, _, _, _] } => string.Create(CultureInfo.InvariantCulture, $"dword:{BinaryPrimitives.ReadUInt32LittleEndian(value.Bytes):x8}"),
        { Type: RegistryValueType.Binary } => $"hex:{Hex(value.Bytes)}",
        _ => string.Create(CultureInfo.InvariantCulture, $"hex({(uint)value.Type:x}):{Hex(value.Bytes)}"),
    };

    /// <summary>Quotation marks can hold a text that is one line and ends as it should; anything else keeps its bytes.</summary>
    private static bool IsPlain(string text, byte[] bytes) => bytes.Length == (text.Length + 1) * sizeof(char) && !text.Any(char.IsControl);

    private static string Quoted(string text) =>
        $"\"{text.Replace(@"\", @"\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"";

    private static string Hex(byte[] bytes) => string.Join(
        ",\\\r\n  ",
        bytes.Chunk(BytesPerLine).Select(line => string.Join(',', line.Select(data => data.ToString("x2", CultureInfo.InvariantCulture)))));
}
