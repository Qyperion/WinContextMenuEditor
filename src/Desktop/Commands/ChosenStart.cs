using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Desktop.Commands;

/// <summary>What the last thing the user chose to start has put into the form by itself. It goes when they choose another, unless they have
/// changed it: then it is theirs.</summary>
internal sealed class ChosenStart
{
    private string _arguments = "";
    private string _name = "";
    private InstalledApp? _app;
    private KeptIcon? _icon;

    /// <summary>The arguments that are the user's own.</summary>
    public string OwnOf(string arguments) =>
        _arguments.Length == 0 ? arguments
        : arguments == _arguments ? ""
        : arguments.StartsWith(_arguments + ' ', StringComparison.Ordinal) ? arguments[(_arguments.Length + 1)..].TrimStart()
        : arguments;

    /// <summary>The name, or nothing when it is not the user's own.</summary>
    public string OwnNameOf(string name) => name == _name ? "" : name;

    /// <param name="arguments">What stands before those of the user from now on.</param>
    /// <param name="name">What the command is called by what it starts; empty when that says nothing.</param>
    public void Set(string arguments, string name = "") => (_arguments, _name) = (arguments.Trim(), name);

    /// <param name="icon">That of an app of the Store; null when there is none.</param>
    public void Set(InstalledApp app, KeptIcon? icon) => (_app, _icon) = (app, icon);

    /// <summary>What a command that starts the program has for an icon by itself.</summary>
    /// <param name="isForAllUsers">Others cannot read what is kept for this user, and would have an empty page beside the command.</param>
    public KeptIcon IconFor(string program, bool isForAllUsers) =>
        program != _app?.Program || _app.HasIconInside ? new KeptIcon(CommandRules.IconFor(program), "")
        : isForAllUsers || _icon is null ? new KeptIcon("", "")
        : _icon;
}
