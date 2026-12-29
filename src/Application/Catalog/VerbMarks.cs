using System.Runtime.InteropServices;

using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>The values that hide a command of a <c>shell</c> key.</summary>
internal static class VerbMarks
{
    /// <summary>The feature of Windows by which it hides commands on every current version. Its code takes this one for switched on where the processor is x64, and for switched off
    /// where it is ARM64: a value that hides on the one leaves the command there on the other.</summary>
    public const int HiddenFeature = 0x639bc8;

    private const string HiddenWhenOn = "HideBasedOnVelocityId";
    private const string HiddenWhenOff = "ShowBasedOnVelocityId";

    /// <summary>Only the tests set it.</summary>
    internal static bool IsWindowsForArm64 { get; set; } = RuntimeInformation.OSArchitecture is Architecture.Arm64;

    /// <summary>The value that hides a command by <see cref="HiddenFeature"/> on this Windows.</summary>
    public static string HideByFeature => IsWindowsForArm64 ? HiddenWhenOff : HiddenWhenOn;

    /// <summary>The one that does so on Windows for the other processor.</summary>
    public static string HideByFeatureElsewhere => IsWindowsForArm64 ? HiddenWhenOn : HiddenWhenOff;

    /// <summary>The bit of a separator: Windows draws a line in place of the command.</summary>
    public const byte Separator = 0x8;

    /// <summary>What this app writes: it is documented, and programs can still start the command.</summary>
    public const string ForPrograms = "ProgrammaticAccessOnly";

    /// <summary>What names the class that makes a command. It was seen on the menu that Windows asks this class then, and passes over
    /// <see cref="HideByFeature"/> and <see cref="Flags"/>.</summary>
    public const string Handler = "ExplorerCommandHandler";

    private const string OfOldWindows = "LegacyDisable";
    private const string Flags = "CommandFlags";

    /// <summary>The names of the values that may hide a command.</summary>
    public static IReadOnlyList<string> Names => [OfOldWindows, ForPrograms, HideByFeature, Flags];

    /// <summary>True for the value that hides by a feature, on this Windows or on one for another processor.</summary>
    public static bool IsByFeature(string name) =>
        string.Equals(name, HiddenWhenOn, StringComparison.OrdinalIgnoreCase) || string.Equals(name, HiddenWhenOff, StringComparison.OrdinalIgnoreCase);

    /// <summary>Tells of one value whether it hides its command, whatever else there is.</summary>
    /// <param name="value">Null when it is not there.</param>
    public static bool Hides(string name, RegistryValue? value)
    {
        return value is not null && (Is(OfOldWindows) || Is(ForPrograms) || (Is(HideByFeature) && value.Number == HiddenFeature) || (Is(Flags) && (value.Number & Separator) is > 0));

        bool Is(string mark) => string.Equals(name, mark, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Tells of a command of a <c>shell</c> key whether one of its values hides it, as <see cref="Of"/> does.</summary>
    /// <param name="valueOf">Gives the value that Windows takes for a name; null when there is none.</param>
    public static bool AreIn(Func<string, RegistryValue?> valueOf)
    {
        var isMadeByClass = ClassIds.Parse(valueOf(Handler)?.Text) is not null;
        return Names.Any(name => Hides(name, valueOf(name)) && !(isMadeByClass && (name == Flags || IsByFeature(name))));
    }

    public static IReadOnlyList<DisableMark> Of(MergedKey verb) =>
    [
        .. Present(verb, OfOldWindows, DisableMarkKind.LegacyDisable),
        .. Present(verb, ForPrograms, DisableMarkKind.ProgrammaticAccessOnly),
        .. OfStoredCommand(verb),
        .. IsMadeByClass(verb) ? [] : Matching(verb, Flags, DisableMarkKind.CommandFlags, number => (number & Separator) != 0),
    ];

    /// <summary>The same for a command of the store and for an entry of a submenu. Windows makes these by other code, which knows only
    /// this mark. See <see cref="StoredCommand"/>.</summary>
    public static IReadOnlyList<DisableMark> OfStoredCommand(MergedKey command) =>
        IsMadeByClass(command) ? [] : [.. Matching(command, HideByFeature, DisableMarkKind.HideBasedOnVelocityId, number => number == HiddenFeature)];

    private static bool IsMadeByClass(MergedKey command) => ClassIds.Parse(command.Text(Handler)) is not null;

    private static IEnumerable<DisableMark> Present(MergedKey verb, string value, DisableMarkKind kind) =>
        verb.All(value).Select(stored => new DisableMark(kind, stored.Key, stored.Name));

    /// <remarks>Only the value Windows takes decides, but once it hides the command, the one under it would do so as well when the
    /// first is gone.</remarks>
    private static IEnumerable<DisableMark> Matching(MergedKey verb, string value, DisableMarkKind kind, Func<int, bool> hides) =>
        verb.Number(value) is { } effective && hides(effective)
            ? verb.All(value).Where(stored => stored.Number is { } number && hides(number)).Select(stored => new DisableMark(kind, stored.Key, stored.Name))
            : [];
}
