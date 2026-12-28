namespace WinContextMenuEditor.Application.Changes;

/// <summary>Nothing is changed, since a double-click would do something else afterwards.</summary>
public sealed class DoubleClickException() : IOException("A double-click would do something else.");
