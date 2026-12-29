using System.Diagnostics.CodeAnalysis;

using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Looks;

/// <summary>What a class is to the menu, and so how it is asked.</summary>
public enum LookedCode
{
    /// <summary>An extension of the classic menu, which adds as many items as it likes.</summary>
    Extension,

    /// <summary>A command of a package.</summary>
    Command,

    /// <summary>What gives a command from a <c>shell</c> key its text.</summary>
    Verb,
}

/// <summary>Whose code is asked what it adds to a menu, and for what.</summary>
/// <param name="Place">What the class is registered for. Where that is an empty space, the path is that of the folder around it.</param>
/// <param name="Path">A path, or the name by which Windows knows something that has none, such as the Recycle Bin.</param>
/// <param name="Verb">The name of the key of a <see cref="LookedCode.Verb"/>: one class may stand behind several. Empty for anything else.</param>
/// <param name="IsEmulated">True when only a program for x64 can ask it, on a Windows for ARM64. It is that program which is started, and it is not told.</param>
public sealed record LookRequest(Guid ClassId, LookedCode Code, MenuPlace Place, string Path, string Verb = "", bool IsEmulated = false)
{
    private const string OfExtension = "extension";
    private const string OfCommand = "command";
    private const string OfVerb = "verb";

    /// <summary>What the program that looks is started with.</summary>
    public IReadOnlyList<string> Arguments => Code switch
    {
        LookedCode.Command => [OfCommand, ClassId.ToString("B"), Place.ClassKey, Path],
        LookedCode.Verb => [OfVerb, ClassId.ToString("B"), Place.ClassKey, Path, Verb],
        _ => [OfExtension, ClassId.ToString("B"), Place.ClassKey, Path],
    };

    public static bool TryRead(IReadOnlyList<string> arguments, [NotNullWhen(true)] out LookRequest? request)
    {
        request = arguments switch
        {
            [OfExtension, var classId, var place, var path] => Read(classId, LookedCode.Extension, place, path),
            [OfCommand, var classId, var place, var path] => Read(classId, LookedCode.Command, place, path),
            [OfVerb, var classId, var place, var path, { Length: > 0 } verb] => Read(classId, LookedCode.Verb, place, path, verb),
            _ => null,
        };
        return request is not null;

        static LookRequest? Read(string classId, LookedCode code, string place, string path, string verb = "") =>
            Guid.TryParseExact(classId, "B", out var id) && place.Length > 0 && path.Length > 0 ? new LookRequest(id, code, new MenuPlace(place), path, verb) : null;
    }
}
