namespace WinContextMenuEditor.Application.Changes;

public enum StartKind
{
    /// <summary>A command line.</summary>
    Command,

    /// <summary>A command line that gets the rights of an administrator.</summary>
    AdministratorCommand,

    /// <summary>A class, whose code Windows runs in the menu or for the item.</summary>
    Class,

    /// <summary>A file that is put into "Send to" itself, and may be a program.</summary>
    File,
}

/// <summary>Something that Windows may run once a change is made, and that the user did not type themselves.</summary>
public sealed record Started(StartKind Kind, string Text)
{
    /// <summary>True for a command whose window nobody would see.</summary>
    public bool IsHidden { get; init; }

    /// <summary>The folder it is started in, when the command names one: what it starts by a name alone may be there. Empty otherwise.</summary>
    public string Folder { get; init; } = "";
}
