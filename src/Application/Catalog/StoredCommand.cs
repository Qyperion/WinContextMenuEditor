using System.Text;

using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>Turns a command of the store or an entry of a submenu off and on. Of these Windows heeds a single mark, and that only where the command names no class. Of one that does,
/// the name of the class gets a dash as well, as with the extensions of the menu: that leaves it to be read, and to be put back.</summary>
/// <remarks>The mark comes first and goes last. With neither a class nor a mark Windows shows the command by the name of its key.</remarks>
internal static class StoredCommand
{
    private const char Dash = '-';

    /// <summary>The class that a command names, with the dash of one that is turned off or without it.</summary>
    /// <param name="named">What <see cref="VerbMarks.Handler"/> says.</param>
    public static Guid? ClassIn(string? named) => ClassIds.Parse(named is [Dash, .. var dashed] ? dashed : named);

    public static void TurnOff(WriteList writes, RegistryLocation key)
    {
        writes.Set(key, VerbMarks.HideByFeature, RegistryValue.OfNumber(VerbMarks.HiddenFeature));
        if (MergedKey.Read(writes.Registry, key.Path).All(VerbMarks.Handler).Select(named => named.Value).FirstOrDefault() is { } value && ClassIds.Parse(value.Text) is not null)
            writes.Set(key, VerbMarks.Handler, WithDash(value));
    }

    /// <summary>Does the rest where there is only the mark, as older versions of this app left it, or only the dash.</summary>
    public static void Complete(WriteList writes, RegistryLocation key)
    {
        if (SystemCommandReader.IsShare(key))
            writes.Move(SystemCommandReader.Sharing, HandlerFolder.AsideKeyOf(SystemCommandReader.Sharing));
        else
            TurnOff(writes, key);
    }

    /// <param name="classId">The class that Windows has for the command, where that is known: it is put back also when nothing is left of it.</param>
    public static void TurnOn(WriteList writes, RegistryLocation key, Guid? classId = null)
    {
        NameClass(writes, key, classId);
        foreach (var mark in MergedKey.Read(writes.Registry, key.Path).All(VerbMarks.HideByFeature).Where(mark => mark.Number == VerbMarks.HiddenFeature).ToList())
            writes.Set(mark.Key, mark.Name, value: null);
    }

    /// <summary>Has the command name its class again.</summary>
    /// <param name="classId">See <see cref="TurnOn"/>.</param>
    public static void NameClass(WriteList writes, RegistryLocation key, Guid? classId = null)
    {
        foreach (var named in MergedKey.Read(writes.Registry, key.Path).All(VerbMarks.Handler).ToList())
        {
            if (WithoutDash(named.Value) is { } value)
                writes.Set(named.Key, named.Name, value);
        }

        if (classId is { } known && string.IsNullOrEmpty(MergedKey.Read(writes.Registry, key.Path).Text(VerbMarks.Handler)))
            writes.Set(key, VerbMarks.Handler, RegistryValue.OfText(ClassIds.Text(known)));
    }

    /// <summary>Some other program may have taken the class away from a command of the store before this app put it back. The way back from that is a dash: the command is off again,
    /// and its class stays to be read. The helper takes it away for nobody.</summary>
    public static ChangeWrite KeepingClass(ChangeWrite write) =>
        write is ValueWrite { Before: { } before, After: null or { Text: "" } } value && IsHandler(value.Name) && ClassIds.Parse(before.Text) is not null && MenuKeys.IsSystemCommand(value.Key.Path.Split('\\'))
            ? value with { After = WithDash(before) } : write;

    /// <summary>The same for a key that is about to be made.</summary>
    public static RegistryTree TurnedOff(RegistryTree tree) => tree with
    {
        Values =
        [
            .. tree.Values.Where(value => !IsMark(value)).Select(value => IsHandler(value) && ClassIds.Parse(value.Value.Text) is not null ? value with { Value = WithDash(value.Value) } : value),
            new NamedValue(VerbMarks.HideByFeature, RegistryValue.OfNumber(VerbMarks.HiddenFeature)),
        ],
    };

    /// <inheritdoc cref="TurnedOff"/>
    public static RegistryTree TurnedOn(RegistryTree tree) => tree with
    {
        Values = [.. tree.Values.Where(value => !(IsMark(value) && value.Value.Number == VerbMarks.HiddenFeature)).Select(value => IsHandler(value) && WithoutDash(value.Value) is { } named ? value with { Value = named } : value)],
    };

    /// <summary>The class that a write puts a dash before or takes one away from, and changes nothing else of the value.</summary>
    /// <returns>Null for any other write.</returns>
    public static Guid? DashedBy(ValueWrite write) =>
        write is not { Before: { } before, After: { } after } || !IsHandler(write.Name) ? null
        : WithoutDash(after) == before ? ClassIds.Parse(before.Text)
        : WithoutDash(before) == after ? ClassIds.Parse(after.Text)
        : null;

    /// <summary>True for a write that puts a dash before a class, and so turns off what it makes.</summary>
    public static bool IsDash(ValueWrite write) => DashedBy(write) is not null && ClassIds.Parse(write.After!.Text) is null;

    // Whatever else an installer has left in the value stays in it: the way back has to lead to what was there.
    private static RegistryValue WithDash(RegistryValue named) => named with { Bytes = [.. Encoding.Unicode.GetBytes([Dash]), .. named.Bytes] };

    /// <returns>Null for a value that is no class with a dash before it.</returns>
    private static RegistryValue? WithoutDash(RegistryValue value) => value.Text is [Dash, .. var named] && ClassIds.Parse(named) is not null ? value with { Bytes = value.Bytes[sizeof(char)..] } : null;

    private static bool IsMark(NamedValue value) => string.Equals(value.Name, VerbMarks.HideByFeature, StringComparison.OrdinalIgnoreCase);

    private static bool IsHandler(NamedValue value) => IsHandler(value.Name);

    private static bool IsHandler(string name) => string.Equals(name, VerbMarks.Handler, StringComparison.OrdinalIgnoreCase);
}
