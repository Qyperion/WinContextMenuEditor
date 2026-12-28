namespace WinContextMenuEditor.Application.SystemAccess;

/// <summary>What Windows makes of the extension of a file.</summary>
public interface IFileTypes
{
    /// <summary>The class (ProgID) of the program that opens the files: the one the user has chosen, or else the registered one.</summary>
    /// <returns>Null when there is none, or when there are several and the user has chosen none yet.</returns>
    string? ClassOf(string extension);

    /// <summary>The kind the files are of, when their menu has the items of that kind.</summary>
    /// <returns>Null also for a kind that was only registered: of those Windows heeds none but <c>text</c>.</returns>
    string? KindOf(string extension);
}
