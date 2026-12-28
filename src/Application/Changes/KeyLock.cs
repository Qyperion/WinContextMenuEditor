using System.Text.RegularExpressions;

namespace WinContextMenuEditor.Application.Changes;

/// <summary>Keeps everybody, Windows included, from writing to a key of the user, by the rights of the key: the only way to keep a
/// value that Windows would write anew. The user stays the owner and can take the lock away.</summary>
/// <remarks>The rights are in the text Windows writes them in (SDDL).</remarks>
public static partial class KeyLock
{
    // Everyone is denied to set values, and nothing else.
    private const string Entry = "(D;;DC;;;WD)";

    /// <summary>True for the lock of another program as well, which may deny more.</summary>
    public static bool IsOn(string? rights) => rights is not null && Denial().IsMatch(rights);

    /// <param name="rights">Of a key that has some.</param>
    public static string On(string rights) => IsOn(rights) ? rights : AccessList().Replace(rights, $"${{0}}{Entry}", count: 1);

    public static string Off(string rights) => Denial().Replace(rights, "");

    /// <summary>Leaves the lock of another program, which denies more or something else.</summary>
    public static string WithoutOwn(string rights)
    {
        ArgumentNullException.ThrowIfNull(rights);

        return rights.Replace(Entry, "", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"\(D;[A-Z]*;(?=[^;]*(DC|KW|KA|GA|GW))[^;]*;;;WD\)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Denial();

    [GeneratedRegex(@"D:[A-Z]*(?=\(|$|S:)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AccessList();
}
