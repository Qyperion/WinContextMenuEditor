namespace WinContextMenuEditor.Application.SystemAccess;

/// <summary>The file is too large to be kept in the history, damaged, or a link to somewhere else.</summary>
public sealed class UnfitFileException(string file) : IOException($"{file} cannot be changed by this app.");
