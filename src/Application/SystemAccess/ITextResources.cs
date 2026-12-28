namespace WinContextMenuEditor.Application.SystemAccess;

public interface ITextResources
{
    /// <summary>Loads a text the registry only refers to, in the user's language, without running code of the file that holds
    /// it.</summary>
    /// <param name="reference"><c>@file,-id</c> or <c>@{package?ms-resource://…}</c>.</param>
    /// <returns>Null when there is no such text.</returns>
    string? Load(string reference);
}
