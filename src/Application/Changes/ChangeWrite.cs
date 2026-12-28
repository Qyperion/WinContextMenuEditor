using System.Text.Json.Serialization;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Changes;

/// <summary>One thing written to the registry or to a file, with what was there before. Everything the app changes is a list of
/// these, so that all of it is shown, checked, recorded and undone by the same code.</summary>
/// <remarks>The names of the kinds are in the history of every user: none of them may be changed.</remarks>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "write")]
[JsonDerivedType(typeof(ValueWrite), "value")]
[JsonDerivedType(typeof(KeyWrite), "key")]
[JsonDerivedType(typeof(RightsWrite), "rights")]
[JsonDerivedType(typeof(FileWrite), "file")]
[JsonDerivedType(typeof(GroupWrite), "group")]
public abstract record ChangeWrite
{
    /// <summary>The write that takes this one back.</summary>
    public abstract ChangeWrite Reversed { get; }

    /// <summary>The key or the file, for the user to read.</summary>
    public abstract string Place { get; }

    // What a record says of itself by default would go from the write to its opposite and back without an end.
    public sealed override string ToString() => $"{GetType().Name} {Place}";
}

/// <summary>Those that the elevated helper is asked for as well; it knows no others.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "write")]
[JsonDerivedType(typeof(ValueWrite), "value")]
[JsonDerivedType(typeof(KeyWrite), "key")]
public abstract record RegistryWrite(RegistryLocation Key) : ChangeWrite
{
    public abstract override RegistryWrite Reversed { get; }

    public override string Place => Key.ToString();
}

/// <param name="Name">Empty for the default value.</param>
/// <param name="Before">Null when there was no such value.</param>
/// <param name="After">Null when the value is deleted.</param>
public sealed record ValueWrite(RegistryLocation Key, string Name, RegistryValue? Before, RegistryValue? After) : RegistryWrite(Key)
{
    /// <summary>What of the number the write is about; null for all of the value.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NumberPart? Part { get; init; }

    public override RegistryWrite Reversed => this with { Before = After, After = Before };

    /// <summary>The same step for what the value is by now. Of a number it is about in part, the rest stays as it is.</summary>
    internal ValueWrite From(RegistryValue? now)
    {
        return Part?.NumberOf(now) is { } number ? this with { Before = Joined(Before), After = Joined(After) } : this;

        RegistryValue? Joined(RegistryValue? value)
        {
            if (Part.NumberOf(value) is not { } wanted)
                return value;

            var joined = (number & ~Part.Bits) | (wanted & Part.Bits);
            return joined == number ? now
                : value is null && joined == Part.Missing ? null
                : RegistryValue.OfNumber(unchecked((int)joined));
        }
    }
}

/// <summary>A part of a number that says something by itself.</summary>
/// <param name="Missing">The number that counts as long as there is none; null when that is not known.</param>
public sealed record NumberPart(uint Bits, uint? Missing)
{
    /// <returns>The whole number; null for what says nothing that can be read.</returns>
    public uint? NumberOf(RegistryValue? value) => value switch
    {
        null => Missing,
        { Type: RegistryValueType.Number, Number: { } number } => unchecked((uint)number),
        _ => null,
    };
}

/// <summary>Creates or deletes a key with everything in it.</summary>
/// <param name="Before">Null when the key is created.</param>
/// <param name="After">Null when the key is deleted.</param>
public sealed record KeyWrite(RegistryLocation Key, RegistryTree? Before, RegistryTree? After) : RegistryWrite(Key)
{
    public override RegistryWrite Reversed => this with { Before = After, After = Before };
}

/// <summary>Changes who may write to a key of the user.</summary>
/// <param name="Before">See <see cref="IRegistry.ReadRights"/>.</param>
public sealed record RightsWrite(RegistryLocation Key, string Before, string After) : RegistryWrite(Key)
{
    public override RegistryWrite Reversed => this with { Before = After, After = Before };
}

/// <param name="Before">Null when the file is created.</param>
/// <param name="After">Null when the file is deleted.</param>
public sealed record FileWrite(MenuFile File, FileContent? Before, FileContent? After) : ChangeWrite
{
    public override ChangeWrite Reversed => this with { Before = After, After = Before };

    public override string Place => File.ToString();
}

/// <summary>Creates or deletes a group of files that has nothing in it.</summary>
/// <param name="Before">The attributes of the folder; null when it is created.</param>
/// <param name="After">Null when it is deleted.</param>
public sealed record GroupWrite(MenuFile Group, FileAttributes? Before, FileAttributes? After) : ChangeWrite
{
    public override ChangeWrite Reversed => this with { Before = After, After = Before };

    public override string Place => Group.ToString();
}

public static class ChangeWrites
{
    extension(IEnumerable<ChangeWrite> writes)
    {
        public bool NeedAdministrator => writes.Any(write => write.IsOfMachine);

        /// <summary>Takes the writes back, the last one first.</summary>
        public IReadOnlyList<ChangeWrite> Reversed => [.. writes.Reverse().Select(write => write.Reversed)];
    }

    extension(ChangeWrite write)
    {
        /// <summary>True for what applies to all users.</summary>
        public bool IsOfMachine => write is RegistryWrite { Key.Hive: Hive.LocalMachine };
    }
}
