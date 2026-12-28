using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Commands;

/// <summary>Something new for a menu.</summary>
public abstract record MenuDraft
{
    /// <summary>What it is called in the history; empty for a separator.</summary>
    public abstract string Subject { get; }

    /// <summary>What its key is named after.</summary>
    internal virtual string KeyName => EntryNames.From(Subject, fallback: "Command");

    /// <param name="place">Null for the modern menu.</param>
    /// <exception cref="UnauthorizedAccessException"/>
    internal abstract RegistryTree ToTree(MenuPlace? place, IRegistry registry);
}

public sealed record CommandDraft(CommandSettings Settings) : MenuDraft
{
    public override string Subject => MenuText.Shown(MenuText.ToStore(Settings.Name));

    internal override RegistryTree ToTree(MenuPlace? place, IRegistry registry) => new(
        CommandValues.Stored(Settings, place),
        [new NamedTree(CommandValues.Command, new RegistryTree([new NamedValue("", Settings.Line.For(place))], []))]);
}

public sealed record SubmenuDraft(CommandSettings Settings, IReadOnlyList<MenuDraft> Entries) : MenuDraft
{
    public override string Subject => MenuText.Shown(MenuText.ToStore(Settings.Name));

    internal override string KeyName => EntryNames.From(Subject, fallback: "Submenu");

    internal override RegistryTree ToTree(MenuPlace? place, IRegistry registry)
    {
        var names = EntryNames.Numbered([.. Entries.Select(entry => entry.KeyName)]);
        return new RegistryTree(
            [.. CommandValues.Stored(Settings, place), new NamedValue(CommandValues.SubCommands, RegistryValue.OfText(""))],
            [new NamedTree("shell", new RegistryTree([], [.. Entries.Zip(names, (entry, name) => new NamedTree(name, entry.ToTree(place, registry)))]))]);
    }
}

/// <summary>A line between the entries of a submenu.</summary>
public sealed record SeparatorDraft : MenuDraft
{
    public override string Subject => "";

    internal override string KeyName => "Separator";

    internal override RegistryTree ToTree(MenuPlace? place, IRegistry registry) =>
        new([new NamedValue("CommandFlags", RegistryValue.OfNumber(Catalog.VerbMarks.Separator))], []);
}

/// <summary>A command of Windows itself, copied from its store of commands: a copy works as the original does, and the store is
/// left alone.</summary>
/// <param name="Name">The name of its key in the store.</param>
/// <param name="Title">Its text in the menu.</param>
public sealed record StoreCommandDraft(string Name, string Title) : MenuDraft
{
    public override string Subject => Title;

    internal override string KeyName => Name;

    /// <exception cref="KeyGoneException">There is no such command in this Windows.</exception>
    internal override RegistryTree ToTree(MenuPlace? place, IRegistry registry)
    {
        var key = new RegistryLocation(Hive.LocalMachine, RegistryLocation.CommandStore).Child(Name);
        var tree = (RegistryTree.Read(registry, key) ?? throw new KeyGoneException(key)).WithoutRights;

        // The class of some gives the text. The menu goes by that also when there is another, which is for this app then.
        return tree.Values.Any(value => value.Name.Length == 0 || EntryNames.Order.Equals(value.Name, "MUIVerb"))
            ? tree
            : tree with { Values = [.. tree.Values, new NamedValue("MUIVerb", RegistryValue.OfText(MenuText.ToStore(Title.Replace("&", "&&", StringComparison.Ordinal))))] };
    }
}
