namespace WinContextMenuEditor.Application.Arranging;

/// <summary>Nothing is changed, since Windows takes the switches of its menu only from its own page of settings.</summary>
public sealed class ProtectedMenuException() : IOException("Only Windows itself may change this.");
