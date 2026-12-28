using WinContextMenuEditor.Application.Commands;

namespace WinContextMenuEditor.Desktop.Commands;

/// <summary>What is stored for the program in the form. Only the disk tells whether it is a folder, and when it lies on a server that is gone,
/// the answer takes seconds: the window asks aside, and goes by what is known until then.</summary>
/// <param name="start">The program as it is registered; empty for a new command.</param>
internal sealed class TypedProgram(CommandRules rules, string start)
{
    private (string Program, string Stored) _known = (start, start);

    /// <summary>Asks nobody. What the user did not change stays as it is.</summary>
    public string StoredFor(string typed) => CommandRules.ProgramFrom(typed) is var program && program == _known.Program ? _known.Stored : program == start ? start : program;

    /// <summary>For any thread.</summary>
    public string Ask(string typed) => CommandRules.ProgramFrom(typed) is var program && program == start ? start : rules.Stored(program);

    /// <summary>Keeps the answer.</summary>
    public void Learn(string typed, string stored) => _known = (CommandRules.ProgramFrom(typed), stored);
}
