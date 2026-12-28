using System.Buffers.Binary;
using System.Text;

namespace WinContextMenuEditor.Application.SystemAccess;

/// <summary>The types of values by their numbers in Windows; a value may have a number that is not here.</summary>
public enum RegistryValueType
{
    None = 0,
    Text = 1,
    ExpandableText = 2,
    Binary = 3,
    Number = 4,
    Texts = 7,
    LargeNumber = 11,
}

/// <summary>A value exactly as stored: what the bytes mean is told by the properties, so nothing is lost on the way to a copy of
/// the key.</summary>
public sealed record RegistryValue(RegistryValueType Type, byte[] Bytes)
{
    /// <summary>The stored text up to its end mark, environment variables not expanded; null for a value of another type.</summary>
    public string? Text
    {
        get
        {
            if (Type is not (RegistryValueType.Text or RegistryValueType.ExpandableText))
                return null;

            var text = Encoding.Unicode.GetString(Bytes, 0, Bytes.Length / 2 * 2);
            return text.IndexOf('\0', StringComparison.Ordinal) is >= 0 and var end ? text[..end] : text;
        }
    }

    /// <summary>The texts of a list, up to the empty one at its end; null for a value of another type.</summary>
    public IReadOnlyList<string>? Texts => Type is RegistryValueType.Texts
        ? [.. Encoding.Unicode.GetString(Bytes, 0, Bytes.Length / 2 * 2).Split('\0').TakeWhile(text => text.Length > 0)]
        : null;

    /// <summary>Null for a value of another type, or one that does not fit.</summary>
    public int? Number => (Type, Bytes.Length) switch
    {
        (RegistryValueType.Number, 4) => BinaryPrimitives.ReadInt32LittleEndian(Bytes),
        (RegistryValueType.LargeNumber, 8) when BinaryPrimitives.ReadInt64LittleEndian(Bytes) is >= int.MinValue and <= int.MaxValue and var number => (int)number,
        _ => null,
    };

    public bool Equals(RegistryValue? other) => other is not null && Type == other.Type && Bytes.AsSpan().SequenceEqual(other.Bytes);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Type);
        hash.AddBytes(Bytes);
        return hash.ToHashCode();
    }

    /// <summary>The same number with the bits cleared, in a value of the same type.</summary>
    public RegistryValue WithoutBits(byte bits)
    {
        var bytes = (byte[])Bytes.Clone();
        if (bytes.Length > 0)
            bytes[0] &= (byte)~bits;
        return this with { Bytes = bytes };
    }

    public static RegistryValue OfText(string text, RegistryValueType type = RegistryValueType.Text) => new(type, Encoding.Unicode.GetBytes(text + '\0'));

    /// <param name="texts">None of them empty.</param>
    public static RegistryValue OfTexts(IEnumerable<string> texts) =>
        new(RegistryValueType.Texts, Encoding.Unicode.GetBytes(string.Concat(texts.Select(text => text + '\0')) + '\0'));

    public static RegistryValue OfNumber(int number)
    {
        var bytes = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, number);
        return new RegistryValue(RegistryValueType.Number, bytes);
    }
}
